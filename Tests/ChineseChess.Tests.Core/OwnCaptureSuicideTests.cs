using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// Rules.CanCaptureOwnPiece (吃己棋: Full board except the own General; HalfCenter by rank, General
// included) and Rules.CanSuicide (HalfCenter 自殺: a one-square ranked capture of a stronger
// face-up enemy kills the mover). Author decisions 2026-10-02.
static class OwnCaptureSuicideTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s, bool up = true) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, up);
  static Board Full(Rules r, params PieceInfo[] ps) { var b = new Board(BoardType.Full, r); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static GameManager Half(Rules r, params PieceInfo[] ps) { var g = new GameManager(r); g.LoadCustomBoard(new List<PieceInfo>(ps), PieceColor.Red, BoardType.HalfCenter); return g; }
  static bool Agree(Board b) {
    bool ok = true;
    foreach (var pc in b.GetAllPieces()) {
      var l = pc.GetLegalMoves(b);
      for (int x = 0; x < b.Columns; x++) for (int y = 0; y < b.Rows; y++)
        if (l.Contains((x,y)) != pc.CanMoveTo(b,x,y)) { ok = false; Console.WriteLine($"  mismatch {pc.Type} {pc.Side} ({pc.X},{pc.Y})->({x},{y})"); }
    }
    return ok;
  }

  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ad = PieceType.Advisor, Ch = PieceType.Chariot, Ca = PieceType.Cannon, Ho = PieceType.Horse, So = PieceType.Soldier;
    var on = new Rules { CanCaptureOwnPiece = true };
    var off = new Rules();

    // --- Full board 吃己棋 ---
    PieceInfo[] FullSet() => new[] { I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,4,7,R), I(Ho,2,7,R), I(Ca,0,7,R), I(So,0,5,R), I(So,0,3,R) };
    var b = Full(off, FullSet());
    C("full off: chariot cannot take an own horse", !b.GetPiece(4,7).CanMoveTo(b,2,7));
    C("full off: no own-piece target", !b.GetPiece(4,7).GetLegalMoves(b).Contains((2,7)) && !b.GetPiece(0,7).CanMoveTo(b,0,3));
    b = Full(on, FullSet());
    var chariot = b.GetPiece(4,7);
    C("full on: chariot can take an own horse", chariot.CanMoveTo(b,2,7) && chariot.GetLegalMoves(b).Contains((2,7)) && !chariot.CanMoveTo(b,1,7));
    C("full on: chariot sliding left stops at the own horse and may take it", chariot.CanMoveTo(b,3,7) && chariot.GetLegalMoves(b).Contains((3,7)) && b.GetPiece(3,7) == null);
    C("full on: never the own General", !chariot.CanMoveTo(b,4,9) && !chariot.GetLegalMoves(b).Contains((4,9)));
    C("full on: cannon jump-captures an own soldier", b.GetPiece(0,7).CanMoveTo(b,0,3) && b.GetPiece(0,7).GetLegalMoves(b).Contains((0,3)));
    C("full on: horse takes an own piece on its L target", Full(on, I(Gn,4,9,R), I(Gn,3,0,K), I(Ho,2,7,R), I(So,3,5,R)) is var hb && hb.GetPiece(2,7).CanMoveTo(hb,3,5));
    C("full on: GetLegalMoves == CanMoveTo", Agree(b));
    C("full on: own-piece capture is not check / does not change check", !b.IsSideInCheck(R) && !b.IsSideInCheck(K));

    // Full board via GameManager: the move is made and undone.
    var gf = new GameManager(new Rules { CanCaptureOwnPiece = true });
    gf.LoadCustomBoard(new List<PieceInfo>(FullSet()), PieceColor.Red, BoardType.Full);
    bool took = gf.TryMove(0,7,0,3);
    C("full on (game): cannon takes own soldier, recorded as a capture", took && gf.LastMove.Captured?.Type == So && gf.Board.GetPiece(0,3)?.Type == Ca && gf.Board.QueryPieces(side: R).Count == 5);
    gf.TryMove(3,0,3,1);
    var undone = gf.Undo();
    C("full on (game): undo puts the own soldier back", undone != null && gf.Board.GetPiece(0,3)?.Type == So && gf.Board.GetPiece(0,7)?.Type == Ca);

    // --- HalfCenter 吃己棋 (by rank, General included) ---
    var g = Half(new Rules { CanCaptureOwnPiece = false }, I(Ch,1,1,R), I(So,2,1,R), I(Gn,7,3,K));
    C("half off: chariot cannot take an own soldier", !g.TryMove(1,1,2,1));
    g = Half(on, I(Ch,1,1,R), I(So,2,1,R), I(So,0,1,R), I(Gn,1,0,R), I(Gn,7,3,K));
    var hbd = g.Board;
    C("half on: chariot may take a weaker own soldier", hbd.GetPiece(1,1).CanMoveTo(hbd,2,1));
    C("half on: rank applies (own soldier cannot take an own chariot)", !hbd.GetPiece(2,1).CanMoveTo(hbd,1,1));
    C("half on: soldier may take the own General (Soldier/General pair)", new Func<bool>(() => { var gg = Half(on, I(So,0,0,R), I(Gn,1,0,R), I(Gn,7,3,K)); return gg.Board.GetPiece(0,0).CanMoveTo(gg.Board,1,0); })());
    C("half on: General cannot take an own soldier (pair), and no own suicide", new Func<bool>(() => { var gg = Half(new Rules { CanCaptureOwnPiece = true, CanSuicide = true }, I(Gn,0,0,R), I(So,1,0,R), I(Gn,7,3,K)); return !gg.Board.GetPiece(0,0).CanMoveTo(gg.Board,1,0); })());
    C("half on (game): taking the own soldier is a normal move", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.Move && g.LastMove.Captured?.Type == So && g.CurrentTurn == K);
    C("half on: GetLegalMoves == CanMoveTo", Agree(Half(on, I(Ch,1,1,R), I(So,2,1,R), I(So,0,1,R), I(Gn,1,0,R), I(Gn,7,3,K), I(Ad,1,2,K)).Board));
    // Face-down own piece is still a 暗吃 that only reveals it.
    g = Half(new Rules { CanCaptureOwnPiece = true, CanCaptureHiddenPiece = true }, I(Ch,1,1,R), I(So,2,1,R, up:false), I(Gn,7,3,K));
    C("half on: a face-down own piece is only revealed (HiddenOwnPiece)", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenOwnPiece && g.Board.GetPiece(1,1)?.Type == Ch && g.Board.GetPiece(2,1)?.Type == So);
    // Taking one's own last piece loses.
    g = Half(on, I(Ch,1,1,R), I(So,2,1,R), I(Gn,7,3,K));
    g.TryMove(1,1,2,1); g.TryMove(7,3,7,2);
    C("half on: still playing with one own piece left", !g.IsGameOver && g.Board.QueryPieces(side: R).Count == 1);

    // --- HalfCenter 自殺 ---
    var suicide = new Rules { CanSuicide = true };
    g = Half(off, I(So,1,1,R), I(Ad,2,1,K), I(Gn,7,3,K));
    C("suicide off: soldier cannot move onto a stronger advisor", !g.Board.GetPiece(1,1).CanMoveTo(g.Board,2,1) && !g.TryMove(1,1,2,1));
    g = Half(suicide, I(So,1,1,R), I(Ch,1,0,R), I(Ad,2,1,K), I(Gn,7,3,K));
    var sb = g.Board;
    var soldier = sb.GetPiece(1,1);
    C("suicide on: soldier may move onto the stronger advisor, it is a suicide move", soldier.CanMoveTo(sb,2,1) && soldier.GetLegalMoves(sb).Contains((2,1)) && soldier.IsSuicideMove(sb,2,1));
    C("suicide on: never onto an own stronger piece", !soldier.CanMoveTo(sb,1,0));
    C("suicide on: the advisor is not hanging because of it", !BoardAnalysis.IsHanging(sb, sb.GetPiece(2,1)));
    C("suicide on: GetLegalMoves == CanMoveTo", Agree(sb));
    bool died = g.TryMove(1,1,2,1);
    C("suicide on (game): mover dies, target stays, turn passes", died && g.LastMove.Kind == MoveKind.Suicide && sb.GetPiece(1,1) == null
      && sb.GetPiece(2,1)?.Type == Ad && sb.QueryPieces(side: R).Count == 1 && g.CurrentTurn == K && !g.IsGameOver);
    g.TryMove(7,3,7,2);
    undone = g.Undo();
    C("suicide on (game): undo brings the soldier back", undone != null && sb.GetPiece(1,1)?.Type == So && sb.GetPiece(2,1)?.Type == Ad && sb.GetPiece(7,3)?.Type == Gn && g.CurrentTurn == R);
    // General onto an enemy Soldier counts as stronger (pair).
    g = Half(suicide, I(Gn,1,1,R), I(So,2,1,K), I(Gn,7,3,K));
    C("suicide on: General onto an enemy Soldier is a suicide", g.Board.GetPiece(1,1).IsSuicideMove(g.Board,2,1) && g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.Suicide);
    // Rank-free captures are never suicides: 車衝 over more than one square.
    var rush = new Rules { CanSuicide = true, IsChariotRushHorseDiagonal = true };
    g = Half(rush, I(Ch,0,0,R), I(Gn,2,0,K), I(So,7,3,K));
    C("suicide on: a 車衝 capture of the General is a normal capture", !g.Board.GetPiece(0,0).IsSuicideMove(g.Board,2,0) && g.TryMove(0,0,2,0) && g.LastMove.Kind == MoveKind.Move && g.LastMove.Captured?.Type == Gn);
    g = Half(rush, I(Ch,1,0,R), I(Gn,2,0,K), I(So,7,3,K));
    C("suicide on: an adjacent 車衝 step onto the General is a suicide", g.Board.GetPiece(1,0).IsSuicideMove(g.Board,2,0) && g.TryMove(1,0,2,0) && g.LastMove.Kind == MoveKind.Suicide);
    // The mover's last piece dying loses.
    g = Half(suicide, I(So,1,1,R), I(Ad,2,1,K), I(Gn,7,3,K));
    C("suicide on: the mover's last piece dying loses (NoPiecesLeft)", g.TryMove(1,1,2,1) && g.IsGameOver && g.Winner == K && g.Result.Reason == GameOverReason.NoPiecesLeft);
    // A hidden capture revealing a stronger enemy still follows IsCaptureHiddenPieceStrongerSuicide.
    g = Half(new Rules { CanSuicide = true, CanCaptureHiddenPiece = true, IsCaptureHiddenPieceStrongerSuicide = false }, I(So,1,1,R), I(Ad,2,1,K, up:false), I(Gn,7,3,K));
    C("suicide on: 暗吃 of a stronger piece with 自殺-on-暗吃 off returns (not a capture)", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenStrongerReturn && g.Board.GetPiece(1,1)?.Type == So);
    g = Half(new Rules { CanSuicide = true, CanCaptureHiddenPiece = true }, I(So,1,1,R), I(Ad,2,1,K, up:false), I(Gn,7,3,K));
    C("suicide on: 暗吃 of a stronger piece with 自殺-on-暗吃 on dies", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenStrongerSuicide);
    // A stalemate is avoided by a suicide move (it is an action).
    g = Half(suicide, I(So,0,0,R), I(Ad,1,0,K), I(Ad,0,1,K), I(Gn,7,3,K));
    C("suicide on: a suicide move counts as an action", g.Board.HasAnyAction(R));

    // Settings: the options are listed per kind and reach Rules.
    var rs = new Chinese_Chess_v3.Game.Configs.RuleSettings();
    rs.Set(Chinese_Chess_v3.Game.Configs.RuleOption.CaptureOwnPiece, true);
    rs.Set(Chinese_Chess_v3.Game.Configs.RuleOption.Suicide, true);
    var cr = rs.CreateRules();
    C("settings: 吃己棋/自殺 reach Rules", cr.CanCaptureOwnPiece && cr.CanSuicide);
    C("settings: 吃己棋 on the Full tabs, both on the half tabs",
      Chinese_Chess_v3.Game.Configs.RuleSettings.OptionsFor(GameKind.Traditional).Contains(Chinese_Chess_v3.Game.Configs.RuleOption.CaptureOwnPiece)
      && !Chinese_Chess_v3.Game.Configs.RuleSettings.OptionsFor(GameKind.Traditional).Contains(Chinese_Chess_v3.Game.Configs.RuleOption.Suicide)
      && Chinese_Chess_v3.Game.Configs.RuleSettings.OptionsFor(GameKind.DarkHalf).Contains(Chinese_Chess_v3.Game.Configs.RuleOption.Suicide)
      && Chinese_Chess_v3.Game.Configs.RuleSettings.OptionsFor(GameKind.OpenHalf).Contains(Chinese_Chess_v3.Game.Configs.RuleOption.CaptureOwnPiece));

    f += F;
  }
}
