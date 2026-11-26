"""Loopback peer for OnlinePairCheck withdrawal and trial regressions (Python 3.11+)."""
import asyncio,json,ssl,sys,time
from pathlib import Path
root=Path(__file__).resolve().parents[2]
sys.path.insert(0,str(root/"Server"))
from server import Accounts,Server
async def waitfile(name):
    async with asyncio.timeout(120):
        while not (folder/name).exists():
            await asyncio.sleep(.1)
    return (folder/name).read_text(encoding="utf-8-sig")
class Client:
    async def open(self,name):
        ctx=ssl.create_default_context(cafile=root/"Server/data/host.crt")
        ctx.check_hostname=False
        self.reader,self.writer=await asyncio.open_connection("127.0.0.1",28462,ssl=ctx)
        await self.read("hello")
        await self.send("register",name=name,password="test-only-password")
        await self.read("auth")
    async def send(self,kind,**fields):
        self.writer.write((json.dumps(dict(kind=kind,**fields))+"\n").encode())
        await self.writer.drain()
    async def read(self,kind):
        async with asyncio.timeout(120):
            while raw:=await self.reader.readline():
                m=json.loads(raw)
                if m["kind"]=="error": raise Exception(m)
                if m["kind"]==kind:return m
            raise EOFError()
    async def close(self):
        self.writer.close()
        try:
            await self.writer.wait_closed()
        except ssl.SSLError as error:
            # A last race frame can arrive after this peer initiates TLS shutdown.
            if error.reason != "APPLICATION_DATA_AFTER_CLOSE_NOTIFY":
                raise
async def lobby_friend():
    await waitfile("open-social")
    friend=Client()
    await friend.open("车队领航")
    (folder/"friend-online").write_text("ok")
    while True:
        contacts=(await friend.read("social"))["contacts"]
        request=next((c for c in contacts if c["relation"]=="incoming"),None)
        if request:
            await friend.send("friend_accept",name=request["name"])
            break
    requester=Client()
    await requester.open("试跑搭档")
    await requester.send("friend_request",name=request["name"])
    await requester.read("notice")
    await requester.close()
    sender=(await friend.read("message_notice"))["name"]
    await friend.send("message",name=sender,body="收到，发车见")
    await friend.read("sent")
    await friend.send("create",track="Ridge",car="Okuibuki",skin=0,diff=0,wheel=0)
    await friend.read("room")
    await friend.send("invite",name=sender)
    while len((await friend.read("room"))["seats"])!=2:
        pass
    while len((await friend.read("room"))["seats"])!=1:
        pass
    while any(c["name"]==sender for c in (await friend.read("social"))["contacts"]):
        pass
    (folder/"peer-removed").write_text("ok")
    await friend.close()

async def main():
    ctx=ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(root/"Server/data/host.crt",root/"Server/data/host.key")
    game=Server(Accounts(folder/"qa.sqlite3"))
    server=await asyncio.start_server(game.client,"127.0.0.1",28462,ssl=ctx,limit=32768)
    pick=dict(track="Ridge",car="Okuibuki",skin=0,diff=0,wheel=0)
    async with server:
        if (folder/"test-lobby").exists():
            await lobby_friend()
        code=await waitfile("code.txt")
        guest=Client()
        await guest.open("退赛车手")
        await guest.send("join",room=code,**pick)
        await guest.read("load")
        await guest.send("ready")
        await guest.read("go")
        await waitfile("green")
        await guest.close()
        host=Client()
        await host.open("次局房主")
        await host.send("create",**pick)
        (folder/"guest-room").write_text((await host.read("room"))["room"])
        while len((await host.read("room"))["seats"])!=2:pass
        await host.send("start")
        await host.read("load")
        await host.send("ready")
        await host.read("go")
        xyz=dict(x=0,y=0,z=0)
        rot=dict(**xyz,w=1)
        wheel=dict(hub=xyz,normal=xyz,depth=0,steer=0,load=0,slip=0,cover=1)
        frame=dict(position=xyz,rotation=rot,velocity=xyz,angular=xyz,tyres=[rot]*4,wheels=[wheel]*4,
                   gear=0,resetGeneration=0,speed=0,forward=0,rpm=0,beta=0,steer=0)
        score=dict(next=1,passed=0,progress=0,finish=-1)
        started=time.monotonic()
        while not (folder/"drop-host").exists() and time.monotonic()-started<100:
            await host.send("frame",cars=[frame],scores=[score,score],elapsed=time.monotonic()-started)
            await asyncio.sleep(.08)
        await host.close()
        await waitfile("pass")
if __name__=="__main__":
    folder=Path(sys.argv[1]).resolve()
    folder.mkdir(parents=True, exist_ok=True)
    (folder/"test-withdrawal").touch()
    (folder/"test-trials").touch()
    if "--lobby" in sys.argv[2:]:
        (folder/"test-lobby").touch()
    asyncio.run(main())
