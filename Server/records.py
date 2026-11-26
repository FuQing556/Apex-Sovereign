"""Persistent time trials and completed multiplayer races."""
import json
import sqlite3
from contextlib import closing


class Records:
    def __init__(self, path):
        self.path = path
        with closing(sqlite3.connect(path)) as db, db:
            db.executescript("""
                CREATE TABLE IF NOT EXISTS trial_best (
                    account TEXT, track TEXT, revision INTEGER, car TEXT, elapsed REAL NOT NULL,
                    PRIMARY KEY(account,track,revision,car));
                CREATE TABLE IF NOT EXISTS race_result (
                    round_id TEXT, account TEXT, track TEXT, standings TEXT,
                    PRIMARY KEY(round_id,account));
                CREATE INDEX IF NOT EXISTS result_driver ON race_result(account);
            """)

    def trial(self, name, track, revision, car, elapsed):
        with closing(sqlite3.connect(self.path)) as db, db:
            db.execute("""INSERT INTO trial_best VALUES(?,?,?,?,?)
                ON CONFLICT(account,track,revision,car) DO UPDATE SET elapsed=min(elapsed,excluded.elapsed)""",
                       (name.casefold(), track, revision, car, elapsed))

    def finish(self, room, scores):
        rows = []
        for i, (seat, score) in enumerate(zip(room.seats, scores)):
            elapsed = room.departures.get(i, score["finish"])
            rows.append(dict(name=seat["name"] or ("走线手","漂移手","追击手")[seat["role"]-1],
                             car=seat["car"], elapsed=elapsed, retired=i in room.departures and elapsed<0,
                             progress=score["progress"], slot=seat["slot"]))
        rows.sort(key=lambda r: (r["elapsed"]<0, r["retired"], r["elapsed"] if r["elapsed"]>=0 else -r["progress"], r["slot"]))
        standings = json.dumps(rows, ensure_ascii=False)
        with closing(sqlite3.connect(self.path)) as db, db:
            db.executemany("INSERT OR IGNORE INTO race_result VALUES(?,?,?,?)",
                           [(room.round_id, s["name"].casefold(), room.track, standings) for s in room.seats if s["role"]==0])

    def read(self, name, track, revision, car):
        key = name.casefold()
        with closing(sqlite3.connect(self.path)) as db:
            best = db.execute("""SELECT a.name,t.elapsed FROM trial_best t JOIN accounts a ON a.id=t.account
                WHERE t.track=? AND t.revision=? AND t.car=? AND (t.account=? OR EXISTS
                (SELECT 1 FROM friends f WHERE f.accepted=1 AND
                ((f.a=? AND f.b=t.account) OR (f.b=? AND f.a=t.account))))
                ORDER BY t.elapsed,a.id""", (track,revision,car,key,key,key))
            board = [dict(name=n, elapsed=t) for n,t in best]
            history = [dict(track=t, drivers=json.loads(rows)) for t,rows in db.execute(
                "SELECT track,standings FROM race_result WHERE account=? ORDER BY rowid DESC LIMIT 10",(key,))]
        return dict(board=board, races=history)
