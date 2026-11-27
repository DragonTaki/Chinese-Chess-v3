using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
static class CheckTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board B(params PieceInfo[] ps) { var b = new Board(); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s, bool up = true) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, up);
  static GameManager G(params PieceInfo[] ps) { var g = new GameManager(); g.LoadCustomBoard(new List<PieceInfo>(ps)); return g; }
  static bool AgreeAll(Board b) {
    bool ok = true;
    foreach (var pc in b.GetAllPieces()) { var l = pc.GetLegalMoves(b);
      for (int x=0;x<b.Columns;x++) for (int y=0;y<b.Rows;y++) if (l.Contains((x,y)) != pc.CanMoveTo(b,x,y)) { ok=false; Console.WriteLine($"  mismatch {pc.Type} {pc.Side} ({pc.X},{pc.Y})->({x},{y})"); } }
    return ok;
  }
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ch = PieceType.Chariot, Ad = PieceType.Advisor, So = PieceType.Soldier, Ca = PieceType.Cannon, Ho = PieceType.Horse;

    // --- self-check rejection ---
    // Red chariot on file 4 shields the red General from a black chariot.
    var b = B(I(Gn,4,9,R), I(Ch,4,5,R), I(Ch,4,2,K), I(Gn,3,0,K));
    int hist = b.GetPiece(4,5).History.Count;
    C("pinned chariot sideways = self-check, rejected", !b.GetPiece(4,5).CanMoveTo(b,0,5));
    C("pinned chariot along file ok", b.GetPiece(4,5).CanMoveTo(b,4,6) && b.GetPiece(4,5).CanMoveTo(b,4,2));
    var lm = b.GetPiece(4,5).GetLegalMoves(b);
    C("pinned chariot list excludes sideways", !lm.Contains((0,5)) && lm.Contains((4,2)));
    C("simulation leaves no history / board intact", b.GetPiece(4,5).History.Count == hist && b.GetPiece(4,2).Type == Ch && b.GetAllPieces().Count == 4 && b.GetPiece(4,5).X == 4);
    // General may not step onto an attacked square.
    b = B(I(Gn,4,9,R), I(Ch,3,3,K), I(Gn,5,0,K));
    C("general into chariot file rejected", !b.GetPiece(4,9).CanMoveTo(b,3,9));
    C("general safe step ok", b.GetPiece(4,9).CanMoveTo(b,4,8));
    // Cannon check through a screen: moving the screen's neighbour matters.
    b = B(I(Gn,4,9,R), I(Ho,4,7,R), I(Ca,4,3,K), I(Gn,5,0,K), I(Ch,0,8,R));
    C("cannon with one screen gives check", b.IsSideInCheck(R));
    C("red must answer cannon check: random chariot move rejected", !b.GetPiece(0,8).CanMoveTo(b,0,7));
    C("blocking with chariot = 2 screens, ok", b.GetPiece(0,8).CanMoveTo(b,4,8));
    C("general sidestep out of cannon file ok", b.GetPiece(4,9).CanMoveTo(b,3,9));
    // In check: must escape.
    b = B(I(Gn,4,9,R), I(Ch,4,1,K), I(Gn,3,0,K), I(Ch,0,5,R));
    C("in check detected", b.IsSideInCheck(R) && !b.IsSideInCheck(K));
    C("unrelated move while in check rejected", !b.GetPiece(0,5).CanMoveTo(b,0,4));
    C("block the check ok", b.GetPiece(0,5).CanMoveTo(b,4,5));
    C("in-check position: list == CanMoveTo", AgreeAll(b));

    // --- facing rejection ---
    b = B(I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,8,8,R));
    C("general stepping into open file facing rejected", !b.GetPiece(3,0).CanMoveTo(b,4,0));
    b = B(I(Gn,4,9,R), I(Gn,4,0,K), I(Ho,4,4,K));
    C("sole blocker leaving file rejected", !b.GetPiece(4,4).CanMoveTo(b,3,6) && b.GetPiece(4,4).GetLegalMoves(b).Count == 0);
    b = B(I(Gn,4,8,R), I(Gn,4,0,K), I(Ch,4,5,R));
    C("general retreat along file keeps blocker, ok", b.GetPiece(4,8).CanMoveTo(b,4,9));
    C("opening position: list == CanMoveTo", AgreeAll(new Func<Board>(() => { var ob = new Board(); ob.Initialize(BoardConfigLoader.Load()); return ob; })()));

    // --- checkmate via GameManager ---
    var g = G(I(Gn,4,9,R), I(Ch,0,5,R), I(Ch,8,1,R), I(Gn,3,0,K));
    GameOverInfo info = null; int turnChanges = 0; int checks = 0;
    g.GameOver += i => info = i; g.TurnChanged += _ => turnChanges++; g.Check += _ => checks++;
    bool moved = g.TryMove(0,5,0,0);
    C("checkmate: move accepted, game over", moved && g.IsGameOver && info != null);
    C("checkmate: red wins, reason Checkmate", info != null && info.Winner == R && info.Loser == K && info.Reason == GameOverReason.Checkmate && g.Winner == R);
    C("checkmate: black never gets the turn", g.CurrentTurn == R && turnChanges == 0 && checks == 0);
    C("checkmate: black clock never started", g.Player2.Timer.CurrentStepTime == TimeSpan.Zero && g.Player2.Timer.State == TimerState.Terminated && g.Player1.Timer.State == TimerState.Terminated);
    C("checkmate: info has board, last move, checkers", info != null && info.FinalBoard.Count == 4 && info.LastMove.FromX == 0 && info.LastMove.FromY == 5 && info.LastMove.ToY == 0 && info.LastMove.Piece.Type == Ch && info.LastMove.Captured == null
      && info.CheckingPieces.Count == 1 && info.CheckingPieces[0].X == 0 && info.CheckingPieces[0].Y == 0);
    C("checkmate: further input rejected", !g.TryMove(3,0,3,1) && !g.Resign(K));

    // --- check but not mate: event + flag ---
    g = G(I(Gn,4,9,R), I(Ch,0,5,R), I(Gn,3,0,K));
    PlayerSide checkedSide = PlayerSide.None; bool flagAtTurnChange = false;
    g.Check += s => checkedSide = s; g.TurnChanged += _ => flagAtTurnChange = g.IsInCheck;
    g.TryMove(0,5,0,0);
    C("check: event for black, flag set, game continues", checkedSide == K && g.IsInCheck && flagAtTurnChange && !g.IsGameOver && g.CurrentTurn == K && g.Player2.Timer.State == TimerState.Active);
    C("check: black escapes, flag cleared", g.TryMove(3,0,3,1) && !g.IsInCheck && g.CurrentTurn == R);

    // --- stalemate (困斃): not in check, no legal move ---
    // Black General boxed in its palace corner; red chariot covers its only step.
    // Black General (3,0): (4,0) covered by the file-4 chariot, (3,1) by the row-1 chariot.
    g = G(I(Gn,5,9,R), I(Ch,8,1,R), I(Ch,4,6,R), I(Gn,3,0,K), I(Ch,0,7,R));
    info = null; g.GameOver += i => info = i;
    var bb = g.Board;
    C("pre-stalemate: black not in check", !bb.IsSideInCheck(K));
    g.TryMove(0,7,0,6); // quiet move
    C("stalemate: red wins by Stalemate", info != null && info.Winner == R && info.Reason == GameOverReason.Stalemate && info.CheckingPieces.Count == 0 && g.CurrentTurn == R && g.Player2.Timer.CurrentStepTime == TimeSpan.Zero);

    // --- only facing moves left -> loss ---
    // Black: General (4,0) boxed by advisors (3,0),(5,0),(4,1); the (4,1) advisor is the
    // only blocker between the Generals, so each of its moves faces them.
    g = G(I(Gn,4,9,R), I(Ch,0,9,R), I(Gn,4,0,K), I(Ad,3,0,K), I(Ad,5,0,K), I(Ad,4,1,K));
    info = null; g.GameOver += i => info = i;
    var adv = g.Board.GetPiece(4,1);
    C("facing-only: black not in check, general boxed, advisor moves all face", g.Board.GetPiece(4,0).GetLegalMoves(g.Board).Count == 0 && adv.GetLegalMoves(g.Board).Count == 0 && !g.Board.IsSideInCheck(K) && g.Board.IsInPalace(PieceColor.Black,3,2));
    g.TryMove(0,9,0,8);
    C("facing-only: black loses (Stalemate), turn not handed over", info != null && info.Winner == R && info.Reason == GameOverReason.Stalemate && g.CurrentTurn == R);

    // --- resign ---
    g = new GameManager(); info = null; g.GameOver += i => info = i;
    g.PauseGame();
    C("resign: loser = resigning side", g.Resign(R) && info.Winner == K && info.Loser == R && info.Reason == GameOverReason.Resign && !g.IsPaused && g.IsGameOver);
    C("resign twice rejected", !g.Resign(K));
    g.ResetBoardToDefault();
    C("reset clears result", g.Result == null && !g.IsGameOver && g.LastMove == null && !g.IsInCheck);
    C("resign invalid side rejected", !g.Resign(PlayerSide.None));

    // --- normal opening play still works & does not end ---
    g = new GameManager();
    C("opening moves ok", g.TryMove(1,7,4,7) && g.TryMove(1,0,2,2) && !g.IsGameOver && g.LastMove.ToX == 2);

    // --- dark chess (HalfCenter) soldier/general ---
    var h = new Board(BoardType.HalfCenter);
    h.Initialize(new List<PieceInfo> { I(So,0,0,R), I(Gn,1,0,K), I(Gn,0,1,R), I(So,1,1,K), I(PieceType.Advisor,2,0,R), I(So,3,0,K) });
    C("dark: soldier captures general", h.GetPiece(0,0).CanMoveTo(h,1,0) && h.GetPiece(0,0).GetLegalMoves(h).Contains((1,0)));
    C("dark: general cannot capture soldier", !h.GetPiece(1,0).CanMoveTo(h,1,1) && !h.GetPiece(0,1).CanMoveTo(h,1,1) && !h.GetPiece(1,0).GetLegalMoves(h).Contains((1,1)));
    C("dark: general captures advisor (rank)", h.GetPiece(1,0).CanMoveTo(h,2,0));
    C("dark: advisor captures soldier, soldier not advisor", h.GetPiece(2,0).CanMoveTo(h,3,0) && !h.GetPiece(3,0).CanMoveTo(h,2,0));
    C("dark: no check rules on HalfCenter", !h.UsesCheckRules);
    var hc = new Board(BoardType.HalfCross);
    hc.Initialize(new List<PieceInfo> { I(So,0,0,PlayerSide.Player3), I(Gn,1,0,PlayerSide.Player3), new PieceInfo(PieceType.General,0,1,PieceColor.Red,PlayerSide.Player3), I(So,2,0,R) });
    C("halfcross: own soldier can't capture own general", !hc.GetPiece(0,0).CanMoveTo(hc,1,0));

    f += F;
  }
}
