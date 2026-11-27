using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Application.GameLog;
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// HalfCenter (台灣暗棋半盤, 8x4) rules.
static class DarkChessTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static Board B(Rules r, params PieceInfo[] ps) { var b = new Board(BoardType.HalfCenter, r); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static Board B(params PieceInfo[] ps) => B(null, ps);
  // up = face-up (default), down = face-down
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s, bool up = true) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, up);
  static string S(List<(int x,int y)> l) => string.Join(" ", l.OrderBy(m => m.x).ThenBy(m => m.y).Select(m => $"({m.x},{m.y})"));
  static bool Same(List<(int x,int y)> l, params (int,int)[] want) => l.Count == want.Length && want.All(l.Contains);
  // GetLegalMoves agrees with CanMoveTo for every piece on every square.
  static bool Agree(Board b) {
    bool ok = true;
    foreach (var pc in b.GetAllPieces()) {
      var l = pc.GetLegalMoves(b);
      for (int x = 0; x < 8; x++) for (int y = 0; y < 4; y++)
        if (l.Contains((x,y)) != pc.CanMoveTo(b,x,y)) { ok = false; Console.WriteLine($"  mismatch {pc.Type} {pc.Side} ({pc.X},{pc.Y})->({x},{y})"); }
    }
    return ok;
  }
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ad = PieceType.Advisor, Ch = PieceType.Chariot, Ca = PieceType.Cannon, So = PieceType.Soldier;

    // --- Cannon (炮) ---
    // Non-capturing move: one step, never a slide.
    var b = B(I(Ca,3,1,R), I(Gn,7,3,K));
    var m = b.GetPiece(3,1).GetLegalMoves(b);
    C("cannon steps one square only: " + S(m), Same(m, (2,1),(4,1),(3,0),(3,2)) && !b.GetPiece(3,1).CanMoveTo(b,5,1) && !b.GetPiece(3,1).CanMoveTo(b,3,3));

    // Jump capture ignores rank: the General and a stronger Advisor behind one screen,
    // any distance, screen of either side and face-up or face-down.
    b = B(I(Ca,0,1,R), I(So,2,1,K), I(Gn,5,1,K), I(Ad,0,3,K), I(So,0,2,R, up:false));
    var ca = b.GetPiece(0,1);
    m = ca.GetLegalMoves(b);
    C("cannon jump-captures the General at distance: " + S(m), ca.CanMoveTo(b,5,1) && m.Contains((5,1)));
    C("cannon jump-captures a stronger Advisor over a face-down screen", ca.CanMoveTo(b,0,3) && m.Contains((0,3)));
    C("cannon cannot capture its screen", !ca.CanMoveTo(b,2,1) && !m.Contains((2,1)));
    C("cannon moves: " + S(m), Same(m, (1,1),(0,0),(5,1),(0,3)));

    // No screen -> no capture, even of a weaker adjacent piece or a distant one.
    b = B(I(Ca,0,1,R), I(So,1,1,K), I(Gn,0,3,K));
    ca = b.GetPiece(0,1);
    C("cannon cannot capture an adjacent piece without a screen", !ca.CanMoveTo(b,1,1));
    C("cannon cannot capture across empty squares without a screen", !ca.CanMoveTo(b,0,3) && !ca.GetLegalMoves(b).Contains((0,3)));

    // Only the first piece behind the screen; never an own piece.
    b = B(I(Ca,0,0,R), I(So,1,0,K), I(Ch,3,0,R), I(Gn,5,0,K));
    ca = b.GetPiece(0,0);
    C("cannon target is only the first piece behind the screen", !ca.CanMoveTo(b,3,0) && !ca.CanMoveTo(b,5,0) && !ca.GetLegalMoves(b).Contains((5,0)));

    // IsCannonMustJumpToCapture off (炮不跳): one-step piece capturing by rank.
    var nr = new Rules { IsCannonMustJumpToCapture = false };
    b = B(nr, I(Ca,1,1,R), I(So,2,1,K), I(Gn,0,1,K), I(So,1,0,R), I(Ad,1,3,K));
    ca = b.GetPiece(1,1);
    m = ca.GetLegalMoves(b);
    C("no-jump cannon: captures adjacent weaker, not adjacent General, no jumps: " + S(m), Same(m, (2,1),(1,2)) && ca.CanMoveTo(b,2,1) && !ca.CanMoveTo(b,0,1) && !ca.CanMoveTo(b,1,3));

    b = B(I(Ca,0,1,R), I(So,2,1,K), I(Gn,5,1,K), I(Ad,0,3,K), I(So,0,2,R, up:false), I(Ch,6,3,R), I(So,7,3,K));
    C("HalfCenter: GetLegalMoves == CanMoveTo", Agree(b));
    b = B(nr, I(Ca,1,1,R), I(So,2,1,K), I(Gn,0,1,K), I(So,1,0,R), I(Ad,1,3,K));
    C("HalfCenter no-jump: GetLegalMoves == CanMoveTo", Agree(b));

    // --- Hidden pieces (暗子): legality and hints never use a face-down piece's identity ---
    var on = new Rules { CanCaptureHiddenPiece = true };
    var off = new Rules { CanCaptureHiddenPiece = false };
    // A face-up red Soldier surrounded by face-down pieces: an own Chariot, an enemy
    // General (stronger), an enemy Soldier.
    PieceInfo[] Ring() => new[] { I(So,1,1,R), I(Ch,2,1,R, up:false), I(Gn,0,1,K, up:false), I(So,1,0,K, up:false) };
    b = B(on, Ring());
    var so = b.GetPiece(1,1);
    m = so.GetLegalMoves(b);
    C("暗吃 on: every adjacent face-down piece is a legal target, own or stronger: " + S(m), Same(m, (2,1),(0,1),(1,0),(1,2)) && so.CanMoveTo(b,2,1) && so.CanMoveTo(b,0,1) && so.CanMoveTo(b,1,0));
    b = B(off, Ring());
    so = b.GetPiece(1,1);
    m = so.GetLegalMoves(b);
    C("暗吃 off: no face-down piece is a target: " + S(m), Same(m, (1,2)) && !so.CanMoveTo(b,2,1) && !so.CanMoveTo(b,0,1));
    // Cannon jump onto a face-down own piece: legal with 暗吃 on, not with it off.
    b = B(on, I(Ca,0,0,R), I(So,1,0,K), I(Ch,3,0,R, up:false));
    C("暗吃 on: cannon jumps onto a face-down piece regardless of its side", b.GetPiece(0,0).CanMoveTo(b,3,0) && b.GetPiece(0,0).GetLegalMoves(b).Contains((3,0)));
    b = B(off, I(Ca,0,0,R), I(So,1,0,K), I(Ch,3,0,K, up:false));
    C("暗吃 off: cannon cannot jump onto a face-down piece", !b.GetPiece(0,0).CanMoveTo(b,3,0) && !b.GetPiece(0,0).GetLegalMoves(b).Contains((3,0)));

    // Swapping the hidden pieces' identities changes nothing visible: legal moves of
    // every face-up piece and the hanging set stay the same.
    string Visible(Rules r, PieceInfo[] ps) {
      var bb = B(r, ps);
      var parts = new List<string>();
      foreach (var p in bb.GetAllPieces().Where(p => p.CurrentInfo.IsFaceUp).OrderBy(p => p.X).ThenBy(p => p.Y))
        parts.Add($"{p.X},{p.Y}:" + S(p.GetLegalMoves(bb)));
      parts.Add("hang:" + string.Join(" ", BoardAnalysis.GetHangingPieces(bb).OrderBy(p => p.X).ThenBy(p => p.Y).Select(p => $"({p.X},{p.Y})")));
      return string.Join(" | ", parts);
    }
    // Face-up: red Advisor (3,1) attacks black Chariot (4,1); red Cannon (0,3) with a
    // face-down screen. Face-down at (4,2), (5,1), (3,2), (0,2) — two identity sets.
    PieceInfo[] Pos(bool alt) => new[] {
      I(Ad,3,1,R), I(Ch,4,1,K), I(Ca,0,3,R), I(So,7,0,K),
      I(alt ? Ch : Gn, 4,2, alt ? R : K, up:false),
      I(alt ? So : Gn, 5,1, alt ? K : R, up:false),
      I(alt ? Ca : Ad, 3,2, alt ? K : R, up:false),
      I(alt ? Ch : So, 0,2, alt ? R : K, up:false),
    };
    foreach (var (r, name) in new[] { (on, "on"), (off, "off") }) {
      string a = Visible(r, Pos(false)), z = Visible(r, Pos(true));
      C($"暗吃 {name}: visible moves + hanging independent of hidden identities", a == z);
      if (a != z) Console.WriteLine("  " + a + "\n  " + z);
    }
    b = B(on, Pos(false));
    var h = BoardAnalysis.GetHangingPieces(b);
    C("hanging: face-down piece never defends -> attacked Chariot is hanging", h.Contains(b.GetPiece(4,1)));
    C("hanging: face-down pieces never reported", h.All(p => p.CurrentInfo.IsFaceUp));
    // A face-down piece next to a face-up one is not an attacker either.
    b = B(on, I(So,2,2,R), I(Ch,2,3,K, up:false), I(Gn,6,0,R));
    h = BoardAnalysis.GetHangingPieces(b);
    C("hanging: face-down piece never attacks", !h.Contains(b.GetPiece(2,2)));

    GameTests();
    f += F;
  }

  // --- GameManager on the HalfCenter board: flips, factions, hidden captures, undo ---
  static GameManager G(Rules r, params PieceInfo[] ps) { var g = new GameManager(r); g.LoadCustomBoard(new List<PieceInfo>(ps), PieceColor.Red, BoardType.HalfCenter); return g; }
  static void GameTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, So = PieceType.Soldier;

    // Board type switch: a HalfCenter setup gets an 8x4 board, the default position a Full one again.
    var g = G(null, I(So,0,0,R), I(Gn,7,3,K));
    C("LoadCustomBoard HalfCenter: 8x4 board", g.Board.Type == BoardType.HalfCenter && g.Board.Columns == 8 && g.Board.Rows == 4 && g.Board.GetAllPieces().Count == 2 && !g.CanSave);
    g.ResetBoardToDefault();
    C("ResetBoardToDefault after HalfCenter: Full board, 32 pieces", g.Board.Type == BoardType.Full && g.Board.GetAllPieces().Count == 32 && g.CanSave);

    FlipTests();
    HiddenCaptureTests();
    ShuffleTests();
    FaceUpStartTests();
    GameOverTests();
  }

  // Dark-chess game over: no pieces left, or no action (no move, nothing to flip) on one's turn.
  static void GameOverTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ch = PieceType.Chariot, So = PieceType.Soldier;
    int raised = 0;
    var g = G(null, I(Ch,1,1,R), I(So,2,1,K));
    g.GameOver += _ => raised++;
    C("game over: capturing the last enemy piece wins", g.TryMove(1,1,2,1) && g.IsGameOver && g.Winner == R && g.Result.Reason == GameOverReason.NoPiecesLeft
      && g.Result.Loser == K && raised == 1 && g.CurrentTurn == R && !g.TryMove(2,1,2,2));

    g = G(new Rules { CanCaptureHiddenPiece = true, IsCaptureHiddenPieceStrongerSuicide = true }, I(So,1,1,R), I(Ch,2,1,K, up:false), I(Gn,7,3,K));
    C("game over: the mover's last piece dies in a hidden capture -> mover loses", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenStrongerSuicide
      && g.IsGameOver && g.Winner == K && g.Result.Reason == GameOverReason.NoPiecesLeft);

    // Black Soldier (0,0) boxed in by red Chariots it cannot capture.
    PieceInfo[] Boxed(bool faceDownLeft) {
      var l = new List<PieceInfo> { I(So,0,0,K), I(Ch,1,0,R), I(Ch,0,1,R), I(Gn,7,3,R) };
      if (faceDownLeft) l.Add(I(So,5,0,R, up:false));
      return l.ToArray();
    }
    g = G(null, Boxed(false));
    C("game over: opponent with pieces but no action loses (Stalemate)", g.TryMove(7,3,7,2) && g.IsGameOver && g.Winner == R && g.Result.Reason == GameOverReason.Stalemate);
    g = G(null, Boxed(true));
    C("not over: a face-down piece left to flip is an action", g.TryMove(7,3,7,2) && !g.IsGameOver && g.CurrentTurn == K);
    g = G(null, Boxed(true));
    C("game over after a flip: Red flips the last face-down piece, Black is stuck", g.TryFlip(5,0) && g.IsGameOver && g.Winner == R && g.Result.Reason == GameOverReason.Stalemate);
    // Undo reopens an ended dark-chess game.
    g = G(null, I(Ch,1,1,R), I(So,2,1,K), I(So,7,3,K), I(Ch,7,1,R));
    bool played = g.TryMove(1,1,2,1) && !g.IsGameOver && g.TryMove(7,3,7,2) && g.TryMove(7,1,7,2) && g.IsGameOver && g.Winner == R;
    var u = g.Undo();
    C("undo reopens an ended dark-chess game", played && u.Count == 2 && !g.IsGameOver && g.Result == null && g.CurrentTurn == K
      && g.Board.GetPiece(7,3)?.Side == K && g.Board.GetPiece(7,1)?.Side == R && g.Moves.Count == 1);
  }

  // 明棋半盤 (IsHiddenChess off): all face up, nobody owns a colour until the first move;
  // while undecided, own/enemy follows the colours.
  static PieceInfo O(PieceType t, int x, int y, PieceColor c) => new PieceInfo(t, x, y, c, PlayerSide.None, true);
  static void FaceUpStartTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    var red = PieceColor.Red; var black = PieceColor.Black;
    PieceType Gn = PieceType.General, Ad = PieceType.Advisor, Ch = PieceType.Chariot, So = PieceType.Soldier;
    var mq = new Rules { IsHiddenChess = false };
    // Red Chariot (1,1) next to a black Soldier (2,1) and a red Soldier (1,0); the red Soldier
    // next to a black Advisor (0,0); a black General (5,3); a red Soldier (7,0).
    PieceInfo[] Pos() => new[] { O(Ch,1,1,red), O(So,2,1,black), O(So,1,0,red), O(Ad,0,0,black), O(Gn,5,3,black), O(So,7,0,red) };
    var g = G(mq, Pos());
    var ch = g.Board.GetPiece(1,1);
    C("明棋 start: undecided, either player may move", g.ColorOf(R) == PieceColor.None && g.Board.HasAnyLegalMove(R) && g.Board.HasAnyLegalMove(K) && g.Board.HasAnyAction(R));
    C("明棋 undecided: other colour is a target, same colour is not", ch.CanMoveTo(g.Board,2,1) && !ch.CanMoveTo(g.Board,1,0));
    C("明棋 undecided: rank still applies (Soldier cannot take Advisor)", !g.Board.GetPiece(1,0).CanMoveTo(g.Board,0,0));
    C("明棋 undecided: GetLegalMoves == CanMoveTo", Agree(g.Board));
    C("明棋 undecided: hanging by colour (black Soldier attacked by red Chariot)", g.HangingPieces.Contains(g.Board.GetPiece(2,1)));

    // Selection: same colour switches; an illegal target clears the selection.
    g.HandleClick(1,1); g.HandleClick(1,0);
    C("明棋 undecided: click same colour switches selection", g.SelectedPiece == g.Board.GetPiece(1,0) && g.Moves.Count == 0);
    g.HandleClick(0,0);
    C("明棋 undecided: click a stronger other-colour piece clears, no move", g.SelectedPiece == null && g.Moves.Count == 0 && g.ColorOf(R) == PieceColor.None);

    // First move a capture: select red Chariot, click black Soldier -> capture, Player1 red.
    var log = new Log(); new GameLogComposer(g).SetLog(log);
    g.HandleClick(1,1); g.HandleClick(2,1);
    C("明棋 first move captures: Player1 red, Player2 black, all owned", g.Moves.Count == 1 && g.LastMove.Kind == MoveKind.Move && g.LastMove.Side == R
      && g.LastMove.Captured?.Type == So && g.Board.GetPiece(2,1) == ch && g.ColorOf(R) == red && g.ColorOf(K) == black
      && AllOwned(g, red, R) && AllOwned(g, black, K) && g.CurrentTurn == K);
    C("明棋 first move: log lines", log.L.Contains("第1回合 紅：紅俥(1,1)→(2,1)，吃黑卒") && log.L.Any(l => l.StartsWith("(Faction)")));
    C("明棋 after the decision: Player2 cannot move red", !g.TryMove(7,0,7,1) && g.TryMove(5,3,5,2) && g.CurrentTurn == R);
    var u = g.Undo();
    var ps = g.Board.GetAllPieces();
    C("明棋 undo of the first move: undecided again, captured back", u.Count == 2 && g.Moves.Count == 0 && g.Board.Turn == 0 && g.CurrentTurn == R && ps.Count == 6
      && ps.All(p => p.Side == PlayerSide.None && p.CurrentInfo.IsFaceUp && p.History.Count == 1 && g.Board.GetPiece(p.X,p.Y) == p)
      && g.Board.GetPiece(1,1) == ch && g.Board.GetPiece(2,1)?.Type == So && g.ColorOf(R) == PieceColor.None);

    // First move with a black piece: Player1 plays black.
    C("明棋 first move black: Player1 black", g.TryMove(5,3,5,2) && g.ColorOf(R) == black && g.ColorOf(K) == red && AllOwned(g, black, R) && g.LastMove.Side == R);
    C("明棋: Player2 (red) moves red", g.TryMove(1,1,2,1) && g.LastMove.Side == K && g.CurrentTurn == R);

    // StartHalfCenter 明棋 (hiddenChess false): everything face up and unowned.
    var sg = new GameManager(mq);
    sg.StartHalfCenter(hiddenChess: false, HalfCenterDealer.Create());
    var all = sg.Board.GetAllPieces();
    C("StartHalfCenter 明棋: 32 face-up unowned pieces, Player1 to move", all.Count == 32 && all.All(p => p.CurrentInfo.IsFaceUp && p.Side == PlayerSide.None)
      && sg.CurrentTurn == R && sg.ColorOf(R) == PieceColor.None && sg.Board.HasAnyAction(R));
  }

  static void ShuffleTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    // Every square once; each colour a full set; all face down and unowned.
    bool FullSet(List<PieceInfo> ps, bool faceDown) {
      bool squares = ps.Count == 32 && ps.Select(p => (p.X, p.Y)).Distinct().Count() == 32 && ps.All(p => p.X >= 0 && p.X < 8 && p.Y >= 0 && p.Y < 4);
      bool sets = new[] { PieceColor.Red, PieceColor.Black }.All(c =>
        PieceConstants.HalfCenterPieceSet.All(e => ps.Count(p => p.Color == c && p.Type == e.type) == e.count) && ps.Count(p => p.Color == c) == 16);
      bool state = faceDown ? ps.All(p => !p.IsFaceUp && p.Side == PlayerSide.None)
                            : ps.All(p => p.IsFaceUp && p.Side == PlayerSide.None);
      return squares && sets && state;
    }
    var a = HalfCenterDealer.Deal(new Engine.Randomization.RandomTable(1000, 1));
    var b = HalfCenterDealer.Deal(new Engine.Randomization.RandomTable(1000, 2));
    var a2 = HalfCenterDealer.Deal(new Engine.Randomization.RandomTable(1000, 1));
    string Key(List<PieceInfo> ps) => string.Join(" ", ps.OrderBy(p => p.Y).ThenBy(p => p.X).Select(p => $"{p.Color}{p.Type}"));
    C("shuffle: full face-down set on all 32 squares", FullSet(a, true) && FullSet(b, true));
    C("shuffle: depends on the random source only", Key(a) == Key(a2) && Key(a) != Key(b));
    C("shuffle: face-up variant (明棋) is face up and unowned", FullSet(HalfCenterDealer.Deal(new Engine.Randomization.RandomTable(1000, 3), faceDown: false), false));

    var g = new GameManager(new Rules { CanCaptureHiddenPiece = true });
    g.StartHalfCenter(hiddenChess: true, HalfCenterDealer.Create());
    var ps = g.Board.GetAllPieces().Select(p => p.CurrentInfo).ToList();
    C("StartHalfCenter: shuffled face-down 8x4 game, Player1 to act, nothing decided", g.Board.Type == BoardType.HalfCenter && FullSet(ps, true)
      && g.CurrentTurn == R && g.Moves.Count == 0 && g.ColorOf(R) == PieceColor.None && g.HangingPieces.Count == 0 && !g.CanSave && g.InitialFen == null);
    C("StartHalfCenter: only flips possible", g.Board.HasAnyAction(R) && !g.Board.HasAnyLegalMove(R) && !g.TryMove(0,0,1,0));
    // Seeds: a fixed seed repeats its layout; different seeds (and the clock default) differ.
    string Layout(GameManager gm) => Key(gm.Board.GetAllPieces().Select(p => p.CurrentInfo).ToList());
    var s1 = new GameManager(); s1.StartHalfCenter(true, HalfCenterDealer.Create(7));
    var s2 = new GameManager(); s2.StartHalfCenter(true, HalfCenterDealer.Create(7));
    var s3 = new GameManager(); s3.StartHalfCenter(true, HalfCenterDealer.Create(8));
    C("StartHalfCenter: same seed same layout, other seed other layout", Layout(s1) == Layout(s2) && Layout(s1) != Layout(s3));
    var layouts = new HashSet<string>();
    for (int i = 0; i < 5; i++) { var t = new GameManager(); t.StartHalfCenter(true, HalfCenterDealer.Create()); layouts.Add(Layout(t)); System.Threading.Thread.Sleep(20); }
    C("StartHalfCenter: clock-seeded games differ", layouts.Count > 1);
    // hiddenChess picks the kind (暗棋半盤 / 明棋半盤); the kind's default rules are not changed.
    var hv = new GameManager();
    hv.StartHalfCenter(hiddenChess: false, HalfCenterDealer.Create());
    C("StartHalfCenter(hiddenChess: false, HalfCenterDealer.Create()): 明棋 game, default rules untouched", hv.Rules.IsHiddenChess == false && hv.Rules != hv.DefaultRulesFor(GameKind.OpenHalf) && hv.DefaultRulesFor(GameKind.OpenHalf).IsHiddenChess == new Rules().IsHiddenChess
      && hv.Board.GetAllPieces().All(p => p.CurrentInfo.IsFaceUp));
    hv.StartHalfCenter(hiddenChess: true, HalfCenterDealer.Create());
    C("StartHalfCenter(hiddenChess: true, HalfCenterDealer.Create()): 暗棋 game", hv.Rules.IsHiddenChess && hv.Board.GetAllPieces().All(p => !p.CurrentInfo.IsFaceUp));
    hv.ResetBoardToDefault();
    C("ResetBoardToDefault after 明棋 override: default rules again (own copy)", hv.Rules != hv.DefaultRulesFor(GameKind.Traditional) && hv.Rules.IsHiddenChess == hv.DefaultRulesFor(GameKind.Traditional).IsHiddenChess && hv.Board.Type == BoardType.Full);
    g.HandleClick(4,2);
    var flipped = g.Board.GetPiece(4,2);
    C("StartHalfCenter: first flip decides", flipped.CurrentInfo.IsFaceUp && g.ColorOf(R) == flipped.Color && flipped.Side == R && g.CurrentTurn == K);
  }

  static void HiddenCaptureTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ad = PieceType.Advisor, Ch = PieceType.Chariot, Ca = PieceType.Cannon, So = PieceType.Soldier;
    Rules On(bool suicide) => new Rules { CanCaptureHiddenPiece = true, IsCaptureHiddenPieceStrongerSuicide = suicide };
    bool Up(GameManager g, int x, int y) => g.Board.GetPiece(x,y) != null && g.Board.GetPiece(x,y).CurrentInfo.IsFaceUp;
    // Red Chariot (1,1) face up, ringed by face-down pieces: own Soldier (2,1), black Soldier (1,0),
    // black Chariot (0,1), black Advisor (1,2). Black General (7,3) face up, to answer with.
    PieceInfo[] Ring() => new[] { I(Ch,1,1,R), I(So,2,1,R, up:false), I(So,1,0,K, up:false), I(Ch,0,1,K, up:false), I(Ad,1,2,K, up:false), I(Gn,7,3,K) };
    // A round: the hidden capture, Black's reply, then Undo; returns whether everything is back.
    bool UndoBack(GameManager g) {
      g.TryMove(7,3,7,2);
      var u = g.Undo();
      var ps = g.Board.GetAllPieces();
      return u.Count == 2 && g.Moves.Count == 0 && g.Board.Turn == 0 && g.CurrentTurn == R && ps.Count == 6
        && g.Board.GetPiece(1,1)?.Type == Ch && Up(g,1,1) && Up(g,7,3)
        && ps.Where(p => p.X != 1 || p.Y != 1).Where(p => p.Type != Gn).All(p => !p.CurrentInfo.IsFaceUp)
        && ps.All(p => p.History.Count == 1) && ps.All(p => g.Board.GetPiece(p.X,p.Y) == p);
    }

    // Own piece: the mover returns, the target is flipped, the turn is used.
    var g = G(On(true), Ring());
    var log = new Log(); new GameLogComposer(g).SetLog(log);
    C("暗吃 own piece: legal attempt", g.TryMove(1,1,2,1));
    C("暗吃 own piece: mover stays, target face up, turn used", g.LastMove.Kind == MoveKind.HiddenOwnPiece && g.Board.GetPiece(1,1)?.Type == Ch && Up(g,2,1)
      && g.Board.GetPiece(2,1).Side == R && g.CurrentTurn == K && g.LastMove.Captured == null && g.Board.GetAllPieces().Count == 6);
    C("暗吃 own piece: log line", log.L.Contains("第1回合 紅：紅俥(1,1)暗吃(2,1)，翻出紅兵（己方），退回原位"));
    C("暗吃 own piece: undo restores it face down", UndoBack(g));

    // Enemy weaker: a normal capture.
    g = G(On(true), Ring()); new GameLogComposer(g).SetLog(log = new Log());
    C("暗吃 weaker enemy: captured", g.TryMove(1,1,1,0) && g.LastMove.Kind == MoveKind.HiddenCapture && g.Board.GetPiece(1,0)?.Type == Ch && g.Board.GetPiece(1,1) == null
      && g.LastMove.Captured?.Type == So && g.LastMove.Captured.IsFaceUp && g.Board.GetAllPieces().Count == 5 && g.CurrentTurn == K);
    C("暗吃 weaker enemy: log line", log.L.Contains("第1回合 紅：紅俥(1,1)暗吃(1,0)，翻出黑卒，吃掉"));
    C("暗吃 weaker enemy: undo restores both", UndoBack(g));

    // Equal rank: a plain capture.
    g = G(On(true), Ring());
    C("暗吃 equal enemy: captured", g.TryMove(1,1,0,1) && g.LastMove.Kind == MoveKind.HiddenCapture && g.Board.GetPiece(0,1)?.Side == R && g.Board.GetAllPieces().Count == 5);

    // Stronger enemy, suicide on: the mover dies, the target stays face up.
    g = G(On(true), Ring()); new GameLogComposer(g).SetLog(log = new Log());
    C("暗吃 stronger, suicide on: mover dies", g.TryMove(1,1,1,2) && g.LastMove.Kind == MoveKind.HiddenStrongerSuicide && g.Board.GetPiece(1,1) == null
      && Up(g,1,2) && g.Board.GetPiece(1,2).Type == Ad && g.Board.GetAllPieces().Count == 5 && g.CurrentTurn == K);
    C("暗吃 stronger, suicide on: log line", log.L.Contains("第1回合 紅：紅俥(1,1)暗吃(1,2)，翻出黑士（吃不了），紅俥陣亡"));
    C("暗吃 stronger, suicide on: undo brings the mover back", UndoBack(g));

    // Stronger enemy, suicide off: the mover returns, the target stays face up.
    g = G(On(false), Ring());
    C("暗吃 stronger, suicide off: mover returns", g.TryMove(1,1,1,2) && g.LastMove.Kind == MoveKind.HiddenStrongerReturn && g.Board.GetPiece(1,1)?.Type == Ch
      && Up(g,1,2) && g.Board.GetAllPieces().Count == 6 && g.CurrentTurn == K);
    C("暗吃 stronger, suicide off: undo", UndoBack(g));

    // Soldier/General pair: a Soldier takes a hidden General; a General cannot take a hidden Soldier.
    g = G(On(false), I(So,1,1,R), I(Gn,2,1,K, up:false), I(Gn,7,3,K));
    C("暗吃 soldier onto hidden General: captured", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenCapture && g.Board.GetPiece(2,1)?.Type == So);
    g = G(On(false), I(Gn,1,1,R), I(So,2,1,K, up:false), I(Gn,7,3,K));
    C("暗吃 General onto hidden Soldier: not captured (returns)", g.TryMove(1,1,2,1) && g.LastMove.Kind == MoveKind.HiddenStrongerReturn && g.Board.GetPiece(1,1)?.Type == Gn && Up(g,2,1));

    // Cannon jump onto a hidden piece: own -> returns + flipped; enemy -> captured regardless of rank.
    g = G(On(true), I(Ca,0,0,R), I(So,1,0,K), I(Ch,3,0,R, up:false), I(Gn,7,3,K));
    C("暗吃 cannon jump onto own hidden piece: returns, flipped", g.TryMove(0,0,3,0) && g.LastMove.Kind == MoveKind.HiddenOwnPiece && g.Board.GetPiece(0,0)?.Type == Ca && Up(g,3,0));
    g = G(On(true), I(Ca,0,0,R), I(So,1,0,K), I(Gn,3,0,K, up:false), I(Gn,7,3,K));
    C("暗吃 cannon jump onto hidden enemy General: captured", g.TryMove(0,0,3,0) && g.LastMove.Kind == MoveKind.HiddenCapture && g.Board.GetPiece(3,0)?.Type == Ca && g.Board.GetPiece(0,0) == null);

    // 暗吃 off: moving onto a face-down piece is refused; clicking it with a selection drops the selection.
    g = G(new Rules { CanCaptureHiddenPiece = false }, Ring());
    C("暗吃 off: refused", !g.TryMove(1,1,1,0) && g.Moves.Count == 0);
    g.HandleClick(1,1); g.HandleClick(1,0);
    C("暗吃 off: click onto face-down with a selection: nothing happens", g.SelectedPiece == null && g.Moves.Count == 0 && !Up(g,1,0) && g.CurrentTurn == R);
    // With 暗吃 on, the same clicks are a hidden capture.
    g = G(On(true), Ring());
    g.HandleClick(1,1); g.HandleClick(1,0);
    C("暗吃 on: select + click face-down = hidden capture", g.Moves.Count == 1 && g.LastMove.Kind == MoveKind.HiddenCapture && g.SelectedPiece == null);
  }

  class Log : IGameLog { public List<string> L = new(); public void AddMessage(string m) => L.Add(m); }
  // Face-down piece with no owner yet (before the first flip).
  static PieceInfo U(PieceType t, int x, int y, PieceColor c) => new PieceInfo(t, x, y, c, PlayerSide.None, false);
  static PieceInfo[] Undecided() => new[] {
    U(PieceType.Chariot,0,0,PieceColor.Red), U(PieceType.Soldier,1,0,PieceColor.Black), U(PieceType.General,2,0,PieceColor.Red),
    U(PieceType.Cannon,3,0,PieceColor.Black), U(PieceType.Horse,0,1,PieceColor.Black), U(PieceType.Advisor,1,1,PieceColor.Red),
  };
  static bool AllOwned(GameManager g, PieceColor c, PlayerSide s) => g.Board.GetAllPieces().Where(p => p.Color == c).All(p => p.Side == s);

  static void FlipTests() {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    var red = PieceColor.Red; var black = PieceColor.Black;

    // Fully face-down start: nobody owns a colour, the only action is a flip.
    var g = G(null, Undecided());
    C("start: no faction decided", g.ColorOf(R) == PieceColor.None && g.ColorOf(K) == PieceColor.None && g.Board.GetAllPieces().All(p => p.Side == PlayerSide.None));
    C("start: flipping counts as an action, no face-down piece has a move", g.Board.HasAnyAction(R) && g.Board.HasAnyAction(K) && !g.Board.HasAnyLegalMove(R) && !g.Board.HasAnyLegalMove(PlayerSide.None));

    // Player1 flips a red piece: Player1 plays red, Player2 black; the flip uses the turn.
    var log = new Log(); new GameLogComposer(g).SetLog(log);
    g.HandleClick(0,0);
    var m = g.LastMove;
    C("flip uses the turn: turn to Player2, one record, board turn 1", g.CurrentTurn == K && g.Moves.Count == 1 && g.Board.Turn == 1 && g.SelectedPiece == null);
    C("flip record: Kind Flip, mover Player1, revealed red Chariot", m.Kind == MoveKind.Flip && m.Side == R && m.FromX == 0 && m.ToX == 0 && m.Revealed.Type == PieceType.Chariot && m.Revealed.IsFaceUp && !m.Piece.IsFaceUp && m.Notation == null);
    C("first flip red: Player1 red, Player2 black, every piece owned", g.ColorOf(R) == red && g.ColorOf(K) == black && AllOwned(g, red, R) && AllOwned(g, black, K));
    C("flip log line", log.L.Contains("第1回合 紅：翻開(0,0) 紅俥") && log.L.Any(l => l.StartsWith("(Faction)")));
    C("click log never names a face-down piece", !log.L.Any(l => l.Contains("on: Chariot") || l.Contains("on: Soldier")));

    // Player2 clicks its own face-down black Soldier: flipped, not selected.
    g.HandleClick(1,0);
    C("own face-down piece is flipped, not selected", g.SelectedPiece == null && g.Board.GetPiece(1,0).CurrentInfo.IsFaceUp && g.CurrentTurn == R && g.Moves.Count == 2);
    C("later flip keeps factions", g.ColorOf(R) == red && g.LastMove.Side == K && log.L.Contains("第1回合 黑：翻開(1,0) 黑卒"));

    // Undo the round: both flips and the faction decision are taken back.
    var undone = g.Undo();
    C("undo of the first flip: all face down, no faction, Player1 to move", undone.Count == 2 && g.Moves.Count == 0 && g.Board.Turn == 0 && g.CurrentTurn == R
      && g.Board.GetAllPieces().All(p => !p.CurrentInfo.IsFaceUp && p.Side == PlayerSide.None && p.History.Count == 1)
      && g.ColorOf(R) == PieceColor.None && g.Board.GetAllPieces().Count == 6);

    // The other way round: Player1 flips a black piece -> Player1 black, Player2 red.
    g.HandleClick(1,0);
    C("first flip black: Player1 black, Player2 red", g.ColorOf(R) == black && g.ColorOf(K) == red && AllOwned(g, black, R) && AllOwned(g, red, K) && g.CurrentTurn == K);
    // Player2 (red) cannot select or move a face-down red piece; TryMove refuses it too.
    C("face-down own piece: TryMove refused", !g.TryMove(2,0,2,1) && !g.TryMove(1,1,2,1) && g.Moves.Count == 1);
    g.HandleClick(0,0);   // Player2 flips its red Chariot
    g.HandleClick(1,0);   // Player1 selects its face-up black Soldier
    C("face-up own piece is selectable", g.SelectedPiece == g.Board.GetPiece(1,0));
    g.HandleClick(0,1);   // ... then clicks its own face-down Horse (暗吃 off): no switch, no move
    C("selection never switches to a face-down own piece", g.SelectedPiece == null && g.Moves.Count == 2 && !g.Board.GetPiece(0,1).CurrentInfo.IsFaceUp && g.CurrentTurn == R);
    g.HandleClick(2,0); g.HandleClick(3,0);   // two more flips (Player1, Player2)
    g.Undo();
    C("undo of later flips keeps the first flip's factions", g.Moves.Count == 2 && g.ColorOf(R) == black && AllOwned(g, black, R)
      && !g.Board.GetPiece(2,0).CurrentInfo.IsFaceUp && !g.Board.GetPiece(3,0).CurrentInfo.IsFaceUp && g.Board.GetPiece(0,0).CurrentInfo.IsFaceUp && g.CurrentTurn == R);

    // TryFlip: refused on a face-up piece and off the dark-chess board.
    g = G(null, Undecided());
    C("TryFlip flips and uses the turn", g.TryFlip(3,0) && g.CurrentTurn == K && g.ColorOf(R) == black && !g.TryFlip(3,0));
    var full = new GameManager();
    C("TryFlip refused on the Full board", !full.TryFlip(0,0) && full.Moves.Count == 0);
  }
}
