"""Friend requests and conversations share the existing account database."""
from contextlib import closing
import sqlite3


class Refused(ValueError):
    pass


def require(ok, reason):
    if not ok:
        raise Refused(reason)


class SocialStore:
    def __init__(self, path):
        self.path = path
        with closing(sqlite3.connect(path)) as db, db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS friends (
                    a TEXT NOT NULL, b TEXT NOT NULL, requester TEXT NOT NULL, accepted INTEGER NOT NULL,
                    PRIMARY KEY(a,b));
                CREATE TABLE IF NOT EXISTS chat (
                    id INTEGER PRIMARY KEY, sender TEXT NOT NULL, recipient TEXT NOT NULL,
                    body TEXT NOT NULL, seen INTEGER NOT NULL DEFAULT 0);
                CREATE INDEX IF NOT EXISTS chat_pair ON chat(sender,recipient,id);
                CREATE INDEX IF NOT EXISTS chat_unread ON chat(recipient,seen,sender);
            """)

    def contacts(self, name):
        key = name.casefold()
        with closing(sqlite3.connect(self.path)) as db:
            rows = db.execute("""
                SELECT u.name,f.requester,f.accepted,
                    (SELECT count(*) FROM chat WHERE sender=u.id AND recipient=? AND seen=0)
                FROM friends f JOIN accounts u ON u.id=CASE WHEN f.a=? THEN f.b ELSE f.a END
                WHERE f.a=? OR f.b=? ORDER BY u.id""", (key,)*4)
            return [dict(name=n, relation="friend" if ok else "outgoing" if sender==key else "incoming",
                         unread=count) for n,sender,ok,count in rows]

    def act(self, user, target, action, body="", before=0):
        require(isinstance(target,str) and 1<=len(target.strip())<=24, "请输入好友账号")
        me, other = user.casefold(), target.strip().casefold()
        require(me!=other, "请选择其他车手")
        pair=tuple(sorted((me,other)))
        with closing(sqlite3.connect(self.path)) as db, db:
            account=db.execute("SELECT name FROM accounts WHERE id=?", (other,)).fetchone()
            require(account, "没有找到这个账号")
            row=db.execute("SELECT requester,accepted FROM friends WHERE a=? AND b=?",pair).fetchone()
            if action=="friend_request":
                require(not row,"已经是好友或已有好友申请")
                for key in pair:
                    count=db.execute("SELECT count(*) FROM friends WHERE a=? OR b=?", (key,key)).fetchone()[0]
                    require(count<100,"好友与待处理申请已满")
                db.execute("INSERT INTO friends VALUES(?,?,?,0)",(*pair,me))
            elif action in ("friend_accept","friend_decline"):
                require(row and not row[1] and row[0]==other,"这条好友申请已失效")
                sql="UPDATE friends SET accepted=1" if action=="friend_accept" else "DELETE FROM friends"
                db.execute(sql+" WHERE a=? AND b=?",pair)
            elif action=="friend_remove":
                require(not row or row[1],"这是一条待处理的好友申请")
                db.execute("DELETE FROM friends WHERE a=? AND b=? AND accepted=1",pair)
            else:
                require(row and row[1],"请先成为好友")
                if action=="message":
                    require(isinstance(body,str) and 0<len(body.strip())<=240,"消息限 1–240 个字符")
                    db.execute("INSERT INTO chat(sender,recipient,body) VALUES(?,?,?)",
                               (me,other," ".join(body.strip().splitlines())))
                elif action=="history":
                    require(type(before) is int and 0<=before<2**63,"无效的消息页")
                    rows=db.execute("""
                        SELECT c.id,u.name,c.body FROM chat c JOIN accounts u ON u.id=c.sender
                        WHERE ((sender=? AND recipient=?) OR (sender=? AND recipient=?))
                        AND (?=0 OR c.id<?) ORDER BY c.id DESC LIMIT 7""",(me,other,other,me,before,before)).fetchall()
                    if not before:
                        db.execute("UPDATE chat SET seen=1 WHERE sender=? AND recipient=? AND seen=0",(other,me))
                    return account[0],dict(lines=[dict(id=i,name=n,body=t) for i,n,t in reversed(rows[:6])],
                                           more=len(rows)>6, before=before)
            return account[0],None
