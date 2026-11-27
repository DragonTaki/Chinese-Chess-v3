using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
static class EndgameTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static bool Throws(Action a) { try { a(); return false; } catch (FormatException) { return true; } }
  static readonly string Repo = TestPaths.Repository;
  static string Key(PieceInfo p) => $"{p.Type}/{p.X}/{p.Y}/{p.Color}/{p.Side}/{p.IsFaceUp}";

  // Expected result of each sample's solution, keyed by file name: the events that must appear on
  // some move of the solution, the result, and the winner. Kept here (not in the files).
  record Expect(TacticalEventType[] Events, GameOverReason? Reason, PlayerSide Winner);
  static readonly Dictionary<string, Expect> Samples = new() {
    ["0001-雙車錯.pgn"] = new(new[] { TacticalEventType.Check, TacticalEventType.Checkmate }, GameOverReason.Checkmate, PlayerSide.Player1),
    ["0002-無路可走.pgn"] = new(new[] { TacticalEventType.Stalemate }, GameOverReason.Stalemate, PlayerSide.Player1),
    ["0003-雙將絕殺.pgn"] = new(new[] { TacticalEventType.DoubleCheck, TacticalEventType.Checkmate }, GameOverReason.Checkmate, PlayerSide.Player1),
    ["0004-閃將絕殺.pgn"] = new(new[] { TacticalEventType.DiscoveredCheck, TacticalEventType.Checkmate }, GameOverReason.Checkmate, PlayerSide.Player1),
    ["0005-馬踏抽車.pgn"] = new(new[] { TacticalEventType.ForkingCheckChariot, TacticalEventType.CaptureChariot }, null, PlayerSide.None),
    ["0006-炮打死車.pgn"] = new(new[] { TacticalEventType.TrappedChariot, TacticalEventType.CaptureChariot }, null, PlayerSide.None),
    ["0007-馬踩雙子.pgn"] = new(new[] { TacticalEventType.DoubleAttack, TacticalEventType.CaptureCannon }, null, PlayerSide.None),
    ["0008-黑先雙車錯.pgn"] = new(new[] { TacticalEventType.Check, TacticalEventType.Checkmate }, GameOverReason.Checkmate, PlayerSide.Player1),  // black first: black is Player1
  };

  public static void Run(ref int f) {
    // --- FEN: start position reproduces the classic layout exactly ---
    var (start, side) = XiangqiFen.Parse(XiangqiFen.StartPosition);
    var a = start.Select(Key).OrderBy(x => x).ToList();
    var b = PieceConstants.InitialClassicPieces.Select(Key).OrderBy(x => x).ToList();
    C("FEN start == InitialClassicPieces (32 pieces)", a.Count == 32 && a.SequenceEqual(b) && side == PieceColor.Red);
    C("FEN format(classic) == start FEN", XiangqiFen.Format(PieceConstants.InitialClassicPieces, PieceColor.Red) == XiangqiFen.StartPosition);
    var gm = new GameManager();
    C("FEN of a new game's board == start FEN", XiangqiFen.Format(gm.Board, gm.ColorOf(gm.CurrentTurn)) == XiangqiFen.StartPosition);
    var (bp, bs) = XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/4K4 b - - 0 1");
    C("FEN side b + extra fields", bs == PieceColor.Black);
    C("FEN b: black pieces are Player1's, red Player2's", bp.All(p => p.Side == (p.Color == PieceColor.Black ? PlayerSide.Player1 : PlayerSide.Player2)));
    C("FEN w: red pieces are Player1's", XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/3K5 w").Pieces.All(p => p.Side == (p.Color == PieceColor.Red ? PlayerSide.Player1 : PlayerSide.Player2)));
    C("FEN missing side = red", XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/3K5").FirstColor == PieceColor.Red);
    const string blackFirst = "2b1ka3/4a4/4b4/p8/9/9/P3c4/4B4/4A4/2BAK4 b";
    var (bfPieces, bfColor) = XiangqiFen.Parse(blackFirst);
    C("FEN round trip of a black-first position", XiangqiFen.Format(bfPieces, bfColor) == blackFirst && XiangqiFen.ValidatePosition(bfPieces) == null);
    C("FEN format writes colours, not owners", XiangqiFen.Format(bfPieces.Select(p => p.WithSide(PlayerSide.Player2)), PieceColor.Black) == blackFirst);
    C("FEN E/H letters accepted", XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/2EHK4 w").Pieces.Any(p => p.Type == PieceType.Elephant && p.X == 2 && p.Y == 9));
    C("FEN bad: 9 ranks", Throws(() => XiangqiFen.Parse("9/9/9/9/9/9/9/9/9 w")));
    C("FEN bad: long rank", Throws(() => XiangqiFen.Parse("4k5/9/9/9/9/9/9/9/9/4K4 w")));
    C("FEN bad: short rank", Throws(() => XiangqiFen.Parse("4k3/9/9/9/9/9/9/9/9/4K4 w")));
    C("FEN bad: letter", Throws(() => XiangqiFen.Parse("4x4/9/9/9/9/9/9/9/9/4K4 w")));
    C("FEN bad: side", Throws(() => XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/4K4 x")));
    C("validate: facing generals", XiangqiFen.ValidatePosition(XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/4K4 w").Pieces) != null);
    C("validate: ok", XiangqiFen.ValidatePosition(XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/9/3K5 w").Pieces) == null);
    C("validate: no black general", XiangqiFen.ValidatePosition(XiangqiFen.Parse("9/9/9/9/9/9/9/9/9/3K5 w").Pieces) != null);
    C("validate: general outside palace", XiangqiFen.ValidatePosition(XiangqiFen.Parse("k8/9/9/9/9/9/9/9/9/3K5 w").Pieces) != null);
    // Red chariot checks black on the file while red is to move -> the side that just moved is in check.
    C("validate: opponent in check", XiangqiFen.ValidatePosition(XiangqiFen.Parse("4k4/9/9/9/4R4/9/9/9/9/3K5 w").Pieces) != null);
    C("validate: side to move in check is fine", XiangqiFen.ValidatePosition(XiangqiFen.Parse("4k4/9/9/9/4R4/9/9/9/9/3K5 b").Pieces) == null);

    // --- ICCS mapping ---
    var m = IccsMove.Parse("h2e2");
    C("ICCS h2e2 = (7,7)->(4,7) (炮二平五)", m == new IccsMove(7, 7, 4, 7) && m.ToString() == "h2e2");
    C("ICCS H2-E2 accepted", IccsMove.Parse("H2-E2") == m);
    C("ICCS corners: a0=(0,9), i9=(8,0)", IccsMove.Parse("a0i9") == new IccsMove(0, 9, 8, 0));
    C("ICCS bad", !IccsMove.TryParse("j0a0", out _) && !IccsMove.TryParse("a0a0", out _) && !IccsMove.TryParse("a10a1", out _) && !IccsMove.TryParse("炮二平五", out _));
    var og = new GameManager();
    C("ICCS h2e2 is legal from the start", og.TryMove(m.FromX, m.FromY, m.ToX, m.ToY) && og.Board.GetPiece(4, 7)?.Type == PieceType.Cannon);

    // --- PGN parsing ---
    string pgn = "﻿[Title \"測\\\"試\"]\n[Difficulty \"3\"]\n[FEN \"3k5/8R/9/9/9/6R2/9/9/9/5K3 w\"]\n[MoveLimit \"5\"]\n[Expect \"x\"]\n\n{c} 1. g4e4! $1 (1. g4g5 (1. g4g3) {v}) ; line\n *\n";
    var pz = EndgamePgn.Parse(pgn, "0042-測試.pgn", PgnOrigin.User, "資料夾");
    C("PGN: tags, escaped quote, id, folder category", pz.Id == "0042" && pz.Title == "測\"試" && pz.Difficulty == 3 && pz.MoveLimit == 5 && pz.Category == "資料夾" && pz.Origin == PgnOrigin.User && pz.Tags["expect"] == "x");
    C("PGN: main line only (comments, NAG, suffix, nested variations, ; skipped)", pz.Solution.Count == 1 && pz.Solution[0].ToString() == "g4e4");
    var pz2 = EndgamePgn.Parse("[Difficulty \"1\"]\n[Category \"標籤\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]\n", "0001-名字.pgn", PgnOrigin.BuiltIn, "資料夾");
    C("PGN: Category tag beats folder; Title falls back to file name; empty solution", pz2.Category == "標籤" && pz2.Title == "名字" && pz2.Solution.Count == 0 && pz2.Goal == "");
    C("PGN bad: file name", Throws(() => EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]", "1-x.pgn", PgnOrigin.BuiltIn)));
    C("PGN bad: no FEN", Throws(() => EndgamePgn.Parse("[Difficulty \"1\"]", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("PGN bad: difficulty 6", Throws(() => EndgamePgn.Parse("[Difficulty \"6\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("PGN bad: Chinese notation move", Throws(() => EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]\n1. 炮二平五", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("PGN bad: unclosed variation", Throws(() => EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]\n1. d0e0 (1. d0d1", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("PGN bad: unplayable position", Throws(() => EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"4k4/9/9/9/9/9/9/9/9/4K4 w\"]", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("solution check: illegal move reported", EndgamePgn.CheckSolution(pz2 with { Solution = new List<IccsMove> { IccsMove.Parse("f0f2") } }) != null);
    C("solution check: wrong side reported", EndgamePgn.CheckSolution(pz2 with { Solution = new List<IccsMove> { IccsMove.Parse("d9e9") } }) != null);
    C("solution check: legal", EndgamePgn.CheckSolution(pz2 with { Solution = new List<IccsMove> { IccsMove.Parse("f0f1"), IccsMove.Parse("d9e9") } }) == null);

    // --- Loader: temp folders, bad files skipped, categories, user folder created ---
    string tmp = Path.Combine(Path.GetTempPath(), "endgame-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(tmp, "b", "分類甲"));
    File.WriteAllText(Path.Combine(tmp, "b", "0002-根.pgn"), "[Difficulty \"1\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]");
    File.WriteAllText(Path.Combine(tmp, "b", "分類甲", "0010-乙.pgn"), "[Difficulty \"2\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]\n1. f0f1");
    File.WriteAllText(Path.Combine(tmp, "b", "分類甲", "0003-甲.pgn"), "[Difficulty \"2\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]\n1. f0f2");
    File.WriteAllText(Path.Combine(tmp, "b", "分類甲", "0004-壞.pgn"), "[Difficulty \"2\"]\n[FEN \"garbage\"]");
    File.WriteAllText(Path.Combine(tmp, "b", "分類甲", "readme.pgn"), "[Difficulty \"2\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]");
    File.WriteAllText(Path.Combine(tmp, "b", "分類甲", "0005-非棋譜.txt"), "x");
    var warnings = new List<string>();
    string user = Path.Combine(tmp, "u", "Endgames");
    var all = EndgameLoader.LoadAll(Path.Combine(tmp, "b"), user, warnings);
    C("loader: 3 good files, sorted (category, file name)", string.Join(",", all.Select(p => p.FileName)) == "0002-根.pgn,0003-甲.pgn,0010-乙.pgn");
    C("loader: folder categories", all[0].Category == "" && all[1].Category == "分類甲" && all.All(p => p.Origin == PgnOrigin.BuiltIn));
    C("loader: illegal solution dropped, puzzle kept", all[1].Solution.Count == 0 && all[2].Solution.Count == 1);
    C("loader: 3 warnings (bad FEN, bad name, dropped solution): " + warnings.Count, warnings.Count == 3);
    C("loader: user folder created", Directory.Exists(user));
    C("loader: missing built-in folder -> empty, no throw", EndgameLoader.LoadFolder(Path.Combine(tmp, "none"), PgnOrigin.BuiltIn).Count == 0);
    File.WriteAllText(Path.Combine(user, "0001-我的.pgn"), "[Difficulty \"5\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 w\"]");
    all = EndgameLoader.LoadAll(Path.Combine(tmp, "b"), user);
    C("loader: user puzzles after built-in", all.Count == 4 && all[3].Origin == PgnOrigin.User && all[3].Title == "我的");
    Directory.Delete(tmp, true);

    // --- GameManager.StartEndgame: Black to move ---
    var g = new GameManager(); var turns = new List<PlayerSide>(); g.TurnChanged += t => turns.Add(t);
    var black = EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/9/9/9/9/9/9/9/9/5K3 b\"]", "0001-黑先.pgn", PgnOrigin.BuiltIn);
    g.StartEndgame(black);
    C("start: black to move = Player1, puzzle kept", g.CurrentTurn == PlayerSide.Player1 && g.CurrentEndgame == black && turns.All(t => t == PlayerSide.Player1));  // already Player1: no change raised
    C("start: Player1 plays black, Player2 red", g.ColorOf(PlayerSide.Player1) == PieceColor.Black && g.ColorOf(PlayerSide.Player2) == PieceColor.Red);
    C("start: Player1's (black's) step clock running, Player2's not", g.Player1.Timer.State == TimerState.Active && g.Player2.Timer.State != TimerState.Active);
    C("start: red cannot move first", !g.TryMove(5, 9, 5, 8));
    C("start: black can, then Player2 (red) to move", g.TryMove(3, 0, 4, 0) && g.CurrentTurn == PlayerSide.Player2);
    g.ResetBoardToDefault();
    C("reset clears puzzle, red to move", g.CurrentEndgame == null && g.CurrentTurn == PlayerSide.Player1);
    var chk = EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"4k4/9/9/9/4R4/9/9/9/9/3K5 b\"]", "0001-被將.pgn", PgnOrigin.BuiltIn);
    g.StartEndgame(chk);
    C("start: side to move already in check -> IsInCheck", g.IsInCheck && g.CurrentTurn == PlayerSide.Player1 && g.ColorOf(g.CurrentTurn) == PieceColor.Black);
    g.LoadCustomBoard(new List<PieceInfo>(PieceConstants.InitialClassicPieces.Select(p => p.Clone())));
    C("LoadCustomBoard default: red first, puzzle cleared, not in check", g.CurrentTurn == PlayerSide.Player1 && g.CurrentEndgame == null && !g.IsInCheck);

    // --- Black-first position: geometry is keyed by colour, not by player number ---
    var geo = new GameManager();
    geo.LoadCustomBoard(XiangqiFen.Parse("3k5/4a4/9/4p4/2b6/9/2p3P2/9/9/5K3 b").Pieces, PieceColor.Black);
    string Moves(int x, int y) => string.Join(" ", geo.Board.GetPiece(x, y).GetLegalMoves(geo.Board).OrderBy(m => m.x).ThenBy(m => m.y).Select(m => $"{m.x}{m.y}"));
    C("geometry: black pieces are Player1's, Player1 to move", geo.CurrentTurn == PlayerSide.Player1 && geo.Board.GetPiece(4, 3).Side == PlayerSide.Player1 && geo.Board.GetPiece(6, 6).Side == PlayerSide.Player2);
    C("geometry: Player1's black soldier before the river goes down only", Moves(4, 3) == "44");
    C("geometry: Player1's black soldier across the river: down and sideways", Moves(2, 6) == "16 27 36");
    C("geometry: Player1's black elephant stays on its (top) half", Moves(2, 4) == "02 42");
    C("geometry: Player1's black advisor stays in the top palace", Moves(4, 1) == "32 50 52");
    C("geometry: Player1's black general stays in the top palace", Moves(3, 0) == "31 40");
    C("geometry: Player2's red soldier goes up", Moves(6, 6) == "65");
    C("geometry: in-palace / river checks by colour", geo.Board.IsInPalace(PieceColor.Black, 4, 1) && !geo.Board.IsInPalace(PieceColor.Black, 4, 8) && geo.Board.IsPassRiver(PieceColor.Black, 6) && !geo.Board.IsPassRiver(PieceColor.Red, 6));

    // --- Regression suite: every built-in sample, solution played through GameManager ---
    var sw = new List<string>();
    var samples = EndgameLoader.LoadFolder(Path.Combine(Repo, "Assets", "Endgames"), PgnOrigin.BuiltIn, warnings: sw).Where(p => p.Category == "絕殺測試").ToList();  // other categories: EndgameMateTests
    C($"samples: {samples.Count} loaded, no warnings ({string.Join(" | ", sw)})", samples.Count == Samples.Count && sw.Count == 0);
    foreach (var s in samples) {
      bool known = Samples.TryGetValue(s.FileName, out var exp);
      C($"sample {s.FileName}: has expectation, category 絕殺測試, solution", known && s.Category == "絕殺測試" && s.Solution.Count > 0);
      if (!known) continue;
      var game = new GameManager(); var seen = new List<TacticalEventType>();
      game.TacticalEvents += e => seen.AddRange(e.Select(x => x.Type));
      game.StartEndgame(s);
      bool allLegal = game.CurrentTurn == PlayerSide.Player1 && game.ColorOf(PlayerSide.Player1) == s.FirstColor;
      foreach (var mv in s.Solution) allLegal &= game.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY);
      bool eventsOk = exp.Events.All(seen.Contains);
      bool resultOk = exp.Reason == null ? !game.IsGameOver : game.IsGameOver && game.Result.Reason == exp.Reason && game.Winner == exp.Winner;
      C($"sample {s.Title}: legal={allLegal} events=[{string.Join(",", seen)}] result={(game.IsGameOver ? game.Result.Reason + "/" + game.Winner : "ongoing")}", allLegal && eventsOk && resultOk);
    }
    f += F;
  }
}
