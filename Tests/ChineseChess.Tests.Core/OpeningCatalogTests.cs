using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
// The whole built-in opening catalog (Assets/Openings, docs/OPENINGS.md): every file loads through the game's loader, every
// line replays legally through GameManager, metadata is complete, names are unique, and each ECCO code equals the code
// vschess's WXF2ECCO gave the line (custom_tools/chinese-chess-openings-gen/ecco-golden.tsv, made by golden.py).
static class OpeningCatalogTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static readonly string Repo = TestPaths.Repository;
  static readonly string Golden = System.IO.Path.Combine(AppContext.BaseDirectory, "Data", "ecco-golden.tsv");

  public static void Run(ref int f) {
    string root = Path.Combine(Repo, "Assets", "Openings");
    var warnings = new List<string>();
    var all = OpeningLoader.LoadFolder(root, PgnOrigin.BuiltIn, warnings: warnings);
    int files = Directory.GetFiles(root, "*.pgn", SearchOption.AllDirectories).Length;
    C($"opening catalog: every file loads ({all.Count}/{files}), no warnings ({string.Join(" | ", warnings)})", all.Count == files && warnings.Count == 0 && files >= 90);

    // Metadata and names
    C("opening catalog: Title/Description/Source/ECCO/[PlayerSide] present on every file",
      all.All(o => !string.IsNullOrWhiteSpace(o.Title) && !string.IsNullOrWhiteSpace(o.Description) && o.Tags.TryGetValue("Source", out var s) && !string.IsNullOrWhiteSpace(s)
                   && !string.IsNullOrEmpty(o.Ecco) && o.Tags.ContainsKey("PlayerSide")));
    C("opening catalog: unique (side, category, title)", all.GroupBy(o => (o.PlayerSide, o.Category, o.Title)).All(g => g.Count() == 1));
    C("opening catalog: unique file names inside a folder", all.GroupBy(o => (o.Category, o.FileName)).All(g => g.Count() == 1));
    C("opening catalog: category = folder name", all.All(o => Path.GetFileName(Path.GetDirectoryName(o.FilePath)) == o.Category));
    C("opening catalog: standard start position, line ends with the practised side to move",
      all.All(o => o.Fen == XiangqiFen.StartPosition && o.Moves.Count >= 7 && o.Moves.Count <= 16 && o.PlayerSide == o.SideToMoveAfterMoves));
    C("opening catalog: both sides are practised", all.Any(o => o.PlayerSide == PlayerSide.Player1) && all.Any(o => o.PlayerSide == PlayerSide.Player2));

    // Replay every line through GameManager, compare the game's notation with the file comments
    int bad = 0; var detail = new List<string>();
    foreach (var o in all) {
      var game = new GameManager();
      int n = game.StartOpening(o);
      var comments = Regex.Matches(File.ReadAllText(o.FilePath), @"\{([^}]*)\}").Select(m => m.Groups[1].Value).ToList();
      var notation = game.Moves.Select(m => m.Notation).ToList();
      bool ok = n == o.Moves.Count && game.Moves.Count == n && game.CurrentTurn == o.SideToMoveAfterMoves && !game.IsGameOver
                && comments.Count == notation.Count && comments.Zip(notation).All(p => Norm(p.First) == Norm(p.Second));
      if (!ok) { bad++; detail.Add($"{o.Category}/{o.FileName}"); }
    }
    C($"opening catalog: all lines replay legally, game notation = file comments ({bad} bad: {string.Join(", ", detail)})", bad == 0);

    // ECCO: family letter vs first move, and the vschess golden (code and length)
    C("opening catalog: ECCO format and family letter fit the first move (B/C/D = central cannon, E = 仙人指路/對兵, A = the rest)",
      all.All(o => Regex.IsMatch(o.Ecco, "^[A-E][0-9]{2}$") && FamilyOk(o)));
    var golden = File.ReadAllLines(Golden).Select(l => l.Split('\t')).ToDictionary(p => p[0], p => (Ecco: p[1], Plies: int.Parse(p[2])));
    var loadedKeys = all.Select(o => $"{o.Category}/{o.FileName}").ToHashSet();
    C($"opening catalog: golden table lists exactly the built-in files ({golden.Count}/{loadedKeys.Count})", golden.Keys.ToHashSet().SetEquals(loadedKeys));
    var wrong = all.Where(o => !golden.TryGetValue($"{o.Category}/{o.FileName}", out var g) || g.Ecco != o.Ecco || g.Plies != o.Moves.Count).Select(o => $"{o.Category}/{o.FileName}").ToList();
    C($"opening catalog: every ECCO code and length equals the vschess classification ({string.Join(", ", wrong)})", wrong.Count == 0);

    // Coverage: every ECCO group (A0..A6, B0..B5, C0..C9, D0..D5, E0..E4) has at least one line, for both sides
    var groups = new[] { "A0", "A1", "A2", "A3", "A4", "A5", "A6", "B0", "B1", "B2", "B3", "B4", "B5", "C0", "C1", "C2", "C3", "C4", "C5", "C6", "C7", "C8", "C9", "D0", "D1", "D2", "D3", "D4", "D5", "E0", "E1", "E2", "E3", "E4" };
    var missing = groups.Where(g => !all.Any(o => o.Ecco.StartsWith(g))).ToList();
    C($"opening catalog: every ECCO group has a line (missing: {string.Join(" ", missing)})", missing.Count == 0);
    var oneSide = all.GroupBy(o => o.Ecco).Where(g => g.Select(o => o.PlayerSide).Distinct().Count() < 2).Select(g => g.Key).ToList();
    C($"opening catalog: every ECCO code has a 先手 and a 後手 version ({string.Join(" ", oneSide)})", oneSide.Count == 0);

    // The two codes that were wrong in the first samples
    var e12 = all.Where(o => o.Title == "仙人指路對卒底炮").ToList();
    C("opening fix: 仙人指路對卒底炮 is E12 in both the 先手 and the 後手 file", e12.Count == 2 && e12.All(o => o.Ecco == "E12") && e12.Select(o => o.PlayerSide).Distinct().Count() == 2);
    var fx = all.Where(o => o.Category == "飛相局" && o.FileName.StartsWith("0001-")).ToList();
    C("opening fix: 飛相局 0001 is A31", fx.Count == 1 && fx[0].Ecco == "A31");
    f += F;
  }

  // Family letter by the first ply: central cannon (炮二平五 h2e2 / 炮八平五 b2e2) -> B, C or D; 兵三/七進一 -> E; anything else -> A.
  static bool FamilyOk(OpeningLine o) {
    string first = o.Moves[0].ToString();
    bool central = first == "h2e2" || first == "b2e2";
    bool pawn = first == "g3g4" || first == "c3c4";
    char fam = o.Ecco[0];
    return fam == 'E' ? pawn : (fam == 'B' || fam == 'C' || fam == 'D') ? central : !central && !pawn;
  }

  static string Norm(string s) => s.Replace("俥", "車").Replace("傌", "馬").Replace("砲", "炮").Replace("包", "炮").Replace("帥", "將").Replace("仕", "士").Replace("相", "象").Replace("兵", "卒")
    .Replace("１", "1").Replace("２", "2").Replace("３", "3").Replace("４", "4").Replace("５", "5").Replace("６", "6").Replace("７", "7").Replace("８", "8").Replace("９", "9");
}
