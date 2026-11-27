using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;

// Offline helper: starting from a source diagram in which Black is already checkmated, builds puzzles that
// end in exactly that diagram by un-playing 1 (mate in 1), 3 (mate in 2) or 5 (mate in 3) plies. Every
// candidate is then re-solved with MateSolver, so only forced, shortest mates ending in the diagram remain.
static class RetroTool {
  static PlayerSide R = PlayerSide.Player1, B = PlayerSide.Player2;
  static Board Build(List<PieceInfo> ps) { var b = new Board(); b.Initialize(ps.Select(p => p.Clone()).ToList()); return b; }
  static string Placement(List<PieceInfo> ps) => XiangqiFen.Format(ps, PieceColor.Red).Split(' ')[0];
  static string Fen(List<PieceInfo> ps) => Placement(ps) + " w";

  // All positions that arise by un-playing one move of `side` (no un-capture).
  static IEnumerable<(List<PieceInfo> pos, IccsMove mv)> Unmove(List<PieceInfo> ps, PlayerSide side) {
    foreach (var p in ps.Where(p => p.Side == side && p.Type != PieceType.General).ToList()) {
      for (int x = 0; x < 9; x++) for (int y = 0; y < 10; y++) {
        if (ps.Any(q => q.X == x && q.Y == y)) continue;
        var np = ps.Select(q => q.Clone()).ToList();
        var m = np.First(q => q.X == p.X && q.Y == p.Y); m.X = x; m.Y = y;
        var b = Build(np); var piece = b.GetPiece(x, y);
        if (piece.CanMoveTo(b, p.X, p.Y)) yield return (np, new IccsMove(x, y, p.X, p.Y));
      }
    }
  }
  static bool Ok(List<PieceInfo> ps) { try { return XiangqiFen.ValidatePosition(ps) == null; } catch { return false; } }

  static IEnumerable<(List<PieceInfo> pos, List<IccsMove> line)> Pair(List<PieceInfo> y) {
    foreach (var (y1, bm) in Unmove(y, B)) {
      var b1 = Build(y1);
      if (!b1.IsSideInCheck(B) || b1.IsSideInCheck(R)) continue;
      if (b1.GetAllPieces().Where(q => q.Side == B).Sum(q => q.GetLegalMoves(b1).Count) != 1) continue;  // keep the defence nearly forced
      foreach (var (y0, am) in Unmove(y1, R)) if (Ok(y0)) yield return (y0, new List<IccsMove> { am, bm });
    }
  }

  public static void Tool(string file, int cap) {
    foreach (var l in System.IO.File.ReadAllLines(file)) {
      var parts = l.Split('\t'); string id = parts[0];
      var (f, _) = XiangqiFen.Parse(parts[1]);
      if (!MateSolver.IsMate(f, B)) { Console.WriteLine($"{id}\tNOTFINAL"); continue; }
      var rng = new Random(777);
      
      var level = new List<(List<PieceInfo> pos, List<IccsMove> line)>();
      foreach (var (p, m) in Unmove(f, R)) if (Ok(p)) level.Add((p, new List<IccsMove> { m }));
      for (int k = 1; k <= 3; k++) {
        if (k > 1) {
          var pool = new List<(List<PieceInfo> pos, List<IccsMove> line)>();
          foreach (var prev in level.OrderBy(_ => rng.Next()).Take(k == 2 ? 300 : 120))
            foreach (var q in Pair(prev.pos).OrderBy(_ => rng.Next()).Take(k == 2 ? 200 : 60))
              pool.Add((q.pos, q.line.Concat(prev.line).ToList()));
          level = pool.OrderBy(_ => rng.Next()).ToList();
        }
        int found = 0, tried = 0; var seen = new HashSet<string>();
        foreach (var (pos, line) in level) {
          if (found >= cap || tried > (k == 1 ? 600 : k == 2 ? 4000 : 900)) break;
          if (!seen.Add(Fen(pos))) continue; tried++;
          var r = MateSolver.Solve(Fen(pos), k);
          if (Environment.GetEnvironmentVariable("RETRO_DEBUG") != null) Console.Error.WriteLine($"{id} K{k} tried={tried} r={(r == null ? "none" : "M" + r.MateIn + "/f" + r.FirstMoves.Count + (r.FirstMoves.Count == 1 && r.FirstMoves[0].ToString() == line[0].ToString() ? "/ok" : "/diff"))}");
          if (r == null || r.MateIn != k || r.FirstMoves.Count != 1 || r.FirstMoves[0].ToString() != line[0].ToString()) continue;
          if (MateSolver.Verify(Fen(pos), line, out _) != null) continue;  // every step of the intended line must be forcing
          found++;
          Console.WriteLine($"{id}\tK{k}\t{Fen(pos)}\tchecks={MateSolver.RootChecks(Fen(pos))}\tfirst={line[0]}\tline={string.Join(" ", line)}\talts={string.Join(",", r.Alternatives)}");
        }
      }
    }
  }
  static List<PieceInfo> Apply(List<PieceInfo> ps, IccsMove m) {
    var r = new List<PieceInfo>();
    foreach (var p in ps) { if (p.X == m.ToX && p.Y == m.ToY) continue; var c = p.Clone(); if (p.X == m.FromX && p.Y == m.FromY) { c.X = m.ToX; c.Y = m.ToY; } r.Add(c); }
    return r;
  }
}
