using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// ActionResolver used on a bare Board, the way the server's rules host uses it (no GameManager).
static class ResolverTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board FromFen(string fen) {
    var (ps, first) = XiangqiFen.Parse(fen);
    var b = new Board(BoardType.Full, new Rules());
    b.Initialize(PieceColors.AssignOwners(ps, first));
    return b;
  }
  public static void Run(ref int f) {
    var P1 = PlayerSide.Player1; var P2 = PlayerSide.Player2;
    var b = FromFen("rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1");
    C("resolver: 炮二平五 legal for the side to move", ActionResolver.IsLegalMove(b, P1, 7, 7, 4, 7));
    C("resolver: the opponent's piece is not the mover's", !ActionResolver.IsLegalMove(b, P2, 7, 7, 4, 7));
    C("resolver: illegal (diagonal) cannon move rejected", !ActionResolver.IsLegalMove(b, P1, 7, 7, 6, 6));
    C("resolver: empty square rejected", !ActionResolver.IsLegalMove(b, P1, 4, 5, 4, 4));
    var o = ActionResolver.ApplyMove(b, P1, b.GetPiece(7, 7), 4, 7);
    C("resolver: move applied with notation, no capture", b.GetPiece(4, 7)?.Type == PieceType.Cannon && b.GetPiece(7, 7) == null
      && o.Kind == MoveKind.Move && o.Notation == "炮二平五" && o.Captured == null && !o.GivesCheck);
    C("resolver: game goes on", ActionResolver.EvaluateEnd(b, P1, out bool chk) == null && !chk);

    // Facing Generals (王見王): with the two Generals on one open file, no red move that keeps them facing is legal.
    var face = FromFen("4k4/9/9/9/9/9/9/9/R8/4K4 w - - 0 1");
    C("resolver: a move leaving the Generals facing is illegal", !ActionResolver.IsLegalMove(face, P1, 0, 8, 0, 0));
    // Mate: one red chariot holds rank 1, the other mates on rank 0.
    var m = FromFen("4k4/R8/9/9/9/9/9/9/9/3K4R w - - 0 1");
    C("resolver: mating move legal", ActionResolver.IsLegalMove(m, P1, 8, 9, 8, 0));
    var mo = ActionResolver.ApplyMove(m, P1, m.GetPiece(8, 9), 8, 0);
    var end = ActionResolver.EvaluateEnd(m, P1, out bool inCheck);
    C("resolver: checkmate detected", mo.GivesCheck && inCheck && end != null && end.Winner == P1 && end.Reason == GameOverReason.Checkmate);

    // Speed: board from a position + legality + apply + end, per request (what the rules host does).
    var (ps0, first0) = XiangqiFen.Parse("rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1");
    void Once() {
      var bb = new Board(BoardType.Full, new Rules());
      bb.Initialize(PieceColors.AssignOwners(ps0.Select(p => p.Clone()).ToList(), first0));
      if (ActionResolver.IsLegalMove(bb, P1, 7, 7, 4, 7)) { ActionResolver.ApplyMove(bb, P1, bb.GetPiece(7, 7), 4, 7); ActionResolver.EvaluateEnd(bb, P1, out _); }
    }
    for (int i = 0; i < 500; i++) Once();
    var sw = Stopwatch.StartNew(); for (int i = 0; i < 5000; i++) Once();
    double us = sw.Elapsed.TotalMilliseconds * 1000 / 5000;
    Console.WriteLine($"INFO resolver: one validate-and-apply request ≈ {us:F1} µs");
    f += F;
  }
}
