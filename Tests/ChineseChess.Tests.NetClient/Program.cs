// Headless end-to-end checks of the Chinese-Chess-v3 client network layer (Net-Client's TLS
// transport and heartbeat, Network's ServerEndpoint / NetworkManager / OnlineChannel) against a
// running Chinese-Chess-v3-Server. Started by run.sh, which sets up the server and the environment:
//   CHESS_SERVER_HOST / CHESS_SERVER_PORT / CHESS_SERVER_CERT_SHA256  the client's endpoint overrides
//   E2E_USER1 / E2E_PASS1 / E2E_USER2 / E2E_PASS2                     the network checks' accounts
//                                                                     (default 1@test.com/1, 2@test.com/2)
//   E2E_USER3 / E2E_PASS3 / E2E_USER4 / E2E_PASS4                     the online session checks' accounts
//                                                                     (SessionChecks.cs; default 3@test.com/3, 4@test.com/4)
// Prints a PASS/FAIL table; the exit code is the number of failures (0: all passed).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Chinese_Chess_v3.Network;
using Chinese_Chess_v3.Network.Protocol;

using NetClient.Transport;

internal static class Program
{
    private static readonly List<(string Name, bool Ok, string Detail)> Results = new();

    private static void Check(string name, bool ok, string detail = "")
    {
        Results.Add((name, ok, detail));
        Console.WriteLine($"  {(ok ? "PASS" : "FAIL")}  {name}{(detail.Length > 0 ? "  (" + detail + ")" : "")}");
    }

    private static string Env(string name, string fallback)
    {
        string v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrEmpty(v) ? fallback : v;
    }

    public static async Task<int> Run(bool session)
    {
        string user1 = Env("E2E_USER1", "1@test.com"), pass1 = Env("E2E_PASS1", "1");
        string user2 = Env("E2E_USER2", "2@test.com"), pass2 = Env("E2E_PASS2", "2");

        string user3 = Env("E2E_USER3", "3@test.com"), pass3 = Env("E2E_PASS3", "3");
        string user4 = Env("E2E_USER4", "4@test.com"), pass4 = Env("E2E_PASS4", "4");

        Results.Clear();
        if (!session)
        try
        {
            await RunAsync(user1, pass1, user2, pass2);
        }
        catch (Exception ex)
        {
            Check("no unexpected exception", false, ex.ToString());
        }

        if (session)
        try
        {
            SessionChecks.Run(Check, user3, pass3, user4, pass4);
        }
        catch (Exception ex)
        {
            Check("no unexpected exception (online session)", false, ex.ToString());
        }

        int failed = Results.Count(r => !r.Ok);
        Console.WriteLine();
        Console.WriteLine("| # | Check | Result |");
        Console.WriteLine("| --- | --- | --- |");
        for (int i = 0; i < Results.Count; i++)
            Console.WriteLine($"| {i + 1} | {Results[i].Name} | {(Results[i].Ok ? "PASS" : "FAIL")} |");
        Console.WriteLine();
        Console.WriteLine($"{Results.Count - failed}/{Results.Count} passed");
        return failed;
    }

    private static async Task RunAsync(string user1, string pass1, string user2, string pass2)
    {
        // ----- Endpoint config and TLS -----
        Console.WriteLine("== Endpoint and TLS");
        Check("endpoint from env overrides",
            ServerEndpoint.Host == Environment.GetEnvironmentVariable(ServerEndpoint.HostVariable)
            && ServerEndpoint.Port.ToString() == Environment.GetEnvironmentVariable(ServerEndpoint.PortVariable)
            && ServerEndpoint.Validation.IsPinned,
            $"{ServerEndpoint.Host}:{ServerEndpoint.Port}, {ServerEndpoint.Validation}");

        bool envSwitch = Environment.GetEnvironmentVariable("DOTNET_SYSTEM_NET_SECURITY_USENETWORKFRAMEWORK") != null;
        AppContext.TryGetSwitch("System.Net.Security.UseNetworkFramework", out bool nf);
        Check("macOS switch from runtimeconfig (no env var)", !envSwitch && (nf || !OperatingSystem.IsMacOS()),
            $"env var set: {envSwitch}, switch: {nf}");

        string pin = Environment.GetEnvironmentVariable(ServerEndpoint.CertSha256Variable);
        string host = ServerEndpoint.Host;
        int port = ServerEndpoint.Port;
        try
        {
            using Stream s = await new TlsStreamFactory(host, port, TlsCertificateValidation.PinnedSha256(pin)).OpenAsync(CancellationToken.None);
            var protocol = ((SslStream)s).SslProtocol;
            Check("TLS connect, pinned fingerprint", protocol == SslProtocols.Tls13, protocol.ToString());
        }
        catch (Exception ex)
        {
            Check("TLS connect, pinned fingerprint", false, ex.Message + " / " + ex.InnerException?.Message);
        }

        // Lower case with colons: the parser ignores both.
        string wrong = string.Join(":", Enumerable.Range(0, 32).Select(i => "ab"));
        Check("wrong fingerprint refused", await RefusedAsync(new TlsStreamFactory(host, port, TlsCertificateValidation.PinnedSha256(wrong))));
        Check("system CA refuses the self-signed dev cert", await RefusedAsync(new TlsStreamFactory(host, port, TlsCertificateValidation.SystemTrust)));

        // ----- Login -----
        Console.WriteLine("== Login");
        var bad = new Client("bad");
        AuthResult badResult = await bad.Channel.LoginAsync(user1, pass1 + "-wrong");
        Check("wrong password -> InvalidCredentials", !badResult.Ok && badResult.Reason == "InvalidCredentials"
            && bad.WaitFor<string>("LoginFailed", r => r == "InvalidCredentials") != null, badResult.ToString());
        bad.Channel.Disconnect();

        var a = new Client("A");
        var b = new Client("B");
        AuthResult ra = await a.Channel.LoginAsync(user1, pass1);
        AuthResult rb = await b.Channel.LoginAsync(user2, pass2);
        Check("login A and B", ra.Ok && rb.Ok && a.Has("LoggedIn") && b.Has("LoggedIn"), $"A {ra}, B {rb}");

        // ----- Rooms -----
        Console.WriteLine("== Rooms");
        a.Channel.RequestRoomList();
        Check("RoomList", a.WaitFor<IReadOnlyList<RoomStateDto>>("RoomList") != null);

        var settings = new RoomSettingsDto
        {
            Kind = RoomNames.KindTraditional,
            Mode = RoomNames.ModeCustom,
            Timer = new TimerSettingsDto { Mode = RoomNames.TimerCountDown, TotalMinutes = 10, StepSeconds = 60, StepTimer = false, IncrementSeconds = 0 },
            FirstMover = RoomNames.FirstMoverHost,
            AllowPause = false,
        };
        a.Channel.CreateRoom(settings);
        RoomStateDto created = a.WaitFor<RoomStateDto>("RoomState");
        Check("CreateRoom -> RoomState", created != null && created.State == RoomNames.StateWaiting && created.Seats?.Count == 2
            && created.Seats[0] != null && created.Seats[1] == null && created.Settings?.Timer?.Mode == RoomNames.TimerCountDown,
            created == null ? "none" : $"room {created.RoomId}");
        if (created == null)
            return;

        a.Clear();
        b.Channel.JoinRoom(created.RoomId);
        RoomStateDto joinedB = b.WaitFor<RoomStateDto>("RoomState", r => r.Seats.All(s => s != null));
        RoomStateDto joinedA = a.WaitFor<RoomStateDto>("RoomState", r => r.Seats.All(s => s != null));
        Check("JoinRoom -> both see 2 seats", joinedA != null && joinedB != null);

        // ----- Game 1 -----
        Console.WriteLine("== Game 1");
        a.Clear(); b.Clear();
        a.Channel.SetReady(true);
        b.Channel.SetReady(true);
        StartGameDto sa = a.WaitFor<StartGameDto>("GameStarted");
        StartGameDto sb = b.WaitFor<StartGameDto>("GameStarted");
        Check("both get StartGame with yourSide and 2 clock sides",
            sa != null && sb != null && sa.YourSide + sb.YourSide == 3 && sa.Clocks?.Sides?.Count == 2 && sb.Clocks?.Sides?.Count == 2
            && sa.Position?.Pieces?.Count == 32,
            sa == null || sb == null ? "missing" : $"A side {sa.YourSide}, B side {sb.YourSide}, host moves first");
        if (sa == null || sb == null)
            return;
        Check("in-game heartbeat interval 300 ms", a.Network.CurrentHeartbeatInterval == NetworkManager.InGameHeartbeatInterval && a.Channel.IsInGame,
            a.Network.CurrentHeartbeatInterval.TotalMilliseconds + " ms");

        Client first = sa.YourSide == sa.Position.ToMove ? a : b;
        Client second = first == a ? b : a;
        StartGameDto firstStart = first == a ? sa : sb;

        // A legal opening move derived from the received position: the mover's left cannon to the
        // middle file (炮二平五 for red): same row, x -> 4 (row clear between them at the start).
        PieceDto cannon = firstStart.Position.Pieces
            .Where(p => p.Side == firstStart.Position.ToMove && p.Type == "Cannon")
            .OrderBy(p => p.X).First();
        a.Clear(); b.Clear();
        int seq = first.Channel.SendMove(cannon.X, cannon.Y, 4, cannon.Y);
        GameUpdateDto u1 = first.WaitFor<GameUpdateDto>("GameUpdated");
        GameUpdateDto u2 = second.WaitFor<GameUpdateDto>("GameUpdated");
        Check("legal move -> both GameUpdate, same seq and clocks",
            u1 != null && u2 != null && u1.Seq == seq && u2.Seq == seq && u1.Ply == 1 && u1.Clocks?.Sides?.Count == 2
            && u2.Clocks?.Sides?.Count == 2 && u1.Position?.ToMove != firstStart.Position.ToMove,
            u1 == null ? "none" : $"seq {seq}, {u1.Record?.Notation}");

        // Illegal: the second player's chariot diagonally (a chariot never moves diagonally).
        PieceDto chariot = (u2?.Position ?? firstStart.Position).Pieces
            .First(p => p.Side == second.Side(sa, sb) && p.Type == "Chariot");
        int dy = chariot.Y == 0 ? 1 : -1;
        a.Clear(); b.Clear();
        int badSeq = second.Channel.SendMove(chariot.X, chariot.Y, chariot.X + 1, chariot.Y + dy);
        var rejected = second.WaitFor<(int, string)>("ActionRejected");
        Thread.Sleep(500);
        Check("illegal move -> rejected to sender only",
            rejected.Item1 == badSeq && !string.IsNullOrEmpty(rejected.Item2) && !first.Has("ActionRejected") && !first.Has("GameUpdated"),
            $"seq {rejected.Item1}: {rejected.Item2}");

        // TimerSync (every 3 s) and the heartbeat pace, measured over the same wait.
        a.Clear(); b.Clear();
        int hbBefore = a.Heartbeats.Count;
        var sw = Stopwatch.StartNew();
        Thread.Sleep(3500);
        double rate = (a.Heartbeats.Count - hbBefore) / sw.Elapsed.TotalSeconds;
        ClocksDto syncA = a.Find<ClocksDto>("TimerSynced");
        ClocksDto syncB = b.Find<ClocksDto>("TimerSynced");
        Check("TimerSync after >= 3.5 s", syncA != null && syncB != null && syncA.Sides?.Count == 2,
            syncA == null ? "none" : $"to move {syncA.ToMove}, used {string.Join("/", syncA.Sides.Select(s => s.UsedMs))} ms");
        Check("about 3 heartbeats/s during the game", rate >= 2.5 && rate <= 4.0, $"{rate:F2}/s");

        a.Clear(); b.Clear();
        int resignSeq = second.Channel.Resign();
        EndGameDto e1 = a.WaitFor<EndGameDto>("GameEnded");
        EndGameDto e2 = b.WaitFor<EndGameDto>("GameEnded");
        Check("Resign -> EndGame reason Resign", resignSeq > 0 && e1?.Reason == "Resign" && e2?.Reason == "Resign"
            && e1.Winner == first.Side(sa, sb), e1 == null ? "none" : $"winner {e1.Winner}");

        Check("lobby heartbeat interval back to 1 s", a.Network.CurrentHeartbeatInterval == NetworkManager.LobbyHeartbeatInterval && !a.Channel.IsInGame);
        hbBefore = a.Heartbeats.Count;
        sw.Restart();
        Thread.Sleep(3200);
        rate = (a.Heartbeats.Count - hbBefore) / sw.Elapsed.TotalSeconds;
        Check("about 1 heartbeat/s after EndGame", rate >= 0.6 && rate <= 1.4, $"{rate:F2}/s");

        // ----- Game 2: a disconnect -----
        Console.WriteLine("== Game 2 (disconnect)");
        a.Clear(); b.Clear();
        a.Channel.SetReady(true);
        b.Channel.SetReady(true);
        StartGameDto ga = a.WaitFor<StartGameDto>("GameStarted");
        StartGameDto gb = b.WaitFor<StartGameDto>("GameStarted");
        Check("second game starts", ga != null && gb != null);
        if (ga == null || gb == null)
            return;
        a.Clear();
        b.Channel.Disconnect();
        int awayIndex = gb.YourSide - 1;
        ClocksDto away = a.WaitFor<ClocksDto>("TimerSynced", c => c.Away != null && c.Away.Count > awayIndex && c.Away[awayIndex]);
        Check("disconnect mid-game -> other sees away=true", away != null,
            away == null ? "none" : $"away {string.Join(",", away.Away)}");
        Check("disconnected client reset to lobby heartbeat", b.Network.CurrentHeartbeatInterval == NetworkManager.LobbyHeartbeatInterval && b.Has("Disconnected"));

        a.Channel.Disconnect();
    }

    private static async Task<bool> RefusedAsync(TlsStreamFactory factory)
    {
        try
        {
            using Stream s = await factory.OpenAsync(CancellationToken.None);
            return false;
        }
        catch (AuthenticationException)
        {
            return true;
        }
    }

    /// <summary>One test client: a NetworkManager over a heartbeat-counting transport, an OnlineChannel and its recorded events.</summary>
    private sealed class Client
    {
        private readonly ConcurrentQueue<(string Kind, object Value)> _events = new();
        private readonly string _name;

        public readonly NetworkManager Network;
        public readonly OnlineChannel Channel;
        public readonly ConcurrentQueue<DateTime> Heartbeats = new();

        public Client(string name)
        {
            _name = name;
            Network = new NetworkManager(new CountingFactory(ServerEndpoint.CreateTransport(), Heartbeats));
            Channel = new OnlineChannel(Network);
            Channel.LoggedIn += () => Add("LoggedIn", null);
            Channel.LoginFailed += r => Add("LoginFailed", r);
            Channel.RoomList += r => Add("RoomList", r);
            Channel.RoomState += r => Add("RoomState", r);
            Channel.GameStarted += g => Add("GameStarted", g);
            Channel.GameUpdated += u => Add("GameUpdated", u);
            Channel.ActionRejected += (s, r) => Add("ActionRejected", (s, r));
            Channel.TimerSynced += c => Add("TimerSynced", c);
            Channel.GameEnded += e => Add("GameEnded", e);
            Channel.ServerError += (c, d) => Add("ServerError", (c, d));
            Channel.Disconnected += () => Add("Disconnected", null);
        }

        private void Add(string kind, object value)
        {
            if (Environment.GetEnvironmentVariable("E2E_VERBOSE") == "1")
                Console.WriteLine($"    [{_name}] {kind} {value}");
            _events.Enqueue((kind, value));
        }

        public void Clear() => _events.Clear();

        public bool Has(string kind) => _events.Any(e => e.Kind == kind);

        public T Find<T>(string kind, Func<T, bool> match = null)
        {
            foreach (var e in _events)
                if (e.Kind == kind && e.Value is T v && (match == null || match(v)))
                    return v;
            return default;
        }

        /// <summary>Waits up to 5 s for an event of <paramref name="kind"/> (matching <paramref name="match"/>).</summary>
        public T WaitFor<T>(string kind, Func<T, bool> match = null)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 5000)
            {
                foreach (var e in _events)
                    if (e.Kind == kind && e.Value is T v && (match == null || match(v)))
                        return v;
                Thread.Sleep(20);
            }
            return default;
        }

        /// <summary>This client's player number in the game whose StartGames were <paramref name="sa"/> (A) and <paramref name="sb"/> (B).</summary>
        public int Side(StartGameDto sa, StartGameDto sb) => _name == "A" ? sa.YourSide : sb.YourSide;
    }

    /// <summary>Wraps a transport and counts the heartbeat packets written to it.</summary>
    private sealed class CountingFactory : IStreamFactory
    {
        private readonly IStreamFactory _inner;
        private readonly ConcurrentQueue<DateTime> _heartbeats;

        public CountingFactory(IStreamFactory inner, ConcurrentQueue<DateTime> heartbeats)
        {
            _inner = inner;
            _heartbeats = heartbeats;
        }

        public async Task<Stream> OpenAsync(CancellationToken token) => new CountingStream(await _inner.OpenAsync(token), _heartbeats);

        public string Describe() => _inner.Describe();
    }

    private sealed class CountingStream : Stream
    {
        private static readonly byte[] Marker = Encoding.UTF8.GetBytes("\"type\":\"Heartbeat\"");
        private readonly Stream _inner;
        private readonly ConcurrentQueue<DateTime> _heartbeats;

        public CountingStream(Stream inner, ConcurrentQueue<DateTime> heartbeats)
        {
            _inner = inner;
            _heartbeats = heartbeats;
        }

        private void Count(ReadOnlySpan<byte> data)
        {
            if (data.IndexOf(Marker) >= 0)
                _heartbeats.Enqueue(DateTime.UtcNow);
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => _inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => _inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) => _inner.ReadAsync(buffer, token);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) => _inner.ReadAsync(buffer, offset, count, token);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            Count(buffer.AsSpan(offset, count));
            _inner.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Count(buffer);
            _inner.Write(buffer);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                _inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
