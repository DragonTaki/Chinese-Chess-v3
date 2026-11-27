import json, os, socket, ssl, time
ADDR=("127.0.0.1",18080)
# The server only speaks TLS 1.3; trust the run's self-signed certificate (run.sh sets E2E_CERT).
TLS=ssl.create_default_context(cafile=os.environ["E2E_CERT"])
TLS.minimum_version=ssl.TLSVersion.TLSv1_3
# A player in a game must send a Heartbeat at least every second (the client's interval is 300 ms)
# or the server drops it. Single-threaded (no concurrent use of one TLS socket): every logged-in
# connection with hb set gets a Heartbeat every HB_INTERVAL from tick(), which runs while any read
# waits (Conn.readline) and in wait() (instead of time.sleep). Conn reads with its own line buffer,
# so a read timeout loses nothing (unlike socket.makefile).
HB_INTERVAL=0.3
CONNS=[]
class Conn:
    def __init__(self,sock):
        self.sock=sock; self.buf=b""; self.end=None; self.hb=False; self.last=0.0; self.closed=False
        CONNS.append(self)
    def sendall(self,b): self.sock.sendall(b)
    # Reads fail with socket.timeout from t s after this call on (None: never), across any lines.
    def settimeout(self,t): self.end=None if t is None else time.monotonic()+t
    def close(self):
        self.closed=True; self.sock.close()
    def readline(self):
        end=self.end
        while b"\n" not in self.buf:
            tick()
            left=None if end is None else end-time.monotonic()
            if left is not None and left<=0: raise socket.timeout("read timed out")
            self.sock.settimeout(0.05 if left is None else max(0.01,min(0.05,left)))
            try: d=self.sock.recv(65536)
            except (socket.timeout, ssl.SSLWantReadError): continue
            if not d:  # the server closed the connection
                line,self.buf=self.buf,b""; return line.decode()
            self.buf+=d
        line,_,self.buf=self.buf.partition(b"\n"); return line.decode()+"\n"
def tick():
    now=time.monotonic()
    for c in CONNS:
        if c.hb and not c.closed and now-c.last>=HB_INTERVAL:
            c.last=now
            try: c.sock.sendall((json.dumps({"type":"Heartbeat","senderId":"","roomId":"","data":"","token":""})+"\n").encode())
            except OSError: c.closed=True
def wait(t):
    end=time.monotonic()+t
    while True:
        tick(); left=end-time.monotonic()
        if left<=0: return
        time.sleep(min(0.05,left))
def conn():
    c=Conn(TLS.wrap_socket(socket.create_connection(ADDR), server_hostname="127.0.0.1")); return c,c
def send(s,t,data,sid="client-guid"):
    s.sendall((json.dumps({"type":t,"senderId":sid,"roomId":"","data":data,"token":""})+"\n").encode())
def recv(f,skip_hb=True):
    while True:
        p=json.loads(f.readline())
        if skip_hb and p["type"]=="Heartbeat": continue
        return p
def login(email,pw,version="v1.0.0"):
    s,f=conn()
    send(s,"AuthRequest",json.dumps({"version":version}))
    p=recv(f)
    if p["type"]=="AuthResponse": return s,f,p
    send(s,"AuthRequest",json.dumps({"username":email,"password":pw}))
    p=recv(f); s.hb=p["data"]=="Taki"
    return s,f,p
res={}
s,f,p=login("1@test.com","1"); res["valid login"]=(p["type"],p["data"],bool(p["token"]))
w=recv(f); res["welcome"]=w["type"]
s2,f2,p2=login("2@test.com","2"); recv(f2)
send(s,"Chat","hello","spoofed-id")
c=recv(f2); res["chat relayed"]=(c["type"],c["data"],c["senderId"],c["token"])
send(s,"GameAction","")
e=recv(f); res["unsupported"]=(e["type"],e["data"])
s.settimeout(5); hb=None
for _ in range(10):
    p=json.loads(f.readline())
    if p["type"]=="Heartbeat": hb=p; break
s.settimeout(None)
res["server heartbeat has token"]=bool(hb and hb["token"])
_,_,p=login("1@test.com","wrong"); res["wrong password"]=(p["type"],p["data"])
_,_,p=login("1@test.com","1","v0.0.0"); res["version mismatch"]=(p["type"],p["data"])
_,_,p=login("","",); res["missing creds"]=(p["type"],p["data"])
# Custom rooms (自訂房間): create, list, join, ready, leave; bad settings and closed kinds/modes refused.
timer={"mode":"CountDown","totalMinutes":10,"stepSeconds":60,"stepTimer":True,"incrementSeconds":5}
custom={"kind":"Traditional","mode":"Custom","rules":{"canGeneralSeeGeneral":True},"timer":timer,"firstMover":"Random","allowPause":False}
send(s,"CreateRoom",json.dumps(dict(custom,kind="Flip"))); e=recv(f); res["room: closed kind"]=(e["type"],e["data"])
send(s,"CreateRoom",json.dumps(dict(custom,mode="Ranked"))); e=recv(f); res["room: closed mode"]=(e["type"],e["data"])
send(s,"CreateRoom",json.dumps(dict(custom,rules={"noSuchRule":True}))); e=recv(f); res["room: bad rule"]=(e["type"],e["data"])
send(s,"CreateRoom",json.dumps(dict(custom,extra=1))); e=recv(f); res["room: unknown field"]=(e["type"],e["data"][:11])
send(s,"CreateRoom",json.dumps(custom)); st=recv(f); room=json.loads(st["data"])
res["room: created"]=(st["type"],len(room["roomId"]),room["state"],[x and x["id"] for x in room["seats"]],room["hostId"])
send(s,"CreateRoom",json.dumps(custom)); e=recv(f); res["room: create twice"]=(e["type"],e["data"])
send(s2,"RoomList",""); l=recv(f2); res["room: listed"]=(l["type"],[r["roomId"] for r in json.loads(l["data"])]==[room["roomId"]])
send(s2,"JoinRoom",json.dumps({"roomId":"000000"})); e=recv(f2); res["room: join unknown"]=(e["type"],e["data"])
send(s2,"JoinRoom",json.dumps({"roomId":room["roomId"]}))
a=json.loads(recv(f)["data"]); b=json.loads(recv(f2)["data"])
res["room: joined (both told)"]=(a==b,[x and x["name"] for x in a["seats"]])
send(s,"Ready",json.dumps({"ready":True})); recv(f); b=json.loads(recv(f2)["data"])
res["room: ready shown"]=[x["ready"] for x in b["seats"]]
send(s,"LeaveRoom",""); b=json.loads(recv(f2)["data"])
res["room: host left, guest is host, ready cleared"]=(b["hostId"]==b["seats"][1]["id"],b["seats"][0],[x and x["ready"] for x in b["seats"]])
send(s,"LeaveRoom",""); e=recv(f); res["room: leave outside a room"]=(e["type"],e["data"])

# A Traditional game in a custom room (host moves first): start, moves checked by the rules host,
# wrong turn and illegal moves refused, resign, the record written.
def until(f,t):
    while True:
        p=recv(f)
        if p["type"]==t: return p
        if p["type"]=="Error": raise RuntimeError("waiting for %s, got Error %s" % (t,p["data"]))
# drain reads what is pending (e.g. the RoomState of the other player leaving after this one).
def drain(c,t=0.3):
    c.settimeout(t)
    try:
        while True: recv(c)
    except (socket.timeout, ValueError):
        pass
    c.settimeout(None)
send(s2,"LeaveRoom","")  # still in the room the host left above
send(s,"CreateRoom",json.dumps(dict(custom,firstMover="Host"))); rid=json.loads(until(f,"RoomState")["data"])["roomId"]
send(s2,"JoinRoom",json.dumps({"roomId":rid})); until(f2,"RoomState")
send(s,"Ready",json.dumps({"ready":True})); send(s2,"Ready",json.dumps({"ready":True}))
g1=json.loads(until(f,"StartGame")["data"]); g2=json.loads(until(f2,"StartGame")["data"])
res["game: started, host is Player1"]=(g1["yourSide"],g2["yourSide"],g1["position"]["toMove"],len(g1["position"]["pieces"]),g1["gameId"]==g2["gameId"])
res["clock: start clocks zero"]=(g1["clocks"]=={"sides":[{"usedMs":0,"stepMs":0}]*2,"toMove":0,"away":[False,False]},g1["clocks"]==g2["clocks"])
send(s2,"GameAction",json.dumps({"seq":1,"type":"move","from":[7,0],"to":[6,2]})); r=json.loads(until(f2,"GameUpdate")["data"])
res["game: not your turn"]=(r["seq"],r.get("rejected"))
send(s,"GameAction",json.dumps({"seq":1,"type":"move","from":[7,7],"to":[4,7]}))
u1=json.loads(until(f,"GameUpdate")["data"]); u2=json.loads(until(f2,"GameUpdate")["data"])
res["game: move from/to seen by both"]=(u1.get("from"),u1.get("to"),u2.get("from"),u2.get("to"))
res["game: 炮二平五 seen by both"]=(u1["record"]["notation"],u2["record"]["notation"],u1["position"]["toMove"],u1["ply"])
# Count down with 5 s increment: the mover's used is its move time (well under 1 s here) less 5 s.
mc=u1["clocks"]
res["clock: move updates used/step"]=(-5000<=mc["sides"][0]["usedMs"]<=-4000,mc["sides"][0]["stepMs"],mc["sides"][1],mc["toMove"],u2["clocks"]==mc)
send(s2,"GameAction",json.dumps({"seq":2,"type":"move","from":[7,0],"to":[6,2]})); until(f,"GameUpdate"); until(f2,"GameUpdate")
send(s,"GameAction",json.dumps({"seq":2,"type":"move","from":[0,9],"to":[1,7]})); r=json.loads(until(f,"GameUpdate")["data"])
res["game: illegal move refused"]=(r["seq"],r.get("rejected"))
send(s2,"GameAction",json.dumps({"seq":3,"type":"resign"}))
e1=json.loads(until(f,"EndGame")["data"]); e2=json.loads(until(f2,"EndGame")["data"])
res["game: resign ends it"]=(e1,e1==e2)
back=json.loads(until(f,"RoomState")["data"]); res["game: room waiting again"]=(back["state"],[x["ready"] for x in back["seats"]])
wait(0.5)
import sqlite3
row=sqlite3.connect(os.environ["E2E_DB"]).execute("select kind, mode, winner, reason, moves, players from games").fetchone()
res["game: record written"]=(row[0],row[1],row[2]==g1["players"][0]["id"],row[3],[m["notation"] for m in json.loads(row[4])],len(json.loads(row[5])))
row=sqlite3.connect(os.environ["E2E_DB"]).execute("select moves, clocks from games").fetchone()
mv=json.loads(row[0]); ck=json.loads(row[1])
res["game: record has move ms and clocks"]=(len(mv),all(0<=m["ms"]<5000 for m in mv),len(ck["sides"]),ck["toMove"],ck["away"],ck["sides"][0]["usedMs"]<0)

# Step time-up (步時 2 s): the host (Player1, to move) waits, loses by TimeUp; a move it sends just
# after the expiry is refused (the deadline timer usually ends the game first; the move then finds
# no game or a game over) and never applied.
send(s,"LeaveRoom",""); send(s2,"LeaveRoom",""); wait(0.3); drain(s); drain(s2)
fast=dict(custom,firstMover="Host",timer=dict(timer,stepSeconds=2,incrementSeconds=0))
send(s,"CreateRoom",json.dumps(fast)); rid=json.loads(until(f,"RoomState")["data"])["roomId"]
send(s2,"JoinRoom",json.dumps({"roomId":rid})); until(f2,"RoomState")
send(s,"Ready",json.dumps({"ready":True})); send(s2,"Ready",json.dumps({"ready":True}))
t1=json.loads(until(f,"StartGame")["data"]); until(f2,"StartGame")
wait(2.3)
send(s,"GameAction",json.dumps({"seq":1,"type":"move","from":[7,7],"to":[4,7]}))
end1=reply=None; accepted=False
while end1 is None or reply is None:
    p=recv(f)
    if p["type"]=="EndGame": end1=json.loads(p["data"])
    elif p["type"]=="Error": reply=p["data"]
    elif p["type"]=="GameUpdate":
        d=json.loads(p["data"])
        if d.get("rejected"): reply=d["rejected"]
        else: accepted=True
end2=json.loads(until(f2,"EndGame")["data"])
res["clock: step time-up ends game"]=(end1,end1==end2)
res["clock: late move rejected"]=(reply,accepted)
wait(0.5)
row=sqlite3.connect(os.environ["E2E_DB"]).execute("select winner, reason, moves from games where id=?",(t1["gameId"],)).fetchone()
res["clock: time-up recorded"]=(row[0]==t1["players"][1]["id"],row[1],json.loads(row[2]))

# Periodic TimerSync (every 3 s): a running game sends both players the clocks; none after it ends.
send(s,"LeaveRoom",""); send(s2,"LeaveRoom",""); wait(0.3); drain(s); drain(s2)
send(s,"CreateRoom",json.dumps(dict(custom,firstMover="Host"))); rid=json.loads(until(f,"RoomState")["data"])["roomId"]
send(s2,"JoinRoom",json.dumps({"roomId":rid})); until(f2,"RoomState")
send(s,"Ready",json.dumps({"ready":True})); send(s2,"Ready",json.dumps({"ready":True}))
sg=json.loads(until(f,"StartGame")["data"]); until(f2,"StartGame")
s.settimeout(4); s2.settimeout(4)
try:
    y1=json.loads(until(f,"TimerSync")["data"]); y2=json.loads(until(f2,"TimerSync")["data"])
    res["clock: TimerSync arrives"]=(y1["toMove"],y2["toMove"],y1["sides"][0]["usedMs"]>sg["clocks"]["sides"][0]["usedMs"],all("usedMs" in x for x in y1["sides"]+y2["sides"]))
except socket.timeout:
    res["clock: TimerSync arrives"]="timeout"
s.settimeout(None); s2.settimeout(None)
send(s2,"GameAction",json.dumps({"seq":1,"type":"resign"})); until(f,"EndGame"); until(f2,"EndGame")
# Read what follows (EndGame, RoomState) for 4 s: no TimerSync. The TimerSyncs of both players are
# sent together, so the second one is only drained briefly.
late=[]
for sock,fl,t in ((s2,f2,4),(s,f,0.5)):
    sock.settimeout(t)
    try:
        while True: late.append(recv(fl)["type"])
    except (socket.timeout, TimeoutError, OSError, ValueError):
        pass
    sock.settimeout(None)
res["clock: no TimerSync after game end"]=("TimerSync" not in late, late.count("RoomState"))

# Disconnects (both players are still seated in the waiting room above). Helper: game starts a
# host-first game of timer between the two connections.
def game(a,b,tm):
    send(a,"CreateRoom",json.dumps(dict(custom,firstMover="Host",timer=tm))); rid=json.loads(until(a,"RoomState")["data"])["roomId"]
    send(b,"JoinRoom",json.dumps({"roomId":rid})); until(b,"RoomState")
    send(a,"Ready",json.dumps({"ready":True})); send(b,"Ready",json.dumps({"ready":True}))
    st=json.loads(until(a,"StartGame")["data"]); until(b,"StartGame"); return st
def away_seen(c,side,t):
    # Reads c for up to t s: (seconds until a TimerSync shows side away, whether an EndGame came first).
    t0=time.monotonic(); ended=False; c.settimeout(t)
    try:
        while True:
            p=recv(c)
            if p["type"]=="EndGame": ended=True
            if p["type"]=="TimerSync" and json.loads(p["data"]).get("away",[False]*2)[side]:
                return round(time.monotonic()-t0,1),ended
    except socket.timeout:
        return None,ended
    finally:
        c.settimeout(None)
def reason_of(gid):
    wait(0.5); return sqlite3.connect(os.environ["E2E_DB"]).execute("select reason from games where id=?",(gid,)).fetchone()
countup=dict(timer,mode="CountUp")
send(s,"LeaveRoom",""); send(s2,"LeaveRoom",""); wait(0.3); drain(s); drain(s2)

# An explicit LeaveRoom during a game still resigns.
st=game(s,s2,countup); send(s2,"LeaveRoom","")
e=json.loads(until(s,"EndGame")["data"]); res["leave: still Resign"]=(e,reason_of(st["gameId"]))
send(s,"LeaveRoom",""); wait(0.3); drain(s); drain(s2)

# Count up: Player2's connection closes; Player1 sees it away at once (no Resign), and wins by
# Disconnect DisconnectGraceSeat (15 s) later; the away player is then out of the room.
st=game(s,s2,countup); t0=time.monotonic(); s2.close()
res["disconnect: opponent sees away"]=away_seen(s,1,2)
e=json.loads(until(s,"EndGame")["data"]); took=time.monotonic()-t0
rs=json.loads(until(s,"RoomState")["data"])
res["disconnect: count-up loses by Disconnect after 15 s"]=(e,14.5<took<17,reason_of(st["gameId"]),[x and x["id"] for x in rs["seats"]].count(None),rs["hostId"]==st["players"][0]["id"])
send(s,"LeaveRoom",""); wait(0.3); drain(s)
s2,f2,_=login("2@test.com","2"); recv(f2)

# Count down with a 2 s step: the mover (Player1, the host) disconnects and loses by TimeUp when
# its step time runs out; Player2 is the host afterwards.
st=game(s,s2,dict(timer,stepSeconds=2,incrementSeconds=0)); t0=time.monotonic(); s.close()
seen=away_seen(s2,0,2)
e=json.loads(until(s2,"EndGame")["data"]); took=time.monotonic()-t0
rs=json.loads(until(s2,"RoomState")["data"])
res["disconnect: count-down loses by TimeUp at step zero"]=(e,seen[0] is not None,1.5<took<3,reason_of(st["gameId"]),rs["hostId"]==st["players"][1]["id"])
send(s2,"LeaveRoom",""); wait(0.3); drain(s2)
# Player1 was away when the game ended: logging in again gets that game's EndGame (TimeUp, Player2
# won, with the gameId), once.
s,f,_=login("1@test.com","1")
e=json.loads(until(s,"EndGame")["data"])
res["disconnect: missed result sent at re-login"]=(e.get("winner"),e.get("reason"),e.get("gameId")==st["gameId"])
recv(f)

# A silent client (heartbeats stop, connection open) is dropped within about a second.
st=game(s,s2,countup); wait(0.5); s2.hb=False; t0=time.monotonic()
seen=away_seen(s,1,3)
res["disconnect: silent client detected within ~1 s"]=(seen[0] is not None and seen[0]<=2,seen[1])
send(s,"GameAction",json.dumps({"seq":1,"type":"resign"})); until(s,"EndGame")

# A client that never reads: every packet with a 64 KB unknown type gets a 64 KB Error back, 38 MB
# in all, far more than the socket buffers and its send queue hold: the server closes it instead of
# blocking, and meanwhile a chat (also sent to the slow client) and a request of another client are
# answered at once. The slow client runs in its own thread: Python's ssl leaves a failed socket's
# error behind for the thread's next TLS read.
import threading
send(s,"LeaveRoom",""); wait(0.3); drain(s)
slow,_,_=login("2@test.com","2"); slow.hb=False
big=(json.dumps({"type":"X"*65536,"senderId":"","roomId":"","data":"","token":""})+"\n").encode()
cut=[False]
def slow_client():
    try:
        for _ in range(600): slow.sock.sendall(big)
    except OSError:
        cut[0]=True
    slow.sock.settimeout(5)
    try:
        while slow.sock.recv(1<<20): pass
        cut[0]=True
    except OSError:
        cut[0]=True  # reset by the server
    slow.close()
t0=time.monotonic(); th=threading.Thread(target=slow_client); th.start(); wait(1)
send(s,"Chat","to everyone"); send(s,"RoomList",""); s.settimeout(2)
try: other=until(f,"RoomList")["type"]
except socket.timeout: other="timeout"
s.settimeout(None)
res["slow reader: others still served"]=other
th.join(); res["slow reader: closed by the server"]=(cut[0],time.monotonic()-t0<10)

# Duplicate login (ONLINE-PLAY 8.24): a second login of an account while its first connection is
# live replaces it when both come from the same place, else is refused (AlreadyLoggedIn). Here
# everything is on loopback, so the second login is always the same IP and replaces; the refusal is
# only unit-tested (server/login_test.go). The old connection gets a ReplacedByNewLogin
# AuthResponse and is closed.
def read_to_close(c,t=3):
    # Reads c until the server closes it (or t s): (the AuthResponse data seen, whether it closed).
    got=None; closed=False; c.settimeout(t)
    try:
        while True:
            line=c.readline()
            if not line: closed=True; break
            x=json.loads(line)
            if x["type"]=="AuthResponse": got=x["data"]
    except (socket.timeout, OSError):
        pass
    c.settimeout(None); c.closed=True
    return got,closed
n,nf,p=login("1@test.com","1")
res["login: second login from same IP replaces the first"]=(p["data"],)+read_to_close(s)
s,f=n,nf; recv(f)
# Two logins of one account back-to-back (same second) both succeed with a token (every token is unique).
# The replaced connections get no more heartbeats (a failed TLS write can break a later read).
s.hb=False; n1,n1f,p1=login("1@test.com","1"); n1.hb=False; n2,n2f,p2=login("1@test.com","1")
res["login: immediate re-login succeeds"]=(p1["data"],bool(p1["token"]),p2["data"],bool(p2["token"]),p1["token"]!=p2["token"])
s,f=n2,n2f; recv(f)

# Resume (reconnect): Player2 disconnects after the first move and logs in again within the grace;
# it gets StartGame resumed with the moves so far and the clocks (no one away), can move on, and
# Player1 sees it back (TimerSync with away cleared).
s2,f2,_=login("2@test.com","2"); recv(f2)
st=game(s,s2,countup)
send(s,"GameAction",json.dumps({"seq":1,"type":"move","from":[7,7],"to":[4,7]})); until(f,"GameUpdate"); until(f2,"GameUpdate")
s2.close(); away_seen(s,1,2)
s2,f2,p=login("2@test.com","2")
sg=json.loads(until(f2,"StartGame")["data"])
res["reconnect: StartGame resumed with ply/moves/clocks"]=(p["data"],sg.get("resumed"),sg.get("ply"),[m["notation"] for m in sg.get("moves",[])],sg["clocks"]["away"],sg["clocks"]["toMove"],sg["yourSide"],sg["gameId"]==st["gameId"])
back=None; s.settimeout(2)
try:
    while back is None:
        x=recv(f)
        if x["type"]=="TimerSync": back=json.loads(x["data"])["away"]
except socket.timeout:
    pass
s.settimeout(None)
res["reconnect: opponent sees back"]=back
send(s2,"GameAction",json.dumps({"seq":1,"type":"move","from":[7,0],"to":[6,2]}))
u=json.loads(until(f2,"GameUpdate")["data"]); u1=json.loads(until(f,"GameUpdate")["data"])
res["reconnect: can move after resume"]=(u.get("rejected"),u.get("ply"),u["record"]["notation"] if "record" in u else None,u1.get("ply"))
send(s,"GameAction",json.dumps({"seq":2,"type":"resign"})); until(f,"EndGame"); until(f2,"EndGame")

# Remembered login (ONLINE-PLAY 8.25): a password login with remember gets a login token
# (refreshToken on the AuthResponse); the token logs in and is rotated; the used one is refused
# after (and revokes the account's tokens); Logout revokes the token it names.
def login_creds(creds):
    s,f=conn()
    send(s,"AuthRequest",json.dumps({"version":"v1.0.0"})); recv(f)
    send(s,"AuthRequest",json.dumps(creds))
    p=recv(f); s.hb=p["data"]=="Taki"
    return s,f,p
t3,t3f,p=login_creds({"username":"3@test.com","password":"3","remember":True})
rt=p.get("refreshToken","")
res["login: remember returns refresh token"]=(p["data"],bool(p["token"]),len(rt))
t3.close()
t3,t3f,p=login_creds({"refreshToken":rt}); rt2=p.get("refreshToken","")
res["login: token login works and rotates"]=(p["data"],bool(p["token"]),len(rt2),rt2!=rt)
t3.close()
t3,t3f,p=login_creds({"refreshToken":rt})
res["login: old token rejected"]=(p["data"],p.get("refreshToken"))
t3.close()
t3,t3f,p=login_creds({"username":"3@test.com","password":"3","remember":True}); rt=p["refreshToken"]; recv(t3f)
t3.hb=False  # no heartbeat into the closing connection (a failed TLS write can break a later read)
send(t3,"Logout",json.dumps({"refreshToken":rt})); lo=until(t3f,"Logout")["type"]
res["logout: token revoked"]=(lo,read_to_close(t3)[1],login_creds({"refreshToken":rt})[2]["data"])

# Waiting-room seat grace (ONLINE-PLAY 8.28): a disconnect in a room without a game keeps the seat
# 5 s, shown away to the others (its ready cleared); logging in again within it takes the seat
# back; otherwise the seat is freed after 5 s.
def room_state(c,t=2):
    c.settimeout(t)
    try: return json.loads(until(c,"RoomState")["data"])
    except socket.timeout: return None
    finally: c.settimeout(None)
h,hf,_=login("4@test.com","4"); recv(hf)
g5,g5f,_=login("5@test.com","5"); recv(g5f)
send(h,"CreateRoom",json.dumps(custom)); rid=json.loads(until(hf,"RoomState")["data"])["roomId"]
send(g5,"JoinRoom",json.dumps({"roomId":rid})); until(g5f,"RoomState"); until(hf,"RoomState")
send(g5,"Ready",json.dumps({"ready":True})); until(hf,"RoomState"); drain(g5)
g5.close(); v=room_state(hf)
res["room: seat kept 5 s on disconnect"]=v and (v["seats"][1] is not None,v["seats"][1]["away"],v["seats"][1]["ready"],v["seats"][0]["away"])
wait(1)
g5,g5f,p=login("5@test.com","5"); mine=room_state(g5f); v=room_state(hf)
res["room: reconnect within 5 s keeps seat"]=(p["data"],mine and mine["roomId"]==rid,mine and mine["seats"][1]["away"],v and v["seats"][1]["away"])
drain(g5,0.2); g5.close(); t0=time.monotonic(); room_state(hf)
v=room_state(hf,8); took=time.monotonic()-t0
res["room: seat freed after 5 s"]=(v and v["seats"][1],4.5<took<6.5,v and v["hostId"]==v["seats"][0]["id"])

# A Logout is explicit, like LeaveRoom (ONLINE-PLAY 8.17): in a waiting room the seat is freed at
# once (no grace, no away); in a game it is a resignation.
g5,g5f,_=login("5@test.com","5"); recv(g5f)
send(g5,"JoinRoom",json.dumps({"roomId":rid})); until(g5f,"RoomState"); until(hf,"RoomState")
t0=time.monotonic(); send(g5,"Logout",""); g5.hb=False; v=room_state(hf)
res["logout: leaves room at once"]=(v and v["seats"][1],v and v["seats"][0]["away"],time.monotonic()-t0<2.5)
send(h,"LeaveRoom",""); wait(0.3); drain(h)
g5,g5f,_=login("5@test.com","5"); recv(g5f)
st=game(h,g5,countup); send(g5,"Logout","")
e=json.loads(until(h,"EndGame")["data"]); res["logout: in game = resign"]=(e,reason_of(st["gameId"]))

for k,v in res.items(): print(k,"=>",v)

# TLS only: a plain-text connection gets no reply, and TLS 1.2 is refused.
plain=socket.create_connection(ADDR); plain.settimeout(3)
plain.sendall(b'{"type":"AuthRequest","data":"{}"}\n')
try:
    got=plain.recv(100)
except (socket.timeout, ConnectionResetError):
    got=b""
print("plain text not served =>", not got.startswith(b"{"))
plain.close()
old=ssl.create_default_context(cafile=os.environ["E2E_CERT"]); old.maximum_version=ssl.TLSVersion.TLSv1_2
try:
    old.wrap_socket(socket.create_connection(ADDR), server_hostname="127.0.0.1"); refused=False
except ssl.SSLError:
    refused=True
print("TLS 1.2 refused =>", refused)

