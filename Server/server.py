"""Apex four-seat lobby and TLS race relay. Python 3.10+, standard library."""
import argparse
import asyncio
from contextlib import closing
import hashlib
import hmac
import json
import math
import os
from pathlib import Path
import re
import secrets
import sqlite3
import ssl
import subprocess
import sys
import time
from records import Records
from social import Refused, SocialStore, require

HERE = Path(__file__).resolve().parent
CARS = ("Okuibuki", "Zhuzhou155")
TRACKS = ("Ridge", "MarinaBay")
RNG = secrets.SystemRandom()
VERSION = 5


def number(value, low, high):
    return type(value) in (int, float) and low <= value <= high and math.isfinite(value)


def setup_identity(data, config):
    data.mkdir(parents=True, exist_ok=True)
    key, cert = data / "host.key", data / "host.crt"
    if not key.exists() and not cert.exists():
        if config.exists():
            raise RuntimeError("Public pin exists but server identity is missing. Restore Server/data or explicitly provision a new identity and client config.")
        env = os.environ.copy()
        conda_config = Path(sys.prefix) / "Library/ssl/openssl.cnf"
        if conda_config.is_file():
            env.setdefault("OPENSSL_CONF", str(conda_config))
        subprocess.run(["openssl", "req", "-x509", "-newkey", "rsa:3072", "-nodes",
                        "-days", "1825", "-subj", "/CN=Apex Sovereign", "-keyout", str(key),
                        "-out", str(cert)], check=True, env=env)
    pin = hashlib.sha256(ssl.PEM_cert_to_DER_cert(cert.read_text("ascii"))).hexdigest()
    if config.exists():
        if json.loads(config.read_text("utf-8-sig"))["pin"] != pin:
            raise RuntimeError("This server certificate does not match the game config.")
    else:
        config.parent.mkdir(parents=True, exist_ok=True)
        config.write_text(json.dumps(dict(host="127.0.0.1", port=28461, pin=pin), indent=2), "utf-8")
    context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    context.minimum_version = ssl.TLSVersion.TLSv1_2
    context.load_cert_chain(cert, key)
    return context


class Accounts:
    def __init__(self, path):
        self.path = path
        with closing(sqlite3.connect(path)) as db, db:
            db.execute("CREATE TABLE IF NOT EXISTS accounts (id TEXT PRIMARY KEY, name TEXT NOT NULL, salt BLOB NOT NULL, digest BLOB NOT NULL)")

    def verify(self, name, password, register):
        require(isinstance(name, str) and re.fullmatch(r"[\w-]{2,24}", name), "账号为 2–24 个字母、汉字、数字、下划线或短横线")
        require(isinstance(password, str) and 8 <= len(password) <= 128, "密码长度为 8–128 个字符")
        with closing(sqlite3.connect(self.path)) as db, db:
            row = db.execute("SELECT name,salt,digest FROM accounts WHERE id=?", (name.casefold(),)).fetchone()
            salt = secrets.token_bytes(16) if register or not row else row[1]
            digest = hashlib.scrypt(password.encode(), salt=salt, n=32768, r=8, p=1, maxmem=64 << 20)
            if register:
                try:
                    db.execute("INSERT INTO accounts VALUES(?,?,?,?)", (name.casefold(), name, salt, digest))
                except sqlite3.IntegrityError:
                    raise Refused("账号已被注册") from None
                return name
            require(row and hmac.compare_digest(row[2], digest), "账号或密码不正确")
            return row[0]


class Peer:
    def __init__(self, writer):
        self.writer = writer
        self.name = ""
        self.room = None
        self.pick = {}
        self.ready = False
        self.sequence = 0
        self.reviewing = False
        self.invites = {}

    def send(self, kind, **values):
        if self.writer.is_closing():
            return
        if self.writer.transport.get_write_buffer_size() > 131072:
            self.writer.close()
            return
        self.writer.write((json.dumps(dict(kind=kind, **values), separators=(",", ":"), allow_nan=False, ensure_ascii=False) + "\n").encode())


class Room:
    def __init__(self, code, track, host):
        self.code, self.track = code, track
        self.players = [host]
        self.stage = "waiting"
        self.seats = []
        self.bots = 0

    def broadcast(self, kind, **values):
        for player in self.players:
            player.send(kind, **values)

    def publish(self):
        self.broadcast("room", room=self.code, track=self.track, bots=self.bots, owner=self.players[0].name,
                       seats=[dict(p.pick, name=p.name, reviewing=p.reviewing) for p in self.players])

    def start(self):
        require(len(self.players) + self.bots >= 2, "请邀请一名车手或添加 AI")
        require(not any(p.reviewing for p in self.players), "请等待所有车手返回房间")
        for p in self.players:
            p.ready, p.sequence = False, 0
        used = {p.pick["skin"] for p in self.players}
        require(-1 not in used and len(used) == len(self.players), "请所有玩家先选好不同的车色")
        self.seats = [dict(p.pick, name=p.name, role=0) for p in self.players]
        free = list(set(range(4)) - used)
        RNG.shuffle(free)
        bots = RNG.sample([(car, role) for car in CARS for role in (1, 2, 3)], self.bots)
        for skin, (car, role) in zip(free, bots):
            self.seats.append(dict(name="", car=car, role=role, skin=skin, diff=RNG.randrange(3),
                                   wheel=RNG.randrange(2), full=role == 3))
        for seat, slot in zip(self.seats, RNG.sample(range(len(self.seats)), len(self.seats))):
            seat["slot"] = slot
        self.round_id = secrets.token_hex(12)
        self.departures = {}
        self.finishes = {}
        for index, player in enumerate(self.players):
            player.race_index = index
        self.stage = "loading"
        self.broadcast("load", room=self.code, track=self.track, seats=self.seats, owner=self.players[0].name)


def selection(msg):
    require(msg.get("car") in CARS, "车型不匹配，请使用相同版本的游戏")
    for field, count in (("skin", 4), ("diff", 3), ("wheel", 2)):
        require(type(msg.get(field)) is int and 0 <= msg[field] < count, "无效的车库选择")
    return dict(car=msg["car"], skin=msg["skin"], diff=msg["diff"], wheel=msg["wheel"], full=msg.get("full") is True)


def valid_vector(value, fields, limit):
    return isinstance(value, dict) and all(number(value.get(k), -limit, limit) for k in fields)


def valid_frame(car):
    if not isinstance(car, dict):
        return False
    tyres = car.get("tyres")
    wheels = car.get("wheels")
    return (valid_vector(car.get("position"), "xyz", 100000) and valid_vector(car.get("rotation"), "xyzw", 1.01)
            and valid_vector(car.get("velocity"), "xyz", 2000) and valid_vector(car.get("angular"), "xyz", 2000)
            and isinstance(tyres, list) and len(tyres) == 4 and all(valid_vector(q, "xyzw", 1.01) for q in tyres)
            and isinstance(wheels, list) and len(wheels) == 4 and all(isinstance(w, dict)
                and valid_vector(w.get("hub"), "xyz", 10) and valid_vector(w.get("normal"), "xyz", 1.01)
                and all(number(w.get(k), lo, hi) for k, lo, hi in (("depth",-10,10),("steer",-180,180),
                    ("load",0,1e8),("slip",0,1e5),("cover",0,4))) for w in wheels)
            and type(car.get("gear")) is int and 0 <= car["gear"] <= 5
            and type(car.get("resetGeneration")) is int and 0 <= car["resetGeneration"] < 2**31
            and type(car.get("brakeLights", False)) is bool
            and all(number(car.get(k), lo, hi) for k, lo, hi in (
                ("speed", 0, 2000),
                ("forward", -2000, 2000), ("rpm", 0, 100000), ("beta", -181, 181), ("steer", -180, 180))))


def valid_score(score, track):
    gates, total = (15, 15) if track == "MarinaBay" else (34, 68)
    return (isinstance(score, dict) and type(score.get("next")) is int and 0 <= score["next"] < gates
            and type(score.get("passed")) is int and 0 <= score["passed"] <= total
            and number(score.get("progress"), 0, total+1) and number(score.get("finish"), -1, 86400))


class Server:
    def __init__(self, accounts):
        self.accounts = accounts
        self.social = SocialStore(accounts.path)
        self.records = Records(accounts.path)
        self.users, self.rooms, self.attempts = {}, {}, {}
        self.hash_slots = asyncio.Semaphore(2)
        self.connections = 0

    def social_list(self, peer):
        contacts = self.social.contacts(peer.name)
        for c in contacts:
            other = self.users.get(c["name"].casefold())
            c["online"] = other is not None
            c["available"] = bool(other and not other.room)
        peer.send("social", contacts=contacts, invites=[dict(room=code,name=name) for code,name in peer.invites.items()])

    def presence(self, peer):
        for c in self.social.contacts(peer.name):
            other = self.users.get(c["name"].casefold())
            if other and c["relation"]=="friend":
                self.social_list(other)

    def clean_invites(self):
        for p in self.users.values():
            stale = []
            for code, sender in p.invites.items():
                r = self.rooms.get(code)
                if (p.room or not r or r.stage!="waiting" or len(r.players)+r.bots>=4
                        or not any(m.name==sender and not m.reviewing for m in r.players)):
                    stale.append(code)
            if stale:
                for code in stale:
                    del p.invites[code]
                self.social_list(p)

    def social_action(self, peer, msg, kind):
        target, detail = self.social.act(peer.name,msg.get("name"),kind,msg.get("body"),msg.get("before",0))
        other = self.users.get(target.casefold())
        if kind=="history":
            peer.send("history", name=target, **detail)
        elif kind=="message":
            peer.send("sent", name=target)
            if other:
                other.send("message_notice",name=peer.name)
        elif kind=="invite":
            r = peer.room
            require(r and r.stage=="waiting" and not peer.reviewing and len(r.players)+r.bots<4,"房间没有空车位")
            require(other and not other.room,"好友离线或已在房间中")
            require(r.code not in other.invites,"已发过房间邀请")
            other.invites[r.code]=peer.name
            peer.send("notice",action=kind,name=target,note="已邀请 "+target)
        elif kind=="friend_remove":
            for recipient, sender in ((peer,target),(other,peer.name)):
                if recipient:
                    recipient.invites={code:n for code,n in recipient.invites.items() if n!=sender}
            peer.send("notice",action=kind,name=target,note="已删除好友 "+target)
        else:
            peer.send("notice",action=kind,name=target,note={"friend_request":"已向 "+target+" 发送申请",
                      "friend_accept":"已与 "+target+" 成为好友","friend_decline":"已拒绝 "+target+" 的申请"}[kind])
        self.social_list(peer)
        if other and kind!="history":
            self.social_list(other)

    def leave(self, peer):
        room = peer.room
        if not room:
            return
        peer.room = None
        host_left = room.players[0] is peer
        room.players.remove(peer)
        if not room.players:
            self.rooms.pop(room.code, None)
        elif room.stage == "waiting":
            room.publish()
        elif host_left:
            room.stage = "waiting"
            for survivor in room.players:
                survivor.reviewing = True
            room.broadcast("aborted", note="房主已离开，本局取消")
            room.publish()
        else:
            index = peer.race_index
            finish = room.finishes.get(index, -1)
            room.departures[index] = finish
            room.broadcast("withdrawn", seat=index, elapsed=finish)
            if room.stage == "loading" and all(p.ready for p in room.players):
                room.stage = "race"
                room.broadcast("go")
        peer.send("left", note="已退出房间")
        self.clean_invites()
        self.presence(peer)

    async def dispatch(self, peer, msg, ip):
        kind = msg.get("kind")
        if kind == "ping":
            peer.send("pong")
            return
        if kind in ("register", "login"):
            require(not peer.name, "请先退出当前账号")
            now = time.monotonic()
            self.attempts = {k: v for k, v in self.attempts.items() if v[0] > now}
            until, count = self.attempts.get(ip, (now + 60, 0))
            require(count < 20, "尝试过于频繁，请稍后再试")
            self.attempts[ip] = (until, count + 1)
            async with self.hash_slots:
                name = await asyncio.to_thread(self.accounts.verify, msg.get("name"), msg.get("password"), kind == "register")
            require(name.casefold() not in self.users, "这个账号已经在线")
            self.users[name.casefold()] = peer
            peer.name = name
            peer.send("auth", name=name)
            self.social_list(peer)
            self.presence(peer)
            return
        require(peer.name, "请先登录")
        room = peer.room
        if kind in ("friend_request","friend_accept","friend_decline","friend_remove","message","history","invite"):
            self.social_action(peer,msg,kind)
            return
        if kind in ("trial","records"):
            track, car, revision = msg.get("track"), msg.get("car"), msg.get("revision")
            require(track in TRACKS and car in CARS and type(revision) is int and 0 <= revision <= 65535, "无效成绩分组")
            if kind=="trial":
                require(not room and number(msg.get("elapsed"),1,86400), "无效计时赛成绩")
                self.records.trial(peer.name,track,revision,car,msg["elapsed"])
            else:
                peer.send("records",track=track,car=car,revision=revision,**self.records.read(peer.name,track,revision,car))
            return
        if kind=="decline_invite":
            peer.invites.pop(str(msg.get("room","")),None)
            self.social_list(peer)
            return
        if kind in ("create", "join","accept_invite"):
            if kind=="accept_invite":
                require(str(msg.get("room","")) in peer.invites,"房间邀请已失效")
            require(not room, "请先离开当前房间")
            pick = selection(msg)
            if kind == "create":
                require(msg.get("track") in TRACKS, "不支持的赛道")
                code = secrets.token_hex(3).upper()
                while code in self.rooms:
                    code = secrets.token_hex(3).upper()
                room = self.rooms[code] = Room(code, msg["track"], peer)
            else:
                room = self.rooms.get(str(msg.get("room", "")).strip().upper())
                require(room and room.stage == "waiting" and len(room.players) + room.bots < 4, "房间不存在、已满或已开赛")
                used = {p.pick["skin"] for p in room.players}
                if pick["skin"] in used:
                    pick["skin"] = RNG.choice([skin for skin in range(4) if skin not in used])
                room.players.append(peer)
            peer.room, peer.pick, peer.ready, peer.sequence = room, pick, False, 0
            peer.reviewing=False
            room.publish()
            self.clean_invites()
            self.presence(peer)
            return
        require(room is not None, "尚未加入房间")
        if kind=="returned" and room.stage=="waiting":
            peer.reviewing=False
            room.publish()
        elif kind in ("ready","state","frame","results") and room.stage=="waiting":
            return
        elif kind == "leave":
            self.leave(peer)
        elif peer.reviewing:
            raise Refused("请先返回房间")
        elif kind == "pick" and room.stage == "waiting":
            skin = msg.get("skin")
            require(type(skin) is int and 0 <= skin < 4, "无效车色")
            require(all(p is peer or p.pick["skin"] != skin for p in room.players), "车色已被占用")
            peer.pick["skin"] = skin
            room.publish()
        elif kind == "fit" and room.stage == "waiting":
            field, index = msg.get("field"), msg.get("delta")
            require(field in ("diff","wheel") and type(index) is int and 0 <= index < (3 if field=="diff" else 2),"无效配件")
            peer.pick[field] = index
            room.publish()
        elif kind == "configure" and room.stage == "waiting":
            field, change = msg.get("field"), msg.get("delta")
            require(type(change) is int and change in (-1, 1), "无效选择")
            if field in ("track", "bots"):
                require(peer is room.players[0], "仅房主可调整赛道和 AI")
                if field == "track":
                    room.track = TRACKS[(TRACKS.index(room.track) + change) % len(TRACKS)]
                else:
                    require(0 <= room.bots + change <= 4-len(room.players), "没有可用车位")
                    room.bots += change
                    self.clean_invites()
            elif field == "car":
                peer.pick[field] = CARS[(CARS.index(peer.pick[field]) + change) % len(CARS)]
            else:
                require(field in ("diff", "wheel"), "无效配件")
                peer.pick[field] = (peer.pick[field]+change) % (3 if field == "diff" else 2)
            room.publish()
        elif kind == "start" and room.stage == "waiting":
            require(room.players[0] is peer, "只有房主可以发车")
            room.start()
            self.clean_invites()
        elif kind == "ready" and room.stage == "loading":
            peer.ready = True
            if all(p.ready for p in room.players):
                room.stage = "race"
                room.broadcast("go")
        elif kind == "state" and room.stage == "race" and peer is not room.players[0]:
            seq = msg.get("sequence")
            require(type(seq) is int and peer.sequence < seq < 2**31 and number(msg.get("elapsed"),0,86400)
                    and valid_frame(msg.get("vehicle")), "无效车辆状态")
            peer.sequence = seq
            for other in room.players:
                if other is not peer:
                    other.send("state", seat=peer.race_index, sequence=seq, elapsed=msg["elapsed"], vehicle=msg["vehicle"])
        elif kind in ("frame", "results") and room.stage == "race" and peer is room.players[0]:
            cars = msg.get("cars")
            require(isinstance(cars, list) and len(cars) == room.bots+1 and all(valid_frame(c) for c in cars), "无效房主车辆快照")
            scores = msg.get("scores")
            require(isinstance(scores,list) and len(scores)==len(room.seats) and all(valid_score(s, room.track) for s in scores), "无效计时数据")
            require(number(msg.get("elapsed"), 0, 86400), "无效比赛时间")
            for i, finish in room.departures.items():
                scores[i] = dict(scores[i], finish=finish)
            for i,s in enumerate(scores):
                if i not in room.departures and s["finish"] >= 0:
                    room.finishes.setdefault(i,s["finish"])
            if kind == "results":
                self.records.finish(room,scores)
                room.stage = "waiting"
                for p in room.players:
                    p.reviewing = True
            for other in room.players[1:]:
                other.send(kind, cars=cars, scores=scores, elapsed=msg["elapsed"])
            if kind=="results":
                room.publish()
        else:
            raise Refused("当前状态无法执行此操作")

    async def client(self, reader, writer):
        peer = Peer(writer)
        self.connections += 1
        try:
            if self.connections > 64:
                return
            ip = writer.get_extra_info("peername")[0]
            peer.send("hello", version=VERSION)
            window, messages = time.monotonic(), 0
            while raw := await asyncio.wait_for(reader.readline(), 25):
                if time.monotonic() - window >= 1:
                    window, messages = time.monotonic(), 0
                messages += 1
                if messages > 120:
                    break
                try:
                    msg = json.loads(raw)
                    require(isinstance(msg, dict), "无效消息")
                    await self.dispatch(peer, msg, ip)
                except Refused as exc:
                    context = {}
                    if isinstance(msg, dict) and isinstance(msg.get("kind"), str):
                        action = msg["kind"][:24]
                        context["action"] = action
                        if action in ("history", "message", "invite") and isinstance(msg.get("name"), str):
                            context["name"] = msg["name"][:24]
                        if action == "records":
                            context.update(track=msg.get("track") if msg.get("track") in TRACKS else "",
                                           car=msg.get("car") if msg.get("car") in CARS else "",
                                           revision=msg.get("revision") if type(msg.get("revision")) is int and 0<=msg["revision"]<=65535 else -1)
                    peer.send("error", note=str(exc), **context)
                await asyncio.wait_for(writer.drain(), 5)
        except (ValueError, ConnectionError, OSError, asyncio.TimeoutError, RecursionError):
            pass
        finally:
            self.leave(peer)
            if peer.name:
                self.users.pop(peer.name.casefold(), None)
                self.presence(peer)
            self.connections -= 1
            writer.close()


async def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--bind", default="0.0.0.0")
    parser.add_argument("--port", type=int, default=28461)
    parser.add_argument("--data", type=Path, default=HERE / "data")
    parser.add_argument("--config", type=Path, default=HERE.parent / "Assets/StreamingAssets/apex-server.json")
    parser.add_argument("--stop", action="store_true", help="Ask this local server instance to exit")
    args = parser.parse_args()
    stop_file = args.data / "stop.request"
    if args.stop:
        if args.data.is_dir():
            stop_file.touch()
        return
    context = setup_identity(args.data, args.config)
    server = Server(Accounts(args.data / "accounts.sqlite3"))
    async with await asyncio.start_server(server.client, args.bind, args.port, ssl=context,
                                          ssl_handshake_timeout=8, limit=32768) as listener:
        print(f"Apex server listening on {args.bind}:{args.port} (TLS), protocol {VERSION}", flush=True)
        stop_file.unlink(missing_ok=True)
        while not stop_file.exists():
            await asyncio.sleep(.5)
        stop_file.unlink(missing_ok=True)


if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        pass
