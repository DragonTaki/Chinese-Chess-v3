using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;

// Brute-force forced-mate search on Core's own move generator (Board / Piece.GetLegalMoves).
// Win = checkmate only (the defender is in check and has no legal move); stalemate does not count.
static class MateSolver {
  public record Result(int MateIn, List<IccsMove> FirstMoves, List<IccsMove> Line, List<int> Alternatives);

  static Board Build(List<PieceInfo> ps) { var b = new Board(); b.Initialize(ps.Select(p => p.Clone()).ToList()); return b; }
  static PlayerSide Other(PlayerSide s) => s == PlayerSide.Player1 ? PlayerSide.Player2 : PlayerSide.Player1;

  static List<IccsMove> Moves(Board b, PlayerSide side, bool checksOnly, List<PieceInfo> ps) {
    var res = new List<IccsMove>();
    foreach (var p in b.GetAllPieces().Where(p => p.Side == side).ToList())
      foreach (var (x, y) in p.GetLegalMoves(b)) res.Add(new IccsMove(p.X, p.Y, x, y));
    if (checksOnly) res = res.Where(m => IsCheck(Apply(ps, m), Other(side))).ToList();
    return res;
  }
  static List<PieceInfo> Apply(List<PieceInfo> ps, IccsMove m) {
    var r = new List<PieceInfo>(ps.Count);
    foreach (var p in ps) {
      if (p.X == m.ToX && p.Y == m.ToY) continue;
      var c = p.Clone(); if (p.X == m.FromX && p.Y == m.FromY) { c.X = m.ToX; c.Y = m.ToY; }
      r.Add(c);
    }
    return r;
  }
  static bool IsCheck(List<PieceInfo> ps, PlayerSide defender) => Build(ps).IsSideInCheck(defender);
  public static bool IsMate(List<PieceInfo> ps, PlayerSide defender) { var b = Build(ps); return b.IsSideInCheck(defender) && !b.HasAnyLegalMove(defender); }

  // Attacker to move: first moves that force mate within n attacker moves.
  static List<IccsMove> Wins(List<PieceInfo> ps, PlayerSide att, int n) {
    var b = Build(ps); var list = new List<IccsMove>();
    foreach (var m in Moves(b, att, n == 1, ps)) {
      var np = Apply(ps, m);
      var def = Other(att); var db = Build(np);
      bool inCheck = db.IsSideInCheck(def);
      if (!db.HasAnyLegalMove(def)) { if (inCheck) list.Add(m); continue; }
      if (n == 1) continue;
      bool all = true;
      foreach (var r in Moves(db, def, false, np)) {
        if (Wins(Apply(np, r), att, n - 1).Count == 0) { all = false; break; }
      }
      if (all) list.Add(m);
    }
    return list;
  }

  // Number of legal first moves of Player1 that give check (the "false leads" of a puzzle).
  public static int RootChecks(string fen) {
    var (ps, _) = XiangqiFen.Parse(fen); var b = Build(ps);
    return Moves(b, PlayerSide.Player1, true, ps).Count;
  }

  // Checks a solution line (attacker, defender, attacker, ...) from fen: legal, forced, the shortest mate and
  // ending in checkmate. Returns null when fine, else the reason; firstAlternatives = number of mating first moves.
  public static string Verify(string fen, IReadOnlyList<IccsMove> line, out int firstAlternatives) {
    firstAlternatives = 0;
    var (cur, _) = XiangqiFen.Parse(fen);
    if (line.Count % 2 == 0) return "solution must end on the attacker's move";
    int n = (line.Count + 1) / 2;
    for (int k = 1; k < n; k++) if (Wins(cur, PlayerSide.Player1, k).Count > 0) return $"a mate in {k} exists (claimed {n})";
    for (int i = 0; i < line.Count; i++) {
      var side = i % 2 == 0 ? PlayerSide.Player1 : PlayerSide.Player2;
      var b = Build(cur); var p = b.GetPiece(line[i].FromX, line[i].FromY);
      if (p == null || p.Side != side || !p.CanMoveTo(b, line[i].ToX, line[i].ToY)) return $"move {i + 1} ({line[i]}) is illegal";
      if (side == PlayerSide.Player1) {
        var w = Wins(cur, side, n - i / 2);
        if (i == 0) firstAlternatives = w.Count;
        if (!w.Any(m => m.ToString() == line[i].ToString())) return $"move {i + 1} ({line[i]}) does not force mate in {n - i / 2}";
      }
      cur = Apply(cur, line[i]);
    }
    return IsMate(cur, PlayerSide.Player2) ? null : "the final position is not checkmate";
  }

  public static Result Solve(string fen, int maxN) {
    var (pieces, _) = XiangqiFen.Parse(fen);
    var att = PlayerSide.Player1;
    for (int n = 1; n <= maxN; n++) {
      var w = Wins(pieces, att, n);
      if (w.Count == 0) continue;
      var line = new List<IccsMove>(); var alts = new List<int>();
      var cur = pieces; int rem = n;
      while (true) {
        var ws = Wins(cur, att, rem); ws.Sort((a, c) => string.CompareOrdinal(a.ToString(), c.ToString()));
        alts.Add(ws.Count); var m = ws[0]; line.Add(m);
        cur = Apply(cur, m);
        if (IsMate(cur, Other(att))) break;
        // Most resistant defence: the reply that needs the most further moves.
        var db = Build(cur); IccsMove best = default; int bestN = -1;
        foreach (var r in Moves(db, Other(att), false, cur).OrderBy(x => x.ToString(), StringComparer.Ordinal)) {
          var after = Apply(cur, r); int k = 1;
          while (k < rem && Wins(after, att, k).Count == 0) k++;
          if (k > bestN) { bestN = k; best = r; }
        }
        line.Add(best); cur = Apply(cur, best); rem--;
      }
      return new Result(n, w, line, alts);
    }
    return null;
  }

  public static void Tool(string file, int maxN) {
    foreach (var l in System.IO.File.ReadAllLines(file)) {
      var parts = l.Split('\t'); if (parts.Length < 2) continue;
      string err = null;
      try { var (ps, _) = XiangqiFen.Parse(parts[1]); err = XiangqiFen.ValidatePosition(ps); } catch (Exception e) { err = "parse: " + e.Message; }
      if (err != null) { Console.WriteLine($"{parts[0]}\tINVALID\t{err}"); continue; }
      var r = Solve(parts[1], maxN);
      Console.WriteLine(r == null ? $"{parts[0]}\tNOMATE<={maxN}" :
        $"{parts[0]}\tMATE{r.MateIn}\tchecks={RootChecks(parts[1])}\tfirst={string.Join(",", r.FirstMoves)}\tline={string.Join(" ", r.Line)}\talts={string.Join(",", r.Alternatives)}");
    }
  }
}
