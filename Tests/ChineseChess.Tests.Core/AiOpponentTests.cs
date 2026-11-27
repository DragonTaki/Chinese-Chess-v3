/* ----- ----- ----- ----- */
// AiOpponentTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.2
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chinese_Chess_v3.Game.Ai;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.Saves;
using Engine.Logging;
using Engine.Timing;

// The computer opponent (AiOpponent, GameManager.ComputerSide) with a fake IChessEngine.
static class AiOpponentTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + "vs-computer: " + n); if (!ok) F++; }
  static readonly PlayerSide P1 = PlayerSide.Player1, P2 = PlayerSide.Player2;

  sealed class Nav : INavigator {
    public readonly List<ScreenId> Shows = new();
    public void Show(ScreenId s) => Shows.Add(s);
    public bool IsShown(ScreenId s) => Shows.Count > 0 && Shows[^1] == s;
  }

  sealed class FakeEngine : IChessEngine {
    public string Name => "Fake";
    public readonly List<(EnginePosition Position, SearchLimits Limits, CancellationToken Token)> Calls = new();
    public readonly Queue<string> Script = new();
    public Func<Task> Gate;          // awaited before answering
    public Exception Throw;
    public bool Disposed;
    public Task<EngineResult> AnalyzeAsync(EnginePosition position, SearchLimits limits, CancellationToken ct) {
      lock (Calls) Calls.Add((position, limits, ct));
      IccsMove? move = null;
      lock (Script) if (Script.Count > 0) move = IccsMove.Parse(Script.Dequeue());
      return Run(move);
    }
    async Task<EngineResult> Run(IccsMove? move) {
      if (Gate != null) await Gate();
      if (Throw != null) throw Throw;
      return new EngineResult(move, 0, null, 0.5, move.HasValue ? new[] { move.Value } : Array.Empty<IccsMove>(), 1, 1);
    }
    public int Count { get { lock (Calls) return Calls.Count; } }
    public void Dispose() => Disposed = true;
  }

  sealed class Env {
    public GameManager G; public MainThreadQueue Q = new(); public Nav Nav = new(); public AiSettings S = new();
    public AiOpponent Ai; public GameSession Session; public FakeEngine E = new(); public List<EngineLevel> Created = new();
    public void Pump(Func<bool> until, int ms = 2000) {
      var end = DateTime.UtcNow.AddMilliseconds(ms);
      while (DateTime.UtcNow < end) { Ai.Tick(); Q.Drain(); if (until()) return; Thread.Sleep(2); }
    }
    public void PumpFor(int ms) => Pump(() => false, ms);
    public void Human(string iccs) { IccsMove.TryParse(iccs, out var m); G.HandleClick(m.FromX, m.FromY); G.HandleClick(m.ToX, m.ToY); }
  }

  static Env Make(AiPlayerSide side = AiPlayerSide.First, Rules rules = null, TimeSpan? minThink = null, Random random = null) {
    var e = new Env();
    e.G = rules == null ? new GameManager() : new GameManager(rules);
    e.S.PlayerSide = side;
    e.Ai = new AiOpponent(() => e.G, e.Q, e.Nav, e.S, null, level => { e.Created.Add(level); return e.E; }, minThink ?? TimeSpan.Zero, random);
    e.Session = new GameSession(() => e.G, e.Nav, e.Ai);
    e.Session.StartVsComputer(GameKind.Traditional);
    return e;
  }

  public static void Run(ref int f) {
    F = 0;
    var log = new List<string>();
    AppLogger.SetExternalLogger(m => { lock (log) log.Add(m); });
    try { Body(log); } finally { AppLogger.SetExternalLogger(null); }
    f += F;
  }

  static void Body(List<string> log) {
    // --- Core: ComputerSide ---
    var plain = new GameManager();
    C("core: a normal game has no computer side", plain.ComputerSide == null);
    var g = new GameManager(); g.StartVsComputer(P2, "電腦");
    C("core: vs-computer start: computer P2, human P1 at the bottom, named", g.ComputerSide == P2 && g.LocalSide == P1 && g.NameOf(P2) == "電腦" && g.NameOf(P1) == null && g.Moves.Count == 0);
    g.TryMove(7, 7, 4, 7);
    g.HandleClick(1, 2); g.HandleClick(1, 3);
    C("core: the human is ignored on the computer's turn", g.CurrentTurn == P2 && g.SelectedPiece == null && g.Moves.Count == 1);
    C("core: the computer's own TryMove still works", g.TryMove(7, 0, 6, 2) && g.Moves.Count == 2 && g.CurrentTurn == P1);
    g.StartVsComputer(P1, "電腦");
    C("core: computer first: human is P2", g.ComputerSide == P1 && g.LocalSide == P2 && g.CurrentTurn == P1);
    g.HandleClick(7, 7);
    C("core: computer first: the human cannot move red", g.SelectedPiece == null);
    g.Restart();
    C("core: restart keeps the computer side, human side and name", g.ComputerSide == P1 && g.LocalSide == P2 && g.NameOf(P1) == "電腦" && g.Moves.Count == 0);
    foreach (var (name, setUp) in new (string, Action<GameManager>)[] {
      ("ResetBoardToDefault", x => x.ResetBoardToDefault()), ("ClearBoard", x => x.ClearBoard()),
      ("StartJieqi", x => x.StartJieqi(JieqiDealer.Create())),
      ("StartHalfCenter", x => x.StartHalfCenter(true, HalfCenterDealer.Create())),
      ("StartThreeKingdoms", x => x.StartThreeKingdoms(ThreeKingdomsDealer.Create())),
      ("StartRemote", x => x.StartRemote(Chinese_Chess_v3.Game.Core.Boards.BoardConfigLoader.Load(), new Rules(), P1, P1, new[] { "A", "B" })) }) {
      g.StartVsComputer(P2, "電腦"); setUp(g);
      C("core: " + name + " ends the vs-computer game", g.ComputerSide == null && g.NameOf(P2) != "電腦");
    }
    var source = new GameManager(); source.TryMove(7, 7, 4, 7); source.TryMove(7, 0, 6, 2);
    var saved = SavedGamePgn.Parse(source.ExportPgn("a", "b"), "x.pgn", PgnOrigin.User, "對局");
    g.StartVsComputer(P2, "電腦"); g.LoadSavedGame(saved);
    C("core: a loaded save is an ordinary two-person game", g.ComputerSide == null && g.Moves.Count == 2);
    g.HandleClick(0, 6);
    C("core: ... and the human may move red", g.SelectedPiece != null);
    g.StartVsComputer(P2, "電腦");
    g.TryMove(7, 7, 4, 7);
    C("core: undo while the computer is to move takes back only the human's move", g.CanUndo && g.Undo().Count == 1 && g.Moves.Count == 0 && g.CurrentTurn == P1);
    g.TryMove(7, 7, 4, 7); g.TryMove(7, 0, 6, 2);
    C("core: undo on the human's turn takes back the round", g.Undo().Count == 2 && g.Moves.Count == 0 && g.CurrentTurn == P1);
    var threw = false; try { g.StartVsComputer(PlayerSide.Player3, "x"); } catch (ArgumentOutOfRangeException) { threw = true; }
    C("core: only Player1 or Player2 can be the computer", threw);

    // --- the computer replies after the human move ---
    var e = Make(); e.E.Script.Enqueue("h9g7"); e.E.Script.Enqueue("b9c7");
    C("start: human P1, computer P2, named, the game screen shown", e.G.ComputerSide == P2 && e.G.LocalSide == P1 && e.Nav.IsShown(ScreenId.Game) && e.G.NameOf(P2) != null);
    e.PumpFor(60);
    C("no reply on the human's turn (no search started)", e.E.Count == 0 && e.G.Moves.Count == 0 && !e.Ai.IsThinking);
    e.Human("h2e2");
    e.Pump(() => e.G.Moves.Count == 2);
    C("the computer replies after the human move", e.G.Moves.Count == 2 && e.G.Moves[1].Side == P2 && e.G.Moves[1].Iccs == "h9g7" && e.G.CurrentTurn == P1 && !e.Ai.IsThinking);
    var call = e.E.Calls[0];
    C("the engine got the start FEN, the rules and the earlier moves", call.Position.Fen == XiangqiFen.StartPosition && ReferenceEquals(call.Position.Rules, e.G.Rules) && call.Position.EarlierMoves.Count == 1 && call.Position.EarlierMoves[0] == IccsMove.Parse("h2e2"));
    e.PumpFor(60);
    C("no further search on the human's turn", e.E.Count == 1 && e.G.Moves.Count == 2);

    // --- undo takes back two plies; no reply after it ---
    C("undo takes back the computer's reply and the human move", e.G.CanUndo && e.G.Undo().Count == 2 && e.G.Moves.Count == 0 && e.G.CurrentTurn == P1);
    e.PumpFor(60);
    C("... and the computer does not move again", e.E.Count == 1 && e.G.Moves.Count == 0);

    // --- stale result after undo ---
    e = Make(); var gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task; e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    C("stale: a search is running", e.Ai.IsThinking && e.E.Count == 1);
    e.G.Undo();
    C("stale: undo while thinking takes back the human move and cancels the search", e.G.Moves.Count == 0 && e.G.CurrentTurn == P1 && !e.Ai.IsThinking && e.E.Calls[0].Token.IsCancellationRequested);
    gate.SetResult(); e.PumpFor(80);
    C("stale: the late result is dropped", e.G.Moves.Count == 0 && e.E.Count == 1);

    // --- stale result after restart ---
    e = Make(); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task; e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    e.Session.Restart();
    gate.SetResult(); e.PumpFor(80);
    C("stale: restart drops the running search; the side is kept", e.G.Moves.Count == 0 && e.G.ComputerSide == P2 && e.G.LocalSide == P1 && e.E.Count == 1);

    // --- a new game drops it too ---
    e = Make(); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task; e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    e.Session.StartNew(GameKind.Traditional);
    gate.SetResult(); e.PumpFor(80);
    C("stale: a new ordinary game ends the vs-computer game and drops the result", e.G.ComputerSide == null && e.G.Moves.Count == 0 && e.E.Count == 1);

    // --- level change ---
    e = Make(); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task; e.E.Script.Enqueue("h9g7"); e.E.Script.Enqueue("b9c7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    e.S.Level = EngineLevel.Elementary; e.Ai.Tick();
    C("level: settings edits do not change this game's snapshot", !e.E.Calls[0].Token.IsCancellationRequested && !e.E.Disposed && e.Created.Count == 1);
    gate.SetResult(); e.Pump(() => e.G.Moves.Count == 2);
    C("level: the original search completes at the chosen level", e.G.Moves.Count == 2 && e.Created.Last() == EngineLevel.Intermediate && e.E.Count == 1 && e.G.Moves[1].Iccs == "h9g7");

    // --- paused / game over ---
    e = Make(); e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.G.PauseGame(); e.PumpFor(80);
    C("paused: no search and no reply", e.E.Count == 0 && e.G.Moves.Count == 1);
    e.G.ResumeGame(); e.Pump(() => e.G.Moves.Count == 2);
    C("resumed: the computer replies", e.G.Moves.Count == 2);
    e = Make(); e.E.Script.Enqueue("h9g7"); e.E.Script.Enqueue("h9g7"); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task;
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1); e.G.PauseGame();
    gate.SetResult(); e.PumpFor(80);
    C("paused while thinking: the search is dropped and nothing is played", e.G.Moves.Count == 1 && e.E.Count == 1 && !e.Ai.IsThinking);
    e.G.ResumeGame(); e.Pump(() => e.G.Moves.Count == 2);
    C("... and it searches again after the resume", e.G.Moves.Count == 2 && e.E.Count == 2);
    e = Make(); e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.G.Resign(P1); e.PumpFor(80);
    C("game over: no search and no reply", e.G.IsGameOver && e.E.Count == 0 && e.G.Moves.Count == 1);
    e = Make(); e.E.Script.Enqueue("h9g7"); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task;
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1); e.G.Resign(P1); gate.SetResult(); e.PumpFor(80);
    C("game over while thinking: the result is dropped", e.G.IsGameOver && e.G.Moves.Count == 1);

    // --- leaving the game screen ---
    e = Make(); e.E.Script.Enqueue("h9g7"); e.E.Script.Enqueue("h9g7"); gate = new TaskCompletionSource(); e.E.Gate = () => gate.Task;
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    e.Nav.Show(ScreenId.MainMenu); gate.SetResult();
    var end = DateTime.UtcNow.AddMilliseconds(80); while (DateTime.UtcNow < end) { e.Q.Drain(); Thread.Sleep(2); }
    C("left the game screen: the result is not played", e.G.Moves.Count == 1);
    e.Nav.Show(ScreenId.Game); e.Pump(() => e.G.Moves.Count == 2);
    C("back on the game screen: it searches again and plays", e.G.Moves.Count == 2 && e.E.Count == 2);

    // --- computer first, undo, restart ---
    e = Make(AiPlayerSide.Second); e.E.Script.Enqueue("h2e2"); e.E.Script.Enqueue("h2e2"); e.E.Script.Enqueue("h0g2");
    C("computer first: computer P1, human P2", e.G.ComputerSide == P1 && e.G.LocalSide == P2 && e.G.CurrentTurn == P1);
    e.Pump(() => e.G.Moves.Count == 1);
    C("computer first: it starts by itself, on the start position", e.G.Moves.Count == 1 && e.G.Moves[0].Iccs == "h2e2" && e.E.Calls[0].Position.EarlierMoves.Count == 0 && e.G.CurrentTurn == P2);
    e.Session.Restart();
    C("restart: the same sides, an empty board", e.G.ComputerSide == P1 && e.G.LocalSide == P2 && e.G.Moves.Count == 0);
    e.Pump(() => e.G.Moves.Count == 1);
    C("restart: the computer opens again", e.G.Moves.Count == 1 && e.G.Moves[0].Side == P1 && e.E.Count == 2);
    e.Human("h9g7"); e.Pump(() => e.G.Moves.Count == 3);
    C("computer first: replies to the human", e.G.Moves.Count == 3 && e.G.Moves[2].Side == P1);

    // --- random side ---
    var sides = new HashSet<PlayerSide>(); var rnd = new Random(7);
    for (int i = 0; i < 30; i++) { e = Make(AiPlayerSide.Random, random: rnd); sides.Add(e.G.ComputerSide.Value); if (e.G.LocalSide == e.G.ComputerSide) sides.Add(PlayerSide.None); }
    C("random side: both sides come up, the human is always the other", sides.Contains(P1) && sides.Contains(P2) && !sides.Contains(PlayerSide.None));

    // --- failures ---
    lock (log) log.Clear();
    e = Make(); e.E.Throw = new InvalidOperationException("boom");
    e.Human("h2e2"); e.Pump(() => e.E.Count >= 1 && !e.Ai.IsThinking);
    e.PumpFor(80);
    C("a throwing engine: no crash, no move, one try, logged", e.G.Moves.Count == 1 && e.E.Count == 1 && !e.Ai.IsThinking && log.Any(l => l.Contains("(AI)") && l.Contains("boom")));
    e.G.Undo(); e.Human("h2e2"); e.E.Throw = null; e.E.Script.Enqueue("h9g7"); e.Pump(() => e.G.Moves.Count == 2);
    C("a throwing engine: after undo the computer tries again", e.G.Moves.Count == 2);
    e = Make(); e.E.Script.Enqueue("a0a9");
    e.Human("h2e2"); e.Pump(() => e.E.Count >= 1 && !e.Ai.IsThinking); e.PumpFor(60);
    C("an illegal engine move is refused and logged, not retried", e.G.Moves.Count == 1 && e.E.Count == 1 && log.Any(l => l.Contains("not legal")));
    e = Make(); e.Human("h2e2"); e.PumpFor(150);
    C("an engine with no move: nothing is played, one try", e.G.Moves.Count == 1 && e.E.Count == 1);
    var bad = new Env(); bad.G = new GameManager(); bad.S.PlayerSide = AiPlayerSide.First; bad.S.Level = EngineLevel.Beginner;
    bad.Ai = new AiOpponent(() => bad.G, bad.Q, bad.Nav, bad.S, null, level => throw new InvalidOperationException("no engine"), TimeSpan.Zero);
    bad.Session = new GameSession(() => bad.G, bad.Nav, bad.Ai); bad.Session.StartVsComputer(GameKind.Traditional);
    bad.Human("h2e2"); bad.Pump(() => bad.G.Moves.Count == 2, 8000);
    C("an engine that cannot be created falls back to the built-in one", bad.G.Moves.Count == 2 && log.Any(l => l.Contains("using the built-in")));
    bad.Ai.Dispose();

    // --- limits and clocks ---
    e = Make(minThink: TimeSpan.Zero); e.S.Level = EngineLevel.Intermediate; e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    var lim = e.E.Calls[0].Limits;
    C("limits: 中級 level searches to depth 4 with count-up clocks", lim.Depth == 4 && lim.MoveTime == TimeSpan.FromSeconds(1) && lim.OwnRemainingMs == null && lim.OpponentRemainingMs == null && e.G.Rules.TimerMode == TimerMode.CountUp);
    e = Make(rules: new Rules { StepTimeLimit = TimeSpan.FromSeconds(2) }); e.S.Level = EngineLevel.Strongest; e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.E.Count == 1);
    C("limits: count-up ignores the shared countdown step limit", e.E.Calls[0].Limits.MoveTime == TimeSpan.FromSeconds(1) && e.E.Calls[0].Limits.OwnRemainingMs == null);
    e = Make(minThink: TimeSpan.FromMilliseconds(300)); e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); var t0 = DateTime.UtcNow; e.Pump(() => e.G.Moves.Count == 2);
    C("a reply takes at least the minimum think time", e.G.Moves.Count == 2 && (DateTime.UtcNow - t0).TotalMilliseconds >= 250);
    e = Make(); e.E.Script.Enqueue("h9g7");
    e.Human("h2e2"); e.Pump(() => e.G.Moves.Count == 2);
    C("the computer's step clock runs on its turn and the human's after", e.G.Player1.Timer.State == Chinese_Chess_v3.Game.Core.Players.TimerState.Active && e.G.Player2.Timer.State == Chinese_Chess_v3.Game.Core.Players.TimerState.Idle);

    // --- the session without an opponent, and other kinds ---
    var noAi = new GameSession(() => new GameManager(), new Nav());
    var refused = false; try { noAi.StartVsComputer(GameKind.Traditional); } catch (InvalidOperationException) { refused = true; }
    var unsupported = false; try { e.Session.StartVsComputer(GameKind.Flip); } catch (NotSupportedException) { unsupported = true; }
    C("session: no opponent / a kind not built yet is refused", refused && unsupported && GameSession.CanStartVsComputer(GameKind.Traditional) && !GameSession.CanStartVsComputer(GameKind.ThreeKingdoms));
    e.Ai.Dispose();
    C("dispose: stops thinking", !e.Ai.IsThinking);
  }
}
