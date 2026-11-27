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
// Author decisions of 2026-10-02 (docs/HANDOFF.md section 3): rules fixed per game, count-up
// clocks only measure, 車衝/馬斜 captures ignore rank, restarting a loaded save = loading it again.
static class DecisionTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static void Play(GameManager g, params string[] iccs) { foreach (var m in iccs) { IccsMove.TryParse(m, out var mv); g.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY); } }

  public static void Run(ref int f) {
    RulesPerGame();
    CountUpClocks();
    RushAndDiagonalIgnoreRank();
    RestartLoadedSave();
    LocalSideTests();
    f += F;
  }

  // --- 1. Rules are fixed per game: every game plays by its own copy of its kind's default rules ---
  static void RulesPerGame() {
    var pz = EndgamePgn.Parse("[Difficulty \"1\"]\n[Goal \"x\"]\n[FEN \"3k5/R8/9/9/9/9/9/9/9/4K3R b\"]\n", "0007-測試.pgn", PgnOrigin.User, "資料夾");
    var op = OpeningPgn.Parse("[Ecco \"C30\"]\n1. h2e2 h9g7 *", "0001-測.pgn", PgnOrigin.User, "夾");
    var T = GameKind.Traditional;
    var starts = new (string name, GameKind kind, Action<GameManager> start)[] {
      ("constructor", T, g => { }),
      ("ResetBoardToDefault", T, g => g.ResetBoardToDefault()),
      ("LoadCustomBoard", T, g => g.LoadCustomBoard(XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R w").Pieces)),
      ("StartHalfCenter", GameKind.DarkHalf, g => g.StartHalfCenter(true, HalfCenterDealer.Create(1))),
      ("StartEndgame", T, g => g.StartEndgame(pz)),
      ("StartOpening", T, g => g.StartOpening(op)),
      ("ClearBoard", T, g => g.ClearBoard()),
    };
    foreach (var (name, kind, start) in starts) {
      var g = new GameManager(new Rules { CanGeneralSeeGeneral = false, TotalTimeLimit = TimeSpan.FromMinutes(30) });
      start(g);
      var D = g.DefaultRulesFor(kind);
      C($"rules per game ({name}): own copy, same values", g.Rules != D && !g.Rules.CanGeneralSeeGeneral && g.Rules.TotalTimeLimit == TimeSpan.FromMinutes(30));
      // A settings edit (ApplyTo on the kind's default rules) mid-game does not reach the running game.
      D.CanGeneralSeeGeneral = true; D.TotalTimeLimit = TimeSpan.FromMinutes(5); D.IsChariotRushHorseDiagonal = true;
      C($"rules per game ({name}): settings change does not affect the running game", !g.Rules.CanGeneralSeeGeneral && g.Rules.TotalTimeLimit == TimeSpan.FromMinutes(30) && !g.Rules.IsChariotRushHorseDiagonal
        && g.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(30));
      // Restart keeps the restarted game's rules (a new copy of them).
      if (g.Board.Type == BoardType.Full || g.Board.Type == BoardType.HalfCenter) {
        var before = g.Rules; g.Restart();
        C($"rules per game ({name}): restart keeps the game's rules (new copy)", g.Rules != before && g.Rules != D && !g.Rules.CanGeneralSeeGeneral && g.Rules.TotalTimeLimit == TimeSpan.FromMinutes(30) && !g.Rules.IsChariotRushHorseDiagonal);
      }
      // The next new game of the same kind starts with the edited settings.
      if (name == "constructor") g.ResetBoardToDefault(); else start(g);
      C($"rules per game ({name}): next new game takes the new settings", g.Rules.CanGeneralSeeGeneral && g.Rules.TotalTimeLimit == TimeSpan.FromMinutes(5) && g.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(5) && g.Rules != D);
    }
    // HalfCenter's 暗棋/明棋 choice stays with the game through a restart even after the settings change.
    var h = new GameManager(); h.StartHalfCenter(hiddenChess: false, HalfCenterDealer.Create(2));
    h.DefaultRulesFor(GameKind.OpenHalf).IsChariotRushHorseDiagonal = true; h.Restart();
    C("rules per game (HalfCenter 明棋): restart is still 明棋, settings edit ignored", !h.Rules.IsHiddenChess && !h.Rules.IsChariotRushHorseDiagonal && h.Board.GetAllPieces().All(p => p.CurrentInfo.IsFaceUp));
    // A loaded save: the file's rules over a copy of the defaults as they were at load time.
    string tmp = Path.Combine(Path.GetTempPath(), "decision-test-" + Guid.NewGuid().ToString("N"));
    var src = new GameManager(new Rules { CanGeneralSeeGeneral = true }); Play(src, "h2e2", "h9g7");
    string path = Path.Combine(tmp, "對局", "d.pgn"); src.SaveGame(path, "紅", "黑", new DateTime(2026, 10, 2));
    var saved = SavedGameLoader.LoadFile(path, "對局", new List<string>());
    var l = new GameManager(new Rules { IsChariotRushHorseDiagonal = false }); l.LoadSavedGame(saved);
    l.DefaultRulesFor(GameKind.Traditional).CanGeneralSeeGeneral = false; l.DefaultRulesFor(GameKind.Traditional).IsChariotRushHorseDiagonal = true;
    C("rules per game (loaded save): file's rules, settings edit ignored", l.Rules != l.DefaultRulesFor(GameKind.Traditional) && l.Rules.CanGeneralSeeGeneral && !l.Rules.IsChariotRushHorseDiagonal);
    l.Restart();
    C("rules per game (loaded save): restart keeps the loaded game's rules", l.Rules.CanGeneralSeeGeneral && !l.Rules.IsChariotRushHorseDiagonal);
    try { Directory.Delete(tmp, true); } catch (IOException) { }

    // Per-kind rule sets (author decision 2026-10-02): each game kind starts from its own rules.
    var ks = new GameRuleSets();
    ks[GameKind.Traditional].TotalTimeLimit = TimeSpan.FromMinutes(10);
    ks[GameKind.DarkHalf].TotalTimeLimit = TimeSpan.FromMinutes(20); ks[GameKind.DarkHalf].CanCaptureHiddenPiece = true;
    ks[GameKind.OpenHalf].TotalTimeLimit = TimeSpan.FromMinutes(25); ks[GameKind.OpenHalf].IsAllowChainCapture = true;
    C("rule sets: one object per kind", Enum.GetValues<GameKind>().Select(k => ks[k]).Distinct().Count() == Enum.GetValues<GameKind>().Length);
    var shared = new Rules { CanGeneralSeeGeneral = true }; var fromOne = new GameRuleSets(shared);
    C("rule sets: from one Rules, every kind its own copy", Enum.GetValues<GameKind>().All(k => fromOne[k] != shared && fromOne[k].CanGeneralSeeGeneral) && fromOne[GameKind.Flip] != fromOne[GameKind.Traditional]);
    var kg = new GameManager(ks);
    C("rule sets: first game is Traditional", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(10) && kg.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(10) && kg.Rules != ks[GameKind.Traditional] && kg.DefaultRuleSets == ks);
    kg.StartHalfCenter(true, HalfCenterDealer.Create(1));
    C("rule sets: 暗棋半盤 plays by DarkHalf (own copy, hidden)", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(20) && kg.Rules.CanCaptureHiddenPiece && !kg.Rules.IsAllowChainCapture && kg.Rules.IsHiddenChess && kg.Rules != ks[GameKind.DarkHalf]);
    kg.StartHalfCenter(false, HalfCenterDealer.Create(1));
    C("rule sets: 明棋半盤 plays by OpenHalf (face up)", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(25) && kg.Rules.IsAllowChainCapture && !kg.Rules.CanCaptureHiddenPiece && !kg.Rules.IsHiddenChess);
    ks[GameKind.OpenHalf].TotalTimeLimit = TimeSpan.FromMinutes(1); kg.Restart();
    C("rule sets: restart keeps the game's own rules", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(25) && !kg.Rules.IsHiddenChess);
    kg.StartEndgame(pz);
    C("rule sets: endgame plays by Traditional", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(10) && !kg.Rules.CanCaptureHiddenPiece);
    kg.StartOpening(op);
    C("rule sets: opening plays by Traditional", kg.Rules.TotalTimeLimit == TimeSpan.FromMinutes(10));
    C("rule sets: KindFor board types", GameRuleSets.KindFor(BoardType.Full) == GameKind.Traditional && GameRuleSets.KindFor(BoardType.HalfCenter) == GameKind.DarkHalf && GameRuleSets.KindFor(BoardType.HalfCross) == GameKind.ThreeKingdoms);
  }

  // --- 2. Count-up (正數) clocks only measure time: no limit, no time-up loss, no increment ---
  static void CountUpClocks() {
    Func<double, TimeSpan> S = TimeSpan.FromSeconds;
    var g = new GameManager(new Rules { TimerMode = TimerMode.CountUp, TotalTimeLimit = TimeSpan.FromMilliseconds(10), StepTimeLimit = TimeSpan.FromMilliseconds(10),
      IncrementPerMove = S(30), EnableStepTimer = true, EndGameWhenTimesUp = true });
    int overs = 0; g.GameOver += _ => overs++;
    System.Threading.Thread.Sleep(40); g.UpdateTimers(); g.UpdateTimers();
    var t = g.Player1.Timer;
    C("count-up: past both 'limits', no time-up, game goes on", overs == 0 && !g.IsGameOver && t.State == TimerState.Active && t.CurrentTotalTime > TimeSpan.FromMilliseconds(30) && !t.HasTimeLimit);
    C("count-up: total and step shown as elapsed", new Chinese_Chess_v3.Game.Application.InfoBoards.ClockFormatter().GetTotalTimeString(t) != "00:00.00" && new Chinese_Chess_v3.Game.Application.InfoBoards.ClockFormatter().GetStepTimeString(t) != "00:00.00");
    var before = t.CurrentTotalTime;
    Play(g, "h2e2");
    C("count-up: no increment after a move", t.CurrentTotalTime >= before && g.Player2.Timer.State == TimerState.Active);
    // The step time is measured even with the step limit switched off (nothing to limit).
    var off = new GameManager(new Rules { TimerMode = TimerMode.CountUp, EnableStepTimer = false });
    System.Threading.Thread.Sleep(20); off.UpdateTimers();
    C("count-up: step time measured even with step_timer off", off.Player1.Timer.CurrentStepTime > TimeSpan.Zero);
    // Countdown still times out (unchanged).
    var cd = new GameManager(new Rules { TimerMode = TimerMode.CountDown, StepTimeLimit = TimeSpan.FromMilliseconds(10) });
    System.Threading.Thread.Sleep(30); cd.UpdateTimers();
    C("countdown: still loses on time", cd.IsGameOver && cd.Result.Reason == GameOverReason.TimeUp && cd.Player1.Timer.HasTimeLimit);
    // A clock switched to count-up mid-way (e.g. a rules copy) never fires TimeUp.
    var pt = new PlayerTimer(TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(5), mode: TimerMode.CountUp); int fired = 0; pt.TimeUp += () => fired++;
    pt.StartStep(); System.Threading.Thread.Sleep(20); pt.Update(); pt.EndStep();
    C("count-up PlayerTimer: no TimeUp, no increment", fired == 0 && pt.State == TimerState.Idle && pt.CurrentTotalTime > TimeSpan.Zero);

    // PGN: count-up writes no time control ("-") and no limit tags; reading "-" leaves the limits at the defaults.
    string tmp = Path.Combine(Path.GetTempPath(), "decision-test-" + Guid.NewGuid().ToString("N"));
    var src = new GameManager(new Rules { TimerMode = TimerMode.CountUp, TotalTimeLimit = S(600), IncrementPerMove = S(5) });
    Play(src, "h2e2", "h9g7");
    string text = src.ExportPgn("紅", "黑", new DateTime(2026, 10, 2));
    C("count-up PGN: [TimeControl \"-\"], no StepTime/StepTimer/LoseOnTimeUp, mode and clocks kept", text.Contains("[TimeControl \"-\"]") && !text.Contains("[StepTime ") && !text.Contains("[StepTimer ")
      && !text.Contains("[LoseOnTimeUp ") && text.Contains("[TimerMode \"CountUp\"]") && text.Contains("[P1TimeUsed \""));
    string path = Path.Combine(tmp, "對局", "cu.pgn"); src.SaveGame(path, "紅", "黑", new DateTime(2026, 10, 2));
    var saved = SavedGameLoader.LoadFile(path, "對局", new List<string>());
    C("count-up PGN: loads, no time limit read from '-'", saved != null && saved.TotalTimeLimit == null && saved.IncrementPerMove == null && saved.TimerMode == TimerMode.CountUp && saved.EndGameWhenTimesUp == null);
    var l = new GameManager(); l.LoadSavedGame(saved);
    C("count-up PGN: loaded game counts up and cannot time out", l.Rules.TimerMode == TimerMode.CountUp && l.Player1.Timer.Mode == TimerMode.CountUp && !l.Player1.Timer.HasTimeLimit && l.Moves.Count == 2);
    var unknown = SavedGamePgn.Parse("[TimeControl \"?\"]\n" + text.Replace("[TimeControl \"-\"]\n", ""), "x.pgn", PgnOrigin.User);
    C("PGN: [TimeControl \"?\"] (unknown) reads as no time control", unknown.TotalTimeLimit == null && unknown.IncrementPerMove == null);
    var cdText = new GameManager().ExportPgn("a", "b");
    C("countdown PGN: still total+increment and the limit tags", cdText.Contains("[TimeControl \"1800+0\"]") && cdText.Contains("[StepTime \"300\"]") && cdText.Contains("[LoseOnTimeUp \"true\"]"));
    try { Directory.Delete(tmp, true); } catch (IOException) { }
  }

  // --- 3. 車衝 / 馬斜 captures ignore rank on HalfCenter (docs/DARK-CHESS-RULES.md §2 / §4) ---
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s, bool up = true) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, up);
  static Board HB(Rules r, params PieceInfo[] ps) { var b = new Board(BoardType.HalfCenter, r); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static GameManager HG(Rules r, params PieceInfo[] ps) { var g = new GameManager(r); g.LoadCustomBoard(new List<PieceInfo>(ps), PieceColor.Red, BoardType.HalfCenter); return g; }
  static void RushAndDiagonalIgnoreRank() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ad = PieceType.Advisor, El = PieceType.Elephant, Ch = PieceType.Chariot, Ho = PieceType.Horse, So = PieceType.Soldier;
    var rush = new Rules { IsChariotRushHorseDiagonal = true };
    // Red Chariot (0,0); black General 3 squares right (3,0), black Advisor adjacent above (0,1).
    var b = HB(rush, I(Ch,0,0,R), I(Gn,3,0,K), I(Ad,0,1,K), I(So,7,3,R));
    var ch = b.GetPiece(0,0);
    C("車衝: multi-square capture ignores rank (takes the General)", ch.CanMoveTo(b,3,0) && ch.GetLegalMoves(b).Contains((3,0)));
    C("車衝: adjacent one-step capture follows rank (no Advisor)", !ch.CanMoveTo(b,0,1) && !ch.GetLegalMoves(b).Contains((0,1)));
    var b2 = HB(rush, I(Ch,0,0,R), I(So,1,0,K), I(Ad,0,2,K));
    var c2 = b2.GetPiece(0,0);
    C("車衝: adjacent weaker piece still captured by rank", c2.CanMoveTo(b2,1,0));
    C("車衝: two squares away the stronger Advisor is captured", c2.CanMoveTo(b2,0,2) && c2.GetLegalMoves(b2).Contains((0,2)));
    C("車衝: still blocked by a piece in between", !HB(rush, I(Ch,0,0,R), I(So,1,0,R), I(Gn,3,0,K)).GetPiece(0,0).CanMoveTo(HB(rush, I(Ch,0,0,R), I(So,1,0,R), I(Gn,3,0,K)),3,0));
    C("車衝: own piece never captured", !HB(rush, I(Ch,0,0,R), I(Ad,3,0,R)).GetPiece(0,0).CanMoveTo(HB(rush, I(Ch,0,0,R), I(Ad,3,0,R)),3,0));
    var noRush = HB(new Rules(), I(Ch,0,0,R), I(Gn,1,0,K));
    C("no 車衝: one step by rank (no General)", !noRush.GetPiece(0,0).CanMoveTo(noRush,1,0));
    // Played through GameManager: the General is removed.
    var g = HG(rush, I(Ch,0,0,R), I(Gn,3,0,K), I(So,7,3,K));
    C("車衝: rush capture of the General as a move", g.TryMove(0,0,3,0) && g.Board.GetPiece(3,0)?.Type == Ch && g.LastMove.Captured?.Type == Gn);
    // Hidden capture: a face-down General two squares away is revealed and captured.
    var hid = new Rules { IsChariotRushHorseDiagonal = true, CanCaptureHiddenPiece = true, IsCaptureHiddenPieceStrongerSuicide = true };
    var hg = HG(hid, I(Ch,0,0,R), I(Gn,2,0,K, up:false), I(So,7,3,K));
    C("車衝 暗吃: revealed General two squares away is captured", hg.TryMove(0,0,2,0) && hg.LastMove.Kind == MoveKind.HiddenCapture && hg.Board.GetPiece(2,0)?.Type == Ch);
    var hg2 = HG(hid, I(Ch,0,0,R), I(Gn,1,0,K, up:false), I(So,7,3,K));
    C("車衝 暗吃: revealed adjacent General follows rank (mover dies)", hg2.TryMove(0,0,1,0) && hg2.LastMove.Kind == MoveKind.HiddenStrongerSuicide && hg2.Board.GetPiece(0,0) == null);

    var diag = new Rules { IsChariotRushHorseDiagonal = true };
    var hb = HB(diag, I(Ho,1,1,R), I(Gn,2,2,K), I(Ad,0,0,K), I(So,1,2,K));
    var ho = hb.GetPiece(1,1);
    C("馬斜: diagonal capture ignores rank (General, Advisor)", ho.CanMoveTo(hb,2,2) && ho.CanMoveTo(hb,0,0) && ho.GetLegalMoves(hb).Contains((2,2)) && ho.GetLegalMoves(hb).Contains((0,0)));
    C("馬斜: no orthogonal move at all", !ho.CanMoveTo(hb,1,2) && !ho.GetLegalMoves(hb).Contains((1,2)));
    C("馬斜: own piece never captured", !HB(diag, I(Ho,1,1,R), I(El,2,2,R)).GetPiece(1,1).CanMoveTo(HB(diag, I(Ho,1,1,R), I(El,2,2,R)),2,2));
    var noDiag = HB(new Rules(), I(Ho,1,1,R), I(El,1,2,K));
    C("no 馬斜: one step by rank (no Elephant)", !noDiag.GetPiece(1,1).CanMoveTo(noDiag,1,2));
    var hd = HG(new Rules { IsChariotRushHorseDiagonal = true, CanCaptureHiddenPiece = true }, I(Ho,1,1,R), I(Gn,2,2,K, up:false), I(So,7,3,K));
    C("馬斜 暗吃: revealed General is captured", hd.TryMove(1,1,2,2) && hd.LastMove.Kind == MoveKind.HiddenCapture && hd.Board.GetPiece(2,2)?.Type == Ho);
  }

  // --- 4. Restarting a loaded saved game = loading it again (from the record read at load time) ---
  static void RestartLoadedSave() {
    Func<double, TimeSpan> S = TimeSpan.FromSeconds;
    string tmp = Path.Combine(Path.GetTempPath(), "decision-test-" + Guid.NewGuid().ToString("N"));
    var src = new GameManager(); Play(src, "h2e2", "h9g7", "h0g2");
    src.Player1.Timer.RestoreClockState(new ClockState(S(1), S(50)), active: false, paused: false);
    src.Player2.Timer.RestoreClockState(new ClockState(S(7), S(20)), active: true, paused: false);
    string path = Path.Combine(tmp, "對局", "rs.pgn"); src.SaveGame(path, "紅", "黑", new DateTime(2026, 10, 2));
    var saved = SavedGameLoader.LoadFile(path, "對局", new List<string>());
    var g = new GameManager(); g.LoadSavedGame(saved);
    string fen = XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn));
    Play(g, "i9h9", "g0e2"); g.Undo(); Play(g, "b9c7");
    // The file is deleted: the restart still works, from the record read at load time.
    File.Delete(path);
    g.Restart();
    C("restart loaded save: same position, moves, side to move", XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn)) == fen && g.Moves.Count == 3 && g.CurrentTurn == PlayerSide.Player2 && !g.HasUnsavedChanges);
    C("restart loaded save: clocks as saved (side to move's step running)", g.Player1.Timer.CurrentTotalTime == S(50) && g.Player2.Timer.CurrentTotalTime == S(20) && g.Player2.Timer.CurrentStepTime == S(7)
      && g.Player2.Timer.State == TimerState.Active && g.Player1.Timer.State == TimerState.Idle);
    C("restart loaded save: undo back to the save's start like after loading", g.CanUndo && g.UndoFloor == 0 && g.Mode == GameMode.Normal);
    try { Directory.Delete(tmp, true); } catch (IOException) { }
  }

  // --- 5. 己方 (GameManager.LocalSide): left of the info board, saved as [PlayerSide] ---
  static void LocalSideTests() {
    var g = new GameManager(new Rules());
    C("local side: new Full game is red", g.LocalSide == PlayerSide.Player1);
    var blackPz = EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/R8/9/9/9/9/9/9/9/4K3R b\"]\n", "0007-黑先.pgn", PgnOrigin.User, "夾");
    g.StartEndgame(blackPz);
    C("local side: black-to-move endgame is Player1 playing black (the solver)", g.LocalSide == PlayerSide.Player1 && g.ColorOf(g.LocalSide) == PieceColor.Black);
    g.Restart();
    C("local side: endgame restart keeps it", g.LocalSide == PlayerSide.Player1 && g.ColorOf(g.LocalSide) == PieceColor.Black);
    var opRed = OpeningPgn.Parse("[PlayerSide \"1\"]\n1. h2e2 h9g7 *", "0001-紅.pgn", PgnOrigin.User, "夾");
    var opBlack = OpeningPgn.Parse("[PlayerSide \"2\"]\n1. h2e2 h9g7 2. h0g2 *", "0002-黑.pgn", PgnOrigin.User, "夾");
    var opNoTag = OpeningPgn.Parse("1. h2e2 *", "0003-無.pgn", PgnOrigin.User, "夾");
    C("local side: opening tags parsed (1 / 2 / missing = side taking over)", opRed.PlayerSide == PlayerSide.Player1 && opBlack.PlayerSide == PlayerSide.Player2 && opNoTag.PlayerSide == PlayerSide.Player2);
    C("local side: [PlayerSide \"3\"] rejected (no Player3 on the Full board)", Throws(() => OpeningPgn.Parse("[PlayerSide \"3\"]\n1. h2e2 *", "0006-x.pgn", PgnOrigin.User, "夾")));
    C("local side: bad [PlayerSide] rejected", Throws(() => OpeningPgn.Parse("[PlayerSide \"Blue\"]\n1. h2e2 *", "0004-x.pgn", PgnOrigin.User, "夾")));
    g.StartOpening(opBlack);
    C("local side: opening practised as black", g.LocalSide == PlayerSide.Player2);
    var cust = XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R w").Pieces;
    g.LoadCustomBoard(cust, PieceColor.Red, BoardType.Full, PlayerSide.Player2);
    C("local side: custom board uses the chosen side", g.LocalSide == PlayerSide.Player2);
    g.Restart();
    C("local side: custom board restart keeps the chosen side", g.LocalSide == PlayerSide.Player2);
    g.LoadCustomBoard(cust);
    C("local side: custom board default is red", g.LocalSide == PlayerSide.Player1);
    g.StartHalfCenter(true, HalfCenterDealer.Create(3));
    C("local side: half board is the first mover", g.LocalSide == PlayerSide.Player1);
    // Saved as [PlayerSide], read back; a save without the tag is Player1.
    string tmp = Path.Combine(Path.GetTempPath(), "localside-test-" + Guid.NewGuid().ToString("N"));
    var src = new GameManager(new Rules()); src.StartOpening(opBlack);
    string path = Path.Combine(tmp, "開局", "b.pgn"); src.SaveGame(path, "紅", "黑", new DateTime(2026, 10, 2));
    string text = File.ReadAllText(path);
    var saved = SavedGameLoader.LoadFile(path, "開局", new List<string>());
    C("local side: save writes [PlayerSide \"2\"] and reads it back", text.Contains("[PlayerSide \"2\"]") && saved.PlayerSide == PlayerSide.Player2);
    var l = new GameManager(new Rules()); l.LoadSavedGame(saved);
    C("local side: loaded save played as black", l.LocalSide == PlayerSide.Player2);
    l.Restart();
    C("local side: loaded save restart keeps it", l.LocalSide == PlayerSide.Player2);
    var old = SavedGamePgn.Parse(text.Replace("[PlayerSide \"2\"]\n", ""), "o.pgn", PgnOrigin.User);
    C("local side: save without the tag is Player1", old.PlayerSide == PlayerSide.Player1);
    C("local side: [PlayerSide \"Red\"] (old colour name) rejected, also in a save", Throws(() => OpeningPgn.Parse("[PlayerSide \"Red\"]\n1. h2e2 *", "0005-x.pgn", PgnOrigin.User, "夾")) && Throws(() => SavedGamePgn.Parse(text.Replace("[PlayerSide \"2\"]", "[PlayerSide \"Red\"]"), "x.pgn", PgnOrigin.User)));
    try { Directory.Delete(tmp, true); } catch (IOException) { }
  }

  static bool Throws(Action a) { try { a(); return false; } catch (FormatException) { return true; } }
}
