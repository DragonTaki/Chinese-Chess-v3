using Chinese_Chess_v3.Game.Application.Session;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.Saves;
// GameManager.Restart: the current game again, in its current mode, from its starting position.
static class RestartTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static string Fen(GameManager g) => XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn));
  static void Play(GameManager g, params string[] iccs) { foreach (var m in iccs) { IccsMove.TryParse(m, out var mv); g.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY); } }

  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;

    // --- Standard game ---
    var g = new GameManager(); int resets = 0; g.BoardReset += () => resets++;
    Play(g, "h2e2", "h9g7", "h0g2");
    g.Restart();
    C("standard: back to the start position, red to move, no moves, clean", Fen(g) == XiangqiFen.StartPosition && g.CurrentTurn == R && g.Moves.Count == 0 && !g.HasUnsavedChanges && !g.CanUndo && g.Mode == GameMode.Normal);
    C("standard: BoardReset raised, clocks reset with red's step running", resets == 1 && g.Player1.Timer.State == TimerState.Active && g.Player2.Timer.State == TimerState.Idle && g.Player1.Timer.CurrentTotalTime == TimeSpan.Zero);

    // --- Game over is cleared ---
    g.Resign(R);
    C("game over before restart", g.IsGameOver);
    g.Restart();
    C("game over: restart reopens the game", !g.IsGameOver && g.Result == null && g.Winner == PlayerSide.None && g.TryMove(7, 7, 4, 7));

    // --- Custom start (black to move first) ---
    var c = new GameManager();
    c.LoadCustomBoard(XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R b").Pieces, PieceColor.Black);
    string customFen = Fen(c);
    Play(c, "d9e9");
    c.Restart();
    C("custom start: same position and side to move again (Player1 plays black)", Fen(c) == customFen && c.CurrentTurn == R && c.ColorOf(R) == PieceColor.Black && c.Moves.Count == 0);

    // --- HalfCenter: new shuffle, same variant ---
    foreach (bool hidden in new[] { true, false }) {
      var h = new GameManager(); h.StartHalfCenter(hiddenChess: hidden, HalfCenterDealer.Create(3));
      string before = string.Join("", h.Board.GetAllPieces().OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => $"{p.X}{p.Y}{(int)p.Type}"));
      h.TryFlip(0, 0);
      h.Restart();
      string after = string.Join("", h.Board.GetAllPieces().OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => $"{p.X}{p.Y}{(int)p.Type}"));
      var ps = h.Board.GetAllPieces().ToList();
      C($"HalfCenter hidden={hidden}: same variant, fresh 32-piece game, nobody decided, no moves",
        h.Board.Type == BoardType.HalfCenter && h.Rules.IsHiddenChess == hidden && ps.Count == 32 && ps.All(p => p.CurrentInfo.IsFaceUp == !hidden && p.Side == PlayerSide.None) && h.Moves.Count == 0 && h.CurrentTurn == R && !h.IsGameOver);
      var layouts = new HashSet<string> { after };
      for (int i = 0; i < 4; i++) { System.Threading.Thread.Sleep(20); h.Restart(); layouts.Add(string.Join("", h.Board.GetAllPieces().OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => $"{p.X}{p.Y}{(int)p.Type}"))); }
      C($"HalfCenter hidden={hidden}: restarts are reshuffled", layouts.Count > 1);
    }
    var hd = new GameManager(); hd.StartHalfCenter(hiddenChess: false, HalfCenterDealer.Create()); hd.Restart();
    C("HalfCenter 明棋: default rules untouched by restart", hd.DefaultRulesFor(GameKind.OpenHalf).IsHiddenChess == new Rules().IsHiddenChess);

    // --- Endgame ---
    var pz = EndgamePgn.Parse("[Difficulty \"1\"]\n[Goal \"x\"]\n[FEN \"3k5/R8/9/9/9/9/9/9/9/4K3R b\"]\n", "0007-測試.pgn", PgnOrigin.User, "資料夾");
    var e = new GameManager(); e.StartEndgame(pz);
    string pzFen = Fen(e);
    Play(e, "d9e9", "a8a0");
    e.Restart();
    C("endgame: same puzzle again (position, side to move, mode, origin)", Fen(e) == pzFen && e.CurrentTurn == R && e.ColorOf(R) == PieceColor.Black && e.Moves.Count == 0 && e.Mode == GameMode.Endgame && e.CurrentEndgame == pz && e.OriginId == pz.Id && !e.CanUndo);

    // --- Opening ---
    var o = OpeningPgn.Parse("[Ecco \"C30\"]\n1. h2e2 h9g7 2. h0g2 *", "0001-測.pgn", PgnOrigin.User, "夾");
    var op = new GameManager(); op.StartOpening(o);
    Play(op, "i9h9", "e2e6");
    op.Restart();
    C("opening: preset line replayed, undo floor at its end, clean", op.Moves.Count == 3 && op.UndoFloor == 3 && op.CurrentOpening == o && op.Mode == GameMode.Opening && !op.HasUnsavedChanges && !op.CanUndo && op.CurrentTurn == K);

    // --- Saved game: restart = loading it again (author decision 2026-10-02) ---
    string tmp = Path.Combine(Path.GetTempPath(), "restart-test-" + Guid.NewGuid().ToString("N"));
    var src = new GameManager(); src.StartOpening(o);
    Play(src, "i9h9", "e2e6");
    string path = Path.Combine(tmp, "對局", "r_" + Guid.NewGuid().ToString("N") + ".pgn");
    src.SaveGame(path, "紅方", "黑方", new DateTime(2026, 10, 2));
    var saved = SavedGameLoader.LoadFile(path, "對局", new List<string>());
    var sg = new GameManager(); sg.LoadSavedGame(saved);
    C("saved: loaded with all 5 moves", sg.Moves.Count == 5 && sg.Mode == GameMode.Opening);
    sg.Restart();
    string loadedFen = Fen(sg);
    Play(sg, "c6c5");
    sg.Restart();
    C("saved: restart = the loaded position again (all 5 moves, preset floor kept)", sg.Moves.Count == 5 && Fen(sg) == loadedFen && sg.UndoFloor == saved.PresetPlies && sg.InitialFen == saved.Fen && sg.Mode == GameMode.Opening && !sg.HasUnsavedChanges && !sg.IsGameOver);
    sg.Restart();
    C("saved: restarting twice is stable", sg.Moves.Count == 5 && Fen(sg) == loadedFen);
    try { Directory.Delete(tmp, true); } catch (IOException) { }

    // --- Normal saved game with a game-over end: restart reopens it ---
    var ns = new GameManager(); Play(ns, "h2e2", "h9g7"); ns.Resign(K);
    string p2 = Path.Combine(tmp, "對局", "r_" + Guid.NewGuid().ToString("N") + ".pgn");
    ns.SaveGame(p2, "紅方", "黑方", new DateTime(2026, 10, 2));
    var s2 = SavedGameLoader.LoadFile(p2, "對局", new List<string>());
    var nl = new GameManager(); nl.LoadSavedGame(s2);
    C("saved ended: loaded as over", nl.IsGameOver);
    bool? restartFlag = null; nl.GameOver += _ => restartFlag = nl.IsReplaying;
    nl.Restart();
    C("saved ended: restart = loaded again, ended again (not announced)", nl.IsGameOver && nl.Moves.Count == 2 && nl.Result?.Reason == GameOverReason.Resign && restartFlag == true && !nl.IsReplaying);
    try { Directory.Delete(tmp, true); } catch (IOException) { }

    // --- IsReplaying: a loaded ended game's GameOver is flagged, a live one is not ---
    var mate = new GameManager(); mate.LoadCustomBoard(XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R w").Pieces);
    bool liveFlag = true; mate.GameOver += _ => liveFlag = mate.IsReplaying; mate.TryMove(8, 9, 8, 0);
    C("IsReplaying: false for a game that just ended", mate.IsGameOver && liveFlag == false && !mate.IsReplaying);
    string p3 = Path.Combine(tmp, "對局", "r_" + Guid.NewGuid().ToString("N") + ".pgn");
    mate.SaveGame(p3, "紅方", "黑方", new DateTime(2026, 10, 2));
    var s3 = SavedGameLoader.LoadFile(p3, "對局", new List<string>());
    var ml = new GameManager(); bool? loadFlag = null; ml.GameOver += _ => loadFlag = ml.IsReplaying; ml.LoadSavedGame(s3);
    C("IsReplaying: true while a saved mate is replayed, false afterwards", loadFlag == true && ml.IsGameOver && !ml.IsReplaying);
    var rl = new GameManager(); bool? resFlag = null; rl.GameOver += _ => resFlag = rl.IsReplaying; rl.LoadSavedGame(s2);
    C("IsReplaying: true while a saved resignation comes back", resFlag == true && !rl.IsReplaying);
    try { Directory.Delete(tmp, true); } catch (IOException) { }

    // --- Cleared board: falls back to the standard start ---
    var cl = new GameManager(); cl.ClearBoard(); cl.Restart();
    C("cleared board: standard start", Fen(cl) == XiangqiFen.StartPosition && cl.Board.GetAllPieces().Count() == 32);

    // --- Switching games: restart follows the newest game ---
    var sw = new GameManager(); sw.StartEndgame(pz); sw.ResetBoardToDefault(); Play(sw, "h2e2"); sw.Restart();
    C("a new standard game forgets the old endgame", sw.CurrentEndgame == null && sw.Mode == GameMode.Normal && Fen(sw) == XiangqiFen.StartPosition);
    f += F;
  }
}
