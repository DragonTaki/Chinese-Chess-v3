using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
static partial class ExtraTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board B(params PieceInfo[] ps) { var b = new Board(); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s);
  static bool Has(List<(int x,int y)> l, int x, int y) => l.Contains((x,y));
  static partial void RunMore(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    // sole blocker horse between generals can't leave column
    var b = B(I(PieceType.General,4,9,R), I(PieceType.General,4,0,K), I(PieceType.Horse,4,5,R));
    C("pinned horse cannot leave", !b.GetPiece(4,5).CanMoveTo(b,5,3));
    // chariot behind general (not a blocker) with another blocker: free
    b = B(I(PieceType.General,4,8,R), I(PieceType.General,4,0,K), I(PieceType.Chariot,4,9,R), I(PieceType.Horse,4,5,R));
    C("chariot behind general may move sideways", b.GetPiece(4,9).CanMoveTo(b,0,9));
    // pinned chariot: vertical legal, sideways not; legal-move list includes vertical
    b = B(I(PieceType.General,4,9,R), I(PieceType.General,4,0,K), I(PieceType.Chariot,4,5,R));
    C("pinned chariot vertical ok", b.GetPiece(4,5).CanMoveTo(b,4,2));
    C("pinned chariot sideways no", !b.GetPiece(4,5).CanMoveTo(b,3,5));
    var lm = b.GetPiece(4,5).GetLegalMoves(b);
    C("pinned chariot legal list has vertical", Has(lm,4,2) && Has(lm,4,8) && !Has(lm,3,5));
    // two blockers: free
    b = B(I(PieceType.General,4,9,R), I(PieceType.General,4,0,K), I(PieceType.Chariot,4,5,R), I(PieceType.Soldier,4,3,K));
    C("two blockers chariot sideways ok", b.GetPiece(4,5).CanMoveTo(b,3,5));
    // no black general -> no exception
    b = B(I(PieceType.General,4,9,R), I(PieceType.Horse,4,5,R));
    bool threw=false; try { b.GetPiece(4,5).CanMoveTo(b,5,3); b.GetPiece(4,5).GetLegalMoves(b);} catch { threw=true; }
    C("missing general does not throw", !threw);
    // chariot moving into column between? blocker stays; chariot moving from elsewhere fine
    // General flying check
    b = B(I(PieceType.General,3,9,R), I(PieceType.General,4,0,K));
    C("general can't step into open file facing", !b.GetPiece(3,9).CanMoveTo(b,4,9));
    // legal-move lists agree with IsValidMove for every piece on the opening board
    var ob = new Board(); ob.Initialize(BoardConfigLoader.Load());
    bool agree = true;
    foreach (var pc in ob.GetAllPieces()) {
      var l = pc.GetLegalMoves(ob);
      for (int x=0;x<9;x++) for (int y=0;y<10;y++) { if (l.Contains((x,y)) != pc.CanMoveTo(ob,x,y)) { agree=false; Console.WriteLine($"  mismatch {pc.Type} {pc.Side} ({pc.X},{pc.Y})->({x},{y})"); } }
    }
    C("opening: GetLegalMoves == CanMoveTo", agree);
    // General in palace corner: list must not leave palace
    b = B(I(PieceType.General,3,9,R), I(PieceType.General,5,0,K), I(PieceType.Advisor,3,7,R), I(PieceType.Elephant,2,5,R), I(PieceType.Cannon,0,9,R), I(PieceType.Soldier,8,5,K), I(PieceType.Soldier,5,9,K));
    bool agree2=true;
    foreach (var pc in b.GetAllPieces()) { var l = pc.GetLegalMoves(b); for (int x=0;x<9;x++) for (int y=0;y<10;y++) if (l.Contains((x,y)) != pc.CanMoveTo(b,x,y)) { agree2=false; Console.WriteLine($"  mismatch {pc.Type} {pc.Side} ({pc.X},{pc.Y})->({x},{y})"); } }
    C("sparse: GetLegalMoves == CanMoveTo", agree2);
    threw=false; try { b.GetPiece(2,5).CanMoveTo(b,0,3); b.GetPiece(2,5).CanMoveTo(b,4,11);} catch { threw=true; }
    C("elephant off-board target no throw", !threw);
    var gm = new GameManager();
    bool mv = gm.TryMove(1,7,1,0);
    var cannon = gm.Board.GetPiece(1,0);
    C("TryMove capture works", mv && cannon != null && cannon.Type == PieceType.Cannon && gm.CurrentTurn == K);
    C("turn counter advanced and recorded", gm.Board.Turn == 1 && cannon.CurrentInfo.TurnIndex == 1);
    C("wrong side TryMove rejected", !gm.TryMove(0,9,0,8));
    gm = new GameManager();
    System.Threading.Thread.Sleep(30); gm.UpdateTimers();
    gm.PauseGame();
    var t1 = gm.Player1.Timer.CurrentTotalTime;
    System.Threading.Thread.Sleep(80); gm.UpdateTimers();
    C("paused clock does not advance", gm.Player1.Timer.CurrentTotalTime == t1 && gm.Player1.Timer.State == TimerState.Paused);
    C("move rejected while paused", !gm.TryMove(0,9,0,8));
    gm.ResumeGame();
    System.Threading.Thread.Sleep(20); gm.UpdateTimers();
    var adv = gm.Player1.Timer.CurrentTotalTime - t1;
    C("resumed clock advances without paused time", adv > TimeSpan.Zero && adv < TimeSpan.FromMilliseconds(70));
    C("move after resume ok", gm.TryMove(0,9,0,8) && gm.Player2.Timer.State == TimerState.Active && gm.Player1.Timer.State == TimerState.Idle);
    gm = new GameManager();
    PlayerSide won = PlayerSide.None; GameOverReason why = (GameOverReason)(-1); int fired = 0;
    gm.GameOver += info => { won = info.Winner; why = info.Reason; fired++; };
    gm.HandleClick(0,9); // select chariot
    gm.Player1.SetStepTime(TimeSpan.FromMilliseconds(20));
    System.Threading.Thread.Sleep(40); gm.UpdateTimers(); gm.UpdateTimers();
    C("time up -> other side wins", fired == 1 && won == K && why == GameOverReason.TimeUp && gm.IsGameOver && gm.Winner == K);
    C("both clocks stopped", gm.Player1.Timer.State == TimerState.Terminated && gm.Player2.Timer.State == TimerState.Terminated);
    C("selection cleared, input ignored", gm.SelectedPiece == null && !gm.TryMove(0,9,0,8));
    gm.HandleClick(0,9); C("click ignored after game over", gm.SelectedPiece == null);
    gm.PauseGame(); C("no pause after game over", !gm.IsPaused);
    gm.ResetBoardToDefault();
    C("reset clears game over", !gm.IsGameOver && gm.Winner == PlayerSide.None && gm.Player1.Timer.State == TimerState.Active);
    gm.Board.GameRules.EndGameWhenTimesUp = false;
    System.Threading.Thread.Sleep(40); gm.UpdateTimers();
    C("EndGameWhenTimesUp off: no game over", !gm.IsGameOver && fired == 1);
    var pt = new Chinese_Chess_v3.Game.Application.InfoBoards.ClockFormatter();
    string Fmt(TimeSpan t) => pt.FormatTimeSpan(t);
    Console.WriteLine("  " + Fmt(TimeSpan.FromMilliseconds(4*60000+59996)) + " " + Fmt(TimeSpan.FromMilliseconds(4990)) + " " + Fmt(TimeSpan.FromMinutes(5)));
    C("no 60.00 rounding", Fmt(TimeSpan.FromMilliseconds(4*60000+59996)) == "04:59.99" && Fmt(TimeSpan.FromMilliseconds(4990)) == "00:04.99" && Fmt(TimeSpan.FromMinutes(5)) == "05:00.00");
    f += F;
  }
}
