using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
static class HangingTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board B(params PieceInfo[] ps) { var b = new Board(); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, true);
  static string S(List<Piece> l) => string.Join(",", l.Select(p => $"{p.Type}{p.Side}({p.X},{p.Y})"));
  static bool Has(List<Piece> l, Board b, int x, int y) => l.Contains(b.GetPiece(x, y));
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ch = PieceType.Chariot, So = PieceType.Soldier, Ho = PieceType.Horse;

    var b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,0,2,K));
    int hist = b.GetPiece(0,5).History.Count;
    var h = BoardAnalysis.GetHangingPieces(b);
    C("attacked + undefended -> hanging: " + S(h), h.Count == 1 && Has(h,b,0,2));
    C("board intact after analysis", b.GetAllPieces().Count == 4 && b.GetPiece(0,5).Type == Ch && b.GetPiece(0,2).Type == Ho && b.GetPiece(0,5).X == 0 && b.GetPiece(0,5).Y == 5 && b.GetPiece(0,5).History.Count == hist && b.GetGeneral(K) != null);

    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,0,2,K), I(Ch,8,2,K));
    h = BoardAnalysis.GetHangingPieces(b);
    C("attacked + defended -> not hanging: " + S(h), h.Count == 0);

    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,1,2,K));
    h = BoardAnalysis.GetHangingPieces(b);
    C("not attacked -> not hanging: " + S(h), h.Count == 0);

    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,0,2,K), I(Ch,8,4,K), I(Ho,8,8,R));
    h = BoardAnalysis.GetHangingPieces(b);
    C("both sides at once: " + S(h), h.Count == 2 && Has(h,b,0,2) && Has(h,b,8,8) && b.GetPiece(0,2).Side == K && b.GetPiece(8,8).Side == R);

    // Red chariot (4,5) is pinned on file 4 by the black chariot (4,1); its recapture on
    // (7,5) would expose the red General, so the soldier counts as undefended.
    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,4,5,R), I(Ch,4,1,K), I(So,7,5,R), I(Ho,6,3,K));
    h = BoardAnalysis.GetHangingPieces(b);
    C("pinned defender does not defend: " + S(h), Has(h,b,7,5));
    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,4,5,R), I(So,7,5,R), I(Ho,6,3,K));
    h = BoardAnalysis.GetHangingPieces(b);
    C("same defender unpinned defends: " + S(h), !Has(h,b,7,5));

    // Black horse (4,2) is the only blocker between the black General and the red chariot.
    b = B(I(Gn,3,9,R), I(Gn,4,0,K), I(Ch,4,7,R), I(Ho,4,2,K), I(So,5,4,R));
    h = BoardAnalysis.GetHangingPieces(b);
    C("pinned attacker does not attack: " + S(h), !Has(h,b,5,4) && b.GetPiece(4,2).IsPseudoLegalMove(b,5,4));

    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,4,1,K));
    h = BoardAnalysis.GetHangingPieces(b);
    C("general in check is never reported (check rules): " + S(h), !Has(h,b,4,9));

    var ob = new Board(); ob.Initialize(BoardConfigLoader.Load());
    h = BoardAnalysis.GetHangingPieces(ob);
    C("opening position: nothing hanging: " + S(h), h.Count == 0);

    // GameManager integration
    var g = new GameManager(); int ev = 0; IReadOnlyList<Piece> last = null;
    g.HangingPiecesChanged += l => { ev++; last = l; };
    g.LoadCustomBoard(new List<PieceInfo> { I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,1,9,R), I(Ho,0,2,K) });
    C("load raises event, nothing hanging", ev == 1 && last.Count == 0 && g.HangingPieces.Count == 0);
    g.TryMove(1,9,0,9);
    C("move raises event with the hanging horse", ev == 2 && g.HangingPieces.Count == 1 && g.HangingPieces[0] == g.Board.GetPiece(0,2));
    g.HandleClick(3,0);
    var lm = g.SelectedPieceLegalMoves;
    C("selected legal moves = GetLegalMoves", g.SelectedPiece != null && lm.Count == g.SelectedPiece.GetLegalMoves(g.Board).Count && lm.Count > 0);
    g.ResetBoardToDefault();
    C("reset raises event", ev == 3 && g.HangingPieces.Count == 0 && g.SelectedPieceLegalMoves.Count == 0);
    g.ClearBoard();
    C("clear raises event", ev == 4);

    f += F;
  }
}
