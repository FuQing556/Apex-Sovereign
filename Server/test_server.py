import asyncio
import json
from pathlib import Path
import tempfile
import unittest
from server import Accounts, Peer, Refused, Server


class Sink:
    def __init__(self):
        self.messages = []
        self.transport = self

    def is_closing(self):
        return False

    def get_write_buffer_size(self):
        return 0

    def write(self, data):
        self.messages.append(json.loads(data))


class RoomTest(unittest.IsolatedAsyncioTestCase):
    async def asyncSetUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.db = Path(directory.name) / "accounts.db"
        self.game = Server(Accounts(self.db))
        self.peers = [Peer(Sink()) for _ in range(4)]
        for n, p in enumerate(self.peers):
            await self.send(p, "register", name=f"车手{n}", password="test-only-123")
        self.pick = dict(track="MarinaBay", car="Okuibuki", skin=1, diff=2, wheel=1, full=False)

    async def send(self, peer, kind, **fields):
        await self.game.dispatch(peer, dict(kind=kind, **fields), "loopback")

    async def test_colors_roster_and_authority(self):
        for count in (2, 3, 4):
            host, guest, *others = self.peers
            await self.send(host, "create", **self.pick)
            room = host.room
            for p in self.peers[1:count]:
                used = {member.pick["skin"] for member in room.players}
                await self.send(p, "join", room=room.code, **dict(self.pick, car="Zhuzhou155"))
                self.assertIn(p.pick["skin"], set(range(4)) - used)
                self.assertEqual(p.writer.messages[-1]["seats"][-1]["skin"], p.pick["skin"])
                with self.assertRaises(Refused):
                    await self.send(p, "pick", skin=1)
            with self.assertRaises(Refused):
                await self.send(guest, "start")
            for _ in range(4-count):
                await self.send(host,"configure",field="bots",delta=1)
            await self.send(host, "start")
            self.assertEqual({s["skin"] for s in room.seats}, set(range(4)))
            self.assertEqual({s["slot"] for s in room.seats}, set(range(4)))
            self.assertEqual(len({(s["role"],s["car"]) for s in room.seats[count:]}), 4-count)
            for p, seat in zip(room.players, room.seats):
                self.assertEqual(dict(p.pick, name=p.name, role=0, slot=seat["slot"]), seat)
            for p in room.players:
                self.assertEqual(room.stage, "loading")
                await self.send(p, "ready")
            xyz = dict(x=0,y=0,z=0)
            q = dict(**xyz,w=1)
            wheel = dict(hub=xyz,normal=xyz,depth=.32,steer=0,load=2000,slip=0,cover=1)
            frame = dict(position=xyz,rotation=q,velocity=xyz,angular=xyz,tyres=[q]*4,wheels=[wheel]*4,
                         gear=0,resetGeneration=0,speed=0,forward=0,rpm=1000,beta=0,steer=0)
            score = dict(next=0,passed=15,progress=15,finish=120)
            # Previous clients omit this optional presentation field.
            if count == 3:
                frame["brakeLights"] = True
            with self.assertRaises(Refused):
                await self.send(guest,"state",sequence=1,elapsed=1,vehicle=dict(frame,brakeLights="on"))
            before = len(guest.writer.messages)
            await self.send(guest,"state",seat=0,sequence=1,elapsed=1,vehicle=frame)
            self.assertEqual(host.writer.messages[-1]["seat"],1)
            self.assertEqual(host.writer.messages[-1]["vehicle"],frame)
            self.assertEqual(len(guest.writer.messages),before)
            for other in room.players[2:]:
                self.assertEqual(other.writer.messages[-1]["vehicle"],frame)
            with self.assertRaises(Refused):
                await self.send(guest,"state",sequence=1,elapsed=1,vehicle=frame)
            with self.assertRaises(Refused):
                await self.send(guest,"results",cars=[frame],scores=[score]*4,elapsed=5)
            with self.assertRaises(Refused):
                await self.send(host,"frame",cars=[frame]*4,scores=[score]*4,elapsed=1)
            await self.send(host,"results",cars=[frame]*(1+4-count),scores=[score]*4,elapsed=120)
            self.assertEqual(guest.writer.messages[-2]["kind"], "results")
            self.assertTrue(all(p.reviewing for p in room.players))
            await self.send(host,"returned")
            with self.assertRaises(Refused):
                await self.send(host,"start")
            for p in room.players[1:]:
                await self.send(p,"returned")
            await self.send(host,"start")
            self.assertTrue(all(not p.ready and p.sequence==0 for p in room.players))
            self.assertEqual(host.room.code,room.code)
            await self.send(host,"leave")
            self.assertEqual(room.stage,"waiting")
            self.assertEqual(room.players[0],guest)
            for p in list(room.players):
                self.assertIs(p.room,room)
                await self.send(p,"leave")

    async def test_departures_loading_racing_and_history(self):
        host,b,c,_=self.peers
        await self.send(host,"create",**self.pick)
        room=host.room
        for peer in (b,c):
            await self.send(peer,"join",room=room.code,**self.pick)
        await self.send(host,"start")
        await self.send(host,"ready")
        await self.send(c,"ready")
        self.game.leave(b)
        self.assertEqual([m["kind"] for m in c.writer.messages[-2:]],["withdrawn","go"])
        self.assertEqual(c.race_index,2)
        self.assertEqual(room.departures,{1:-1})
        self.game.leave(host)
        self.assertEqual(c.writer.messages[-2]["kind"],"aborted")
        self.assertIs(c.room,room)
        self.assertEqual(room.players,[c])
        self.assertTrue(c.reviewing)
        self.assertFalse(self.game.records.read(c.name,"Ridge",0,"Okuibuki")["races"])
        await self.send(c,"returned")
        await self.send(c,"configure",field="bots",delta=1)
        await self.send(c,"start")
        await self.send(c,"ready")
        self.assertEqual(c.race_index,0)

    async def test_trial_groups_history_and_privacy(self):
        host,b,c,_=self.peers
        group=dict(track="MarinaBay",car="Okuibuki",revision=2)
        for peer,time in ((host,102),(host,120),(b,75),(c,90)):
            await self.send(peer,"trial",elapsed=time,**group)
        await self.send(host,"trial",elapsed=64,**dict(group,revision=1))
        await self.send(host,"trial",elapsed=61,**dict(group,car="Zhuzhou155"))
        with self.assertRaises(Refused):
            await self.send(host,"trial",elapsed=float("nan"),**group)
        await self.send(host,"friend_request",name=b.name)
        await self.send(host,"records",**group)
        self.assertEqual(host.writer.messages[-1]["board"],[dict(name=host.name,elapsed=102)])
        await self.send(b,"friend_accept",name=host.name)
        await self.send(host,"records",**group)
        self.assertEqual([r["elapsed"] for r in host.writer.messages[-1]["board"]],[75,102])
        await self.send(host,"create",**self.pick)
        room=host.room
        await self.send(b,"join",room=room.code,**self.pick)
        await self.send(host,"start")
        await self.send(host,"ready")
        await self.send(b,"ready")
        self.game.leave(b)
        self.assertEqual(room.stage,"race")
        self.assertTrue(any(m["kind"]=="withdrawn" and m["seat"]==1 for m in host.writer.messages))
        xyz=dict(x=0,y=0,z=0)
        rot=dict(**xyz,w=1)
        wheel=dict(hub=xyz,normal=xyz,depth=0,steer=0,load=0,slip=0,cover=1)
        frame=dict(position=xyz,rotation=rot,velocity=xyz,angular=xyz,tyres=[rot]*4,wheels=[wheel]*4,
                   gear=0,resetGeneration=0,speed=0,forward=0,rpm=0,beta=0,steer=0)
        score=dict(passed=15,next=0,progress=15,finish=110)
        for _ in range(2):
            await self.send(host,"results",cars=[frame],scores=[score,score],elapsed=110)
        reopened=Server(Accounts(self.db))
        for peer in (host,b):
            result=reopened.records.read(peer.name,"MarinaBay",2,"Okuibuki")["races"]
            self.assertEqual(len(result),1)
            self.assertEqual(result[0]["drivers"][0]["name"],host.name)
            self.assertTrue(result[0]["drivers"][1]["retired"])
        self.assertFalse(reopened.records.read(c.name,"MarinaBay",2,"Okuibuki")["races"])

    async def test_friends_invites_and_offline_messages(self):
        a,b,c,_=self.peers
        with self.assertRaises(Refused):
            await self.send(a,"message",name=b.name,body="hello")
        await self.send(a,"friend_request",name=b.name)
        with self.assertRaises(Refused):
            await self.send(a,"friend_accept",name=b.name)
        await self.send(b,"friend_accept",name=a.name)
        await self.send(a,"create",**self.pick)
        await self.send(a,"invite",name=b.name)
        with self.assertRaises(Refused):
            await self.send(c,"accept_invite",room=a.room.code,**self.pick)
        await self.send(b,"decline_invite",room=a.room.code)
        self.assertFalse(b.invites)
        await self.send(a,"invite",name=b.name)
        for _ in range(3):
            await self.send(a,"configure",field="bots",delta=1)
        self.assertFalse(b.invites)
        await self.send(a,"configure",field="bots",delta=-1)
        await self.send(a,"invite",name=b.name)
        await self.send(b,"accept_invite",room=a.room.code,**self.pick)
        self.assertIs(a.room,b.room)
        self.assertFalse(b.invites)
        await self.send(b,"leave")
        self.game.users.pop(b.name.casefold())
        for i in range(8):
            await self.send(a,"message",name=b.name,body="留言"+str(i))
        self.game=Server(Accounts(self.db))
        b=Peer(Sink())
        await self.send(b,"login",name=self.peers[1].name,password="test-only-123")
        self.assertEqual(b.writer.messages[-1]["contacts"][0]["unread"],8)
        await self.send(b,"history",name=a.name)
        newest=b.writer.messages[-2]
        self.assertEqual([m["body"] for m in newest["lines"]],["留言"+str(i) for i in range(2,8)])
        self.assertEqual(b.writer.messages[-1]["contacts"][0]["unread"],0)
        await self.send(b,"history",name=a.name,before=newest["lines"][0]["id"])
        self.assertEqual([m["body"] for m in b.writer.messages[-2]["lines"]],["留言0","留言1"])
        with self.assertRaises(Refused):
            await self.send(c,"history",name=b.name)

    async def test_remove_friend_both_lists_and_invites(self):
        a,b,c,_=self.peers
        await self.send(a,"friend_request",name=b.name)
        with self.assertRaises(Refused):
            await self.send(a,"friend_remove",name=b.name)
        await self.send(b,"friend_accept",name=a.name)
        await self.send(a,"friend_request",name=c.name)
        await self.send(c,"friend_accept",name=a.name)
        await self.send(a,"create",**self.pick)
        await self.send(a,"invite",name=b.name)
        await self.send(a,"invite",name=c.name)
        await self.send(b,"friend_remove",name=a.name)
        self.assertEqual(b.writer.messages[-1],dict(kind="social",contacts=[],invites=[]))
        self.assertEqual([x["name"] for x in a.writer.messages[-1]["contacts"]],[c.name])
        self.assertIn(a.room.code,c.invites)
        with self.assertRaises(Refused):
            await self.send(b,"accept_invite",room=a.room.code,**self.pick)
        for kind in ("history","message","invite"):
            with self.assertRaises(Refused):
                await self.send(a,kind,name=b.name,body="hello")
        await self.send(a,"friend_remove",name=b.name)
        self.game=Server(Accounts(self.db))
        returning=Peer(Sink())
        await self.send(returning,"login",name=b.name,password="test-only-123")
        self.assertFalse(returning.writer.messages[-1]["contacts"])
        await self.send(returning,"friend_request",name=a.name)
        self.assertEqual(returning.writer.messages[-1]["contacts"][0]["relation"],"outgoing")

    async def test_room_configuration(self):
        a,b,*_=self.peers
        await self.send(a,"create",**self.pick)
        await self.send(b,"join",room=a.room.code,**dict(self.pick,skin=0))
        self.assertEqual(b.pick["skin"],0)
        await self.send(b,"configure",field="car",delta=1)
        await self.send(b,"fit",field="diff",delta=0)
        self.assertEqual(b.pick["car"],"Zhuzhou155")
        self.assertEqual(a.pick["diff"],2)
        for field in ("track","bots"):
            with self.assertRaises(Refused):
                await self.send(b,"configure",field=field,delta=1)
            await self.send(a,"configure",field=field,delta=1)
        self.assertEqual(b.writer.messages[-1]["track"],"Ridge")
        await self.send(a,"configure",field="bots",delta=-1)
        await self.send(a,"start")
        self.assertEqual(len(a.room.seats),2)
        with self.assertRaises(Refused):
            await self.send(b,"configure",field="car",delta=1)

    async def test_claim_release_and_persistence(self):
        a,b,c,_ = self.peers
        await self.send(a,"create",**self.pick)
        for p, skin in ((b,0),(c,2)):
            await self.send(p,"join",room=a.room.code,**dict(self.pick,skin=skin))
        results = await asyncio.gather(self.send(b,"pick",skin=3),self.send(c,"pick",skin=3),return_exceptions=True)
        self.assertEqual(sum(isinstance(r,Refused) for r in results),1)
        await self.send(b,"leave")
        await self.send(c,"pick",skin=3)
        with self.assertRaises(Refused):
            await self.send(Peer(Sink()),"login",name=a.name,password="bad-password")
        self.assertEqual(Accounts(self.db).verify(a.name,"test-only-123",False),a.name)


if __name__ == "__main__":
    unittest.main()
