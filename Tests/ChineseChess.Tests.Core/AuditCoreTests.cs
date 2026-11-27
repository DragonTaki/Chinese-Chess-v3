using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.InfoBoards;
// Regression tests for the fixes of the 2026-10-02 Game/Core + Game/Configs file audit.
static class AuditCoreTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board B(params PieceInfo[] ps) { var b = new Board(); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s);
  static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } catch { return false; } }
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General;

    // --- 王見王: a General stepping back along an open file still faces the other one ---
    // Red General (4,8), Black General (4,0), nothing between: stepping back to (4,9) keeps
    // the Generals facing. The General's own (vacated) square must not count as a blocker,
    // also for the piece's own movement rule (IsPseudoLegalMove), not only the full check.
    var b = B(I(Gn,4,8,R), I(Gn,4,0,K));
    C("general stepping back on an open file: pseudo-legal rejects it", !b.GetPiece(4,8).IsPseudoLegalMove(b,4,9));
    C("general stepping back on an open file: illegal", !b.GetPiece(4,8).CanMoveTo(b,4,9));
    C("general stepping back: legal-move list agrees", !b.GetPiece(4,8).GetLegalMoves(b).Contains((4,9)));
    C("general stepping sideways off the file is fine", b.GetPiece(4,8).CanMoveTo(b,3,8));
    var bk = B(I(Gn,4,9,R), I(Gn,4,1,K));
    C("black general stepping back on an open file: pseudo-legal rejects it", !bk.GetPiece(4,1).IsPseudoLegalMove(bk,4,0));
    // A blocker between the Generals still makes the step legal.
    var bb = B(I(Gn,4,8,R), I(Gn,4,0,K), I(PieceType.Soldier,4,4,K));
    C("general stepping back with a blocker between: legal", bb.GetPiece(4,8).CanMoveTo(bb,4,9));

    // --- ClockFormatter (clock display): culture-independent, {minute} within the hour when {hour} is used ---
    var pt = new ClockFormatter();
    string Fmt(TimeSpan t) => pt.FormatTimeSpan(t);
    var oldCulture = System.Globalization.CultureInfo.CurrentCulture;
    try {
      System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
      C("clock text uses '.' whatever the culture", Fmt(TimeSpan.FromMilliseconds(4990)) == "00:04.99");
      pt.TimeFormat = "{totalSecond}";
      C("{totalSecond} uses '.' whatever the culture", Fmt(TimeSpan.FromMilliseconds(4500)) == "4.5");
    } finally { System.Globalization.CultureInfo.CurrentCulture = oldCulture; }
    pt.TimeFormat = "{hour}:{minute}:{second}";
    C("{minute} next to {hour} is the minute within the hour", Fmt(new TimeSpan(1, 5, 7)) == "01:05:07");
    pt.TimeFormat = "{minute}:{second}";
    C("{minute} without {hour} is still total minutes", Fmt(new TimeSpan(1, 5, 7)) == "65:07");

    f += F;
  }
}
