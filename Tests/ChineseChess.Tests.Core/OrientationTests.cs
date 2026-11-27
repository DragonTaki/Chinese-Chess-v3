using Chinese_Chess_v3.Game.Application.Session;
using System;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.Boards;
// Board orientation (Game/Application/Boards/BoardPerspective.cs, pure): 己方 (LocalSide) at the bottom;
// the Full board is rotated 180 degrees when 己方 plays black, half boards never.
static class OrientationTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }

  public static void Run(ref int f) {
    C("orientation: Full + black flipped, Full + red not", BoardPerspective.IsFlipped(BoardType.Full, PieceColor.Black) && !BoardPerspective.IsFlipped(BoardType.Full, PieceColor.Red));
    C("orientation: half boards never flipped", !BoardPerspective.IsFlipped(BoardType.HalfCenter, PieceColor.Black) && !BoardPerspective.IsFlipped(BoardType.HalfCross, PieceColor.Black));
    C("orientation: map unflipped is identity", BoardPerspective.Map(3, 7, 9, 10, false) == (3, 7));
    C("orientation: map flipped rotates 180 (red general e0 -> top centre, corners swap)", BoardPerspective.Map(4, 9, 9, 10, true) == (4, 0) && BoardPerspective.Map(0, 0, 9, 10, true) == (8, 9) && BoardPerspective.Map(8, 9, 9, 10, true) == (0, 0));
    bool involution = true;
    for (int x = 0; x < 9; x++) for (int y = 0; y < 10; y++) {
      var (vx, vy) = BoardPerspective.Map(x, y, 9, 10, true);
      if (BoardPerspective.Map(vx, vy, 9, 10, true) != (x, y)) involution = false;
    }
    C("orientation: flip is its own inverse on every square (draw and click agree)", involution);
    C("orientation: float map matches int map", BoardPerspective.Map(2f, 3f, 9, 10, true) == (6f, 6f));

    var g = new GameManager(new Rules());
    C("orientation: new game (red 己方) not flipped", !BoardPerspective.IsFlipped(g));
    var opRed = OpeningPgn.Parse("[PlayerSide \"1\"]\n1. h2e2 h9g7 *", "0001-紅.pgn", PgnOrigin.User, "夾");
    var opBlack = OpeningPgn.Parse("[PlayerSide \"2\"]\n1. h2e2 h9g7 2. h0g2 *", "0002-黑.pgn", PgnOrigin.User, "夾");
    g.StartOpening(opRed);
    C("orientation: opening as 先手 not flipped", !BoardPerspective.IsFlipped(g));
    g.StartOpening(opBlack);
    C("orientation: opening as 後手 after 先手 flips", BoardPerspective.IsFlipped(g));
    g.Restart();
    C("orientation: restart keeps it flipped", BoardPerspective.IsFlipped(g));
    g.StartOpening(opRed);
    C("orientation: back to 先手 unflips", !BoardPerspective.IsFlipped(g));
    var blackPz = EndgamePgn.Parse("[Difficulty \"1\"]\n[FEN \"3k5/R8/9/9/9/9/9/9/9/4K3R b\"]\n", "0007-黑先.pgn", PgnOrigin.User, "夾");
    g.StartEndgame(blackPz);
    C("orientation: black-to-move endgame flipped (solver plays black)", BoardPerspective.IsFlipped(g));
    var cust = XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R w").Pieces;
    g.LoadCustomBoard(cust, PieceColor.Red, BoardType.Full, PlayerSide.Player2);
    C("orientation: custom board, 己方 Player2 (black) flipped", BoardPerspective.IsFlipped(g));
    g.LoadCustomBoard(cust, PieceColor.Black, BoardType.Full, PlayerSide.Player2);
    C("orientation: custom board, black first, 己方 Player2 (red) not flipped", !BoardPerspective.IsFlipped(g));
    g.StartHalfCenter(true, HalfCenterDealer.Create(3));
    C("orientation: half board not flipped", !BoardPerspective.IsFlipped(g));
    f += F;
  }
}
