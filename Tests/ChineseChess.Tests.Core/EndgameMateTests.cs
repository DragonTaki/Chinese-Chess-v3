using System;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Pgn;
using System.Collections.Generic;

// Every built-in 絕殺 puzzle must be a forced, shortest mate ending in checkmate, with a unique first move.
static class EndgameMateTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static readonly string Repo = TestPaths.Repository;
  public static void Run(ref int f) {
    var warnings = new List<string>();
    var all = EndgameLoader.LoadFolder(Path.Combine(Repo, "Assets", "Endgames"), PgnOrigin.BuiltIn, warnings: warnings);
    C($"mate set: all built-in files load without warnings ({string.Join(" | ", warnings)})", warnings.Count == 0);
    var mates = all.Where(p => p.Category == "絕殺").ToList();
    C($"mate set: {mates.Count} puzzles in category 絕殺 (at least 40)", mates.Count >= 40);
    C("mate set: ids unique", mates.Select(p => p.Id).Distinct().Count() == mates.Count);
    foreach (var p in mates) {
      string why = p.Solution.Count == 0 ? "no solution" : MateSolver.Verify(p.Fen, p.Solution, out int alts0) ?? (alts0 == 1 ? null : $"{alts0} mating first moves");
      bool meta = p.Difficulty is >= 1 and <= 5 && p.Goal == "紅先勝" && !string.IsNullOrEmpty(p.Source) && !string.IsNullOrEmpty(p.Description) && p.Title.Length <= 6;
      C($"mate {p.FileName}: forced shortest unique mate ({why ?? "ok"}), metadata", why == null && meta);
    }
    f += F;
  }
}
