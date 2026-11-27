using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// Openings (docs/OPENINGS.md): OpeningPgn tags, OpeningLoader, GameManager.StartOpening, and every
// built-in sample in Assets/Openings played through GameManager.
static class OpeningTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static bool Throws(Action a) { try { a(); return false; } catch (FormatException) { return true; } }
  static readonly string Repo = TestPaths.Repository;

  // Built-in samples: "folder/file name" -> (ECCO code, number of moves, practised side). Folder = category = the practised system.
  static readonly Dictionary<string, (string Ecco, int Moves, PlayerSide Side)> Samples = new() {
    ["屏風馬/0001-中炮對屏風馬.pgn"] = ("C30", 9, PlayerSide.Player2),
    ["中炮/0001-中炮對反宮馬.pgn"] = ("B31", 8, PlayerSide.Player1),
    ["反宮馬/0001-中炮對反宮馬.pgn"] = ("B31", 7, PlayerSide.Player2),
    ["中炮/0002-順炮直車對橫車.pgn"] = ("D24", 8, PlayerSide.Player1),
    ["順炮/0001-順炮直車對橫車.pgn"] = ("D24", 7, PlayerSide.Player2),
    ["中炮/0003-中炮對列炮.pgn"] = ("D50", 8, PlayerSide.Player1),
    ["列炮/0001-中炮對列炮.pgn"] = ("D50", 7, PlayerSide.Player2),
    ["仙人指路/0001-仙人指路對卒底炮.pgn"] = ("E12", 8, PlayerSide.Player1),
    ["卒底炮/0001-仙人指路對卒底炮.pgn"] = ("E12", 7, PlayerSide.Player2),
    ["飛相局/0001-飛相局.pgn"] = ("A31", 8, PlayerSide.Player1),
    ["起馬局/0001-起馬局.pgn"] = ("A45", 8, PlayerSide.Player1),
    ["過宮炮局/0001-過宮炮局.pgn"] = ("A61", 8, PlayerSide.Player1),
  };

  public static void Run(ref int f) {
    // --- Parsing: no FEN = start position; optional tags ---
    var o = OpeningPgn.Parse("[Ecco \"c30\"]\n1. h2e2 h9g7 *", "0001-測.pgn", PgnOrigin.User, "夾");
    C("opening: no FEN -> start position, red to move", o.Fen == XiangqiFen.StartPosition && o.FirstColor == PieceColor.Red);
    C("opening: title from file, folder category, ECCO upper-cased, no difficulty", o.Title == "測" && o.Category == "夾" && o.Ecco == "C30" && o.Difficulty == null && o.Moves.Count == 2);
    C("opening: side to move after the line", o.SideToMoveAfterMoves == PlayerSide.Player1 && (o with { Moves = o.Moves.Take(1).ToList() }).SideToMoveAfterMoves == PlayerSide.Player2);
    var of = OpeningPgn.Parse("[FEN \"rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C2C4/9/RNBAKABNR b\"]\n[Difficulty \"2\"]", "0002-黑先.pgn", PgnOrigin.BuiltIn);
    C("opening: FEN allowed, black to move (Player1), no line", of.FirstColor == PieceColor.Black && of.SideToMoveAfterMoves == PlayerSide.Player1 && of.Moves.Count == 0 && of.Difficulty == 2);
    C("opening bad: neither line nor FEN", Throws(() => OpeningPgn.Parse("[Title \"x\"]", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("opening bad: ECCO", Throws(() => OpeningPgn.Parse("[ECCO \"F10\"]\n1. h2e2", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("opening bad: difficulty", Throws(() => OpeningPgn.Parse("[Difficulty \"0\"]\n1. h2e2", "0001-x.pgn", PgnOrigin.BuiltIn)));
    C("opening bad: file name", Throws(() => OpeningPgn.Parse("1. h2e2", "x.pgn", PgnOrigin.BuiltIn)));

    // --- Loader: an illegal line skips the file (unlike endgames, which drop the solution) ---
    string tmp = Path.Combine(Path.GetTempPath(), "opening-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.Combine(tmp, "b", "類"));
    File.WriteAllText(Path.Combine(tmp, "b", "類", "0001-好.pgn"), "1. h2e2 h9g7");
    File.WriteAllText(Path.Combine(tmp, "b", "類", "0002-壞.pgn"), "1. h2e2 h2e2");
    File.WriteAllText(Path.Combine(tmp, "b", "0003-根.pgn"), "1. c3c4");
    var w = new List<string>();
    string user = Path.Combine(tmp, "u", "Openings");
    var all = OpeningLoader.LoadAll(Path.Combine(tmp, "b"), user, w);
    C("opening loader: illegal line skipped, sorted, categories", string.Join(",", all.Select(x => x.FileName)) == "0003-根.pgn,0001-好.pgn" && all[1].Category == "類" && w.Count == 1);
    C("opening loader: user folder created", Directory.Exists(user));
    Directory.Delete(tmp, true);

    // --- GameManager.StartOpening ---
    var g = new GameManager(); var recorded = new List<MoveRecord>(); g.MoveRecorded += r => recorded.Add(r);
    int played = g.StartOpening(o);
    C("start opening: line played into Moves, red to move, opening kept", played == 2 && g.Moves.Count == 2 && recorded.Count == 2 && g.CurrentTurn == PlayerSide.Player1 && g.CurrentOpening == o && g.CurrentEndgame == null);
    C("start opening: clocks restarted, red's step running", g.Player1.Timer.State == TimerState.Active && g.Player2.Timer.State != TimerState.Active && g.Player1.Timer.CurrentTotalTime == TimeSpan.Zero);
    C("start opening: player continues", g.TryMove(1, 7, 4, 7) == false && g.TryMove(7, 9, 6, 7) && g.Moves.Count == 3);
    g.StartOpening(of);
    C("start opening from FEN: black (Player1) to move, no moves", g.CurrentTurn == PlayerSide.Player1 && g.ColorOf(PlayerSide.Player1) == PieceColor.Black && g.Moves.Count == 0 && g.CurrentOpening == of);
    g.ResetBoardToDefault();
    C("reset clears the opening", g.CurrentOpening == null);

    // --- Every built-in sample: loads without warnings, plays through GameManager, Chinese notation matches the comments ---
    var sw = new List<string>();
    var samples = OpeningLoader.LoadFolder(Path.Combine(Repo, "Assets", "Openings"), PgnOrigin.BuiltIn, warnings: sw).Where(x => Samples.ContainsKey($"{x.Category}/{x.FileName}")).ToList(); // the rest of the catalog: OpeningCatalogTests
    C($"opening samples: {samples.Count} loaded, no warnings ({string.Join(" | ", sw)})", samples.Count == Samples.Count && sw.Count == 0);
    foreach (var s in samples) {
      bool known = Samples.TryGetValue($"{s.Category}/{s.FileName}", out var exp);
      C($"opening sample {s.Category}/{s.FileName}: expected ECCO/length, [PlayerSide] tag present and = side to move next, start position, description", known && s.Tags.ContainsKey("PlayerSide") && s.PlayerSide == exp.Side && s.PlayerSide == s.SideToMoveAfterMoves && s.Ecco == exp.Ecco && s.Moves.Count == exp.Moves && s.Fen == XiangqiFen.StartPosition && !string.IsNullOrEmpty(s.Description) && s.Difficulty == null);
      var game = new GameManager();
      int n = game.StartOpening(s);
      var comments = Regex.Matches(File.ReadAllText(s.FilePath), @"\{([^}]*)\}").Select(m => m.Groups[1].Value).ToList();
      var notation = game.Moves.Select(m => m.Notation).ToList();
      bool notationOk = comments.Count == notation.Count && comments.Zip(notation).All(p => Same(p.First, p.Second));
      C($"opening sample {s.Title}: {n}/{s.Moves.Count} played, {game.CurrentTurn} to move, not over, notation [{string.Join(" ", notation)}]",
        n == s.Moves.Count && game.Moves.Count == n && game.CurrentTurn == s.SideToMoveAfterMoves && !game.IsGameOver && notationOk);
    }
    // Practised side: every folder's samples are one side only (folder = the practised system).
    C("opening samples: all [PlayerSide] tags are 1 or 2", samples.All(s => s.Tags.TryGetValue("PlayerSide", out var v) && (v == "1" || v == "2")));
    f += F;
  }

  // The comments use one glyph per piece kind (車/馬/炮); the notation uses the red/black forms.
  static bool Same(string a, string b) => Norm(a) == Norm(b);
  static string Norm(string s) => s.Replace("俥", "車").Replace("傌", "馬").Replace("砲", "炮").Replace("包", "炮").Replace("帥", "將").Replace("仕", "士").Replace("相", "象").Replace("兵", "卒")
    .Replace("１", "1").Replace("２", "2").Replace("３", "3").Replace("４", "4").Replace("５", "5").Replace("６", "6").Replace("７", "7").Replace("８", "8").Replace("９", "9");
}
