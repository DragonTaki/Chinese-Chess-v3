using Chinese_Chess_v3.Game.Application.GameLog;
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
static class TacticalTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s, true);
  class Log : IGameLog { public List<string> L = new(); public void AddMessage(string m) => L.Add(m); }
  // Plays one red move from a custom position; returns the raised events (null if not raised).
  static List<TacticalEvent> Play(out GameManager g, out Log log, int fx, int fy, int tx, int ty, params PieceInfo[] ps) {
    g = new GameManager(); log = new Log(); new GameLogComposer(g).SetLog(log);
    g.LoadCustomBoard(new List<PieceInfo>(ps));
    List<TacticalEvent> got = null; int raised = 0;
    g.TacticalEvents += e => { got = e.ToList(); raised++; };
    bool ok = g.TryMove(fx, fy, tx, ty);
    if (!ok) Console.WriteLine($"  !! move ({fx},{fy})->({tx},{ty}) rejected");
    if (raised > 1) Console.WriteLine("  !! raised more than once");
    return got;
  }
  static List<TacticalEvent> Play(int fx, int fy, int tx, int ty, params PieceInfo[] ps) => Play(out _, out _, fx, fy, tx, ty, ps);
  static string S(List<TacticalEvent> e) => e == null ? "(none)" : string.Join(",", e.Select(x => x.Type));
  static bool Has(List<TacticalEvent> e, TacticalEventType t) => e != null && e.Any(x => x.Type == t);
  static TacticalEvent Get(List<TacticalEvent> e, TacticalEventType t) => e?.FirstOrDefault(x => x.Type == t);
  static bool Sorted(List<TacticalEvent> e) { for (int i = 1; i < e.Count; i++) if (e[i-1].Type > e[i].Type) return false; return true; }
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    PieceType Gn = PieceType.General, Ch = PieceType.Chariot, So = PieceType.Soldier, Ho = PieceType.Horse, Ca = PieceType.Cannon;
    List<TacticalEvent> e;

    // --- Check (將軍) ---
    e = Play(out var g, out var log, 0,5,0,0, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R));
    C("check: only Check: " + S(e), e != null && e.Count == 1 && e[0].Type == TacticalEventType.Check && e[0].Mover == R && e[0].Pieces.Count == 1 && e[0].Pieces[0].X == 0 && e[0].Pieces[0].Y == 0);
    C("check: log line with Chinese name", log.L.Any(l => l.StartsWith("(Tactic) 將軍 [Check] Player1 Chariot (0,5)->(0,0)")));
    C("check: raised after turn switch", g.CurrentTurn == K && g.IsInCheck);
    e = Play(out g, out log, 0,5,0,4, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R));
    C("quiet move: no event, no log line: " + S(e), e == null && !log.L.Any(l => l.StartsWith("(Tactic)")));

    // --- Checkmate (絕殺) ---
    e = Play(out g, out log, 0,5,0,0, I(Gn,4,9,R), I(Ch,0,5,R), I(Ch,8,1,R), I(Gn,3,0,K));
    C("checkmate: Checkmate first, no Check: " + S(e), e != null && e[0].Type == TacticalEventType.Checkmate && !Has(e, TacticalEventType.Check) && !Has(e, TacticalEventType.Stalemate) && g.IsGameOver);
    C("checkmate: no forking/trapped on mate: " + S(e), !Has(e, TacticalEventType.ForkingCheckChariot) && !Has(e, TacticalEventType.TrappedChariot));

    // --- Stalemate (困斃) ---
    e = Play(0,7,0,6, I(Gn,5,9,R), I(Ch,8,1,R), I(Ch,4,6,R), I(Gn,3,0,K), I(Ch,0,7,R));
    C("stalemate: Stalemate, no check events: " + S(e), e != null && e.Count == 1 && e[0].Type == TacticalEventType.Stalemate && e[0].Pieces.Count == 0);

    // --- Captures (吃車/吃馬/吃炮) ---
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ch,0,2,K));
    var cap = Get(e, TacticalEventType.CaptureChariot);
    C("capture chariot: " + S(e), cap != null && cap.Pieces.Count == 1 && cap.Pieces[0].Type == Ch && cap.Pieces[0].Side == K && cap.Move.Captured.Type == Ch);
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,0,2,K));
    C("capture horse: " + S(e), Has(e, TacticalEventType.CaptureHorse) && !Has(e, TacticalEventType.CaptureChariot));
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ca,0,2,K));
    C("capture cannon: " + S(e), Has(e, TacticalEventType.CaptureCannon));
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(So,0,2,K));
    C("capture soldier: no capture event: " + S(e), e == null);

    // --- 閃擊 (newly threatened chariot) ---
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ch,8,2,K));
    var th = Get(e, TacticalEventType.ChariotThreat);
    C("閃擊: chariot newly attacked: " + S(e), th != null && th.Pieces.Count == 1 && th.Pieces[0].X == 8 && th.Pieces[0].Y == 2);
    e = Play(0,2,1,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,2,R), I(Ch,8,2,K));
    C("閃擊: already attacked before -> none: " + S(e), !Has(e, TacticalEventType.ChariotThreat));
    e = Play(0,5,0,2, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ho,8,2,K));
    C("閃擊: newly attacked horse -> none: " + S(e), !Has(e, TacticalEventType.ChariotThreat));

    // --- 捉雙 (two majors newly hanging) ---
    // Red horse (3,6)->(4,4) forks the black chariot (2,3) and cannon (6,5), both undefended.
    e = Play(3,6,4,4, I(Gn,4,9,R), I(Gn,3,0,K), I(Ho,3,6,R), I(Ch,2,3,K), I(Ca,6,5,K));
    var da = Get(e, TacticalEventType.DoubleAttack);
    C("捉雙: horse forks chariot + cannon: " + S(e), da != null && da.Pieces.Count == 2 && da.Pieces.Any(p => p.Type == Ch) && da.Pieces.Any(p => p.Type == Ca) && Has(e, TacticalEventType.ChariotThreat));
    e = Play(3,6,4,4, I(Gn,4,9,R), I(Gn,3,0,K), I(Ho,3,6,R), I(Ch,2,3,K));
    C("捉雙: only one target -> none: " + S(e), !Has(e, TacticalEventType.DoubleAttack));
    e = Play(3,6,4,4, I(Gn,4,9,R), I(Gn,3,0,K), I(Ho,3,6,R), I(Ch,2,3,K), I(Ca,6,5,K), I(Ho,7,3,K));
    C("捉雙: one target defended -> none: " + S(e), !Has(e, TacticalEventType.DoubleAttack));

    // --- 閃將 (discovered check) ---
    // Red horse (3,3) leaves file 3 and uncovers the red chariot (3,5).
    e = Play(3,3,1,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ch,3,5,R), I(Ho,3,3,R));
    C("閃將: chariot line opened: " + S(e), Has(e, TacticalEventType.DiscoveredCheck) && Has(e, TacticalEventType.Check) && !Has(e, TacticalEventType.DoubleCheck));
    // Red soldier (2,1) steps off the horse's leg; the horse (2,2) now checks.
    e = Play(2,1,1,1, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,2,2,R), I(So,2,1,R));
    C("閃將: horse leg opened: " + S(e), Has(e, TacticalEventType.DiscoveredCheck));
    // Red horse moves onto the cannon's file as its screen: check, but not discovered.
    e = Play(1,2,3,3, I(Gn,5,9,R), I(Gn,3,0,K), I(Ca,3,5,R), I(Ho,1,2,R));
    C("閃將: cannon screen placed -> Check only: " + S(e), Has(e, TacticalEventType.Check) && !Has(e, TacticalEventType.DiscoveredCheck));
    e = Play(0,5,0,0, I(Gn,4,9,R), I(Gn,3,0,K), I(Ch,0,5,R));
    C("閃將: direct check -> none: " + S(e), !Has(e, TacticalEventType.DiscoveredCheck));

    // --- 雙將 (double check) ---
    // Red horse (3,2)->(1,1) checks and uncovers the chariot (3,5).
    e = Play(3,2,1,1, I(Gn,5,9,R), I(Gn,3,0,K), I(Ch,3,5,R), I(Ho,3,2,R));
    var dc = Get(e, TacticalEventType.DoubleCheck);
    C("雙將: horse + chariot: " + S(e), dc != null && dc.Pieces.Count == 2 && Has(e, TacticalEventType.Check) && !Has(e, TacticalEventType.DiscoveredCheck));
    C("event order is enum order: " + S(e), Sorted(e));
    e = Play(3,3,1,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ch,3,5,R), I(Ho,3,3,R));
    C("雙將: single checker -> none: " + S(e), !Has(e, TacticalEventType.DoubleCheck));

    // --- 抽車 (forking check) ---
    // Red horse (5,4)->(4,2) checks the General (3,0) and attacks the chariot (6,3).
    e = Play(5,4,4,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,5,4,R), I(Ch,6,3,K));
    var fk = Get(e, TacticalEventType.ForkingCheckChariot);
    C("抽車: horse check + chariot: " + S(e), fk != null && fk.Pieces.Count == 1 && fk.Pieces[0].X == 6 && fk.Pieces[0].Y == 3 && Has(e, TacticalEventType.Check) && Sorted(e));
    // A black chariot on rank 2 can capture the checking horse -> not every reply loses the chariot.
    e = Play(5,4,4,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,5,4,R), I(Ch,6,3,K), I(Ch,0,2,K));
    C("抽車: checker can be captured -> none: " + S(e), Has(e, TacticalEventType.Check) && !Has(e, TacticalEventType.ForkingCheckChariot));
    // Same fork against a cannon -> 抽炮; against a horse -> 抽馬; chariot wins over cannon.
    e = Play(5,4,4,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,5,4,R), I(Ca,6,3,K));
    C("抽炮: " + S(e), Has(e, TacticalEventType.ForkingCheckCannon) && !Has(e, TacticalEventType.ForkingCheckChariot));
    // (the black horse's leg (5,3) is blocked, so it cannot take the checking horse back)
    e = Play(3,4,4,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,3,4,R), I(Ho,6,3,K), I(So,5,3,K));
    C("抽馬: " + S(e), Has(e, TacticalEventType.ForkingCheckHorse));
    e = Play(5,4,4,2, I(Gn,5,9,R), I(Gn,3,0,K), I(Ho,5,4,R), I(Ch,6,3,K), I(Ca,6,1,K));
    C("抽車 preferred over 抽炮: " + S(e), Has(e, TacticalEventType.ForkingCheckChariot) && !Has(e, TacticalEventType.ForkingCheckCannon) && !Has(e, TacticalEventType.ForkingCheckHorse));
    e = Play(0,5,0,4, I(Gn,5,9,R), I(Gn,3,0,K), I(Ch,0,5,R), I(Ch,8,4,K));
    C("抽車: no check -> none: " + S(e), !Has(e, TacticalEventType.ForkingCheckChariot));

    // --- 打死車 (trapped chariot, cannon only) ---
    // Black chariot (0,0) boxed in by its own soldiers; red cannon (2,5)->(0,5) attacks it
    // through the (0,1) soldier, and every black reply leaves it capturable.
    var trapPos = new[] { I(Gn,5,9,R), I(Gn,3,0,K), I(Ca,2,5,R), I(Ch,0,0,K), I(So,1,0,K), I(So,0,1,K) };
    e = Play(2,5,0,5, trapPos);
    var tr = Get(e, TacticalEventType.TrappedChariot);
    C("打死車: boxed chariot: " + S(e), tr != null && tr.Pieces.Count == 1 && tr.Pieces[0].X == 0 && tr.Pieces[0].Y == 0);
    // A black cannon (8,5) can take the red cannon through the red soldier (4,5).
    e = Play(2,5,0,5, trapPos.Concat(new[] { I(Ca,8,5,K), I(So,4,5,R) }).ToArray());
    C("打死車: attacker can be captured -> none: " + S(e), !Has(e, TacticalEventType.TrappedChariot) && Has(e, TacticalEventType.ChariotThreat));
    // Already trapped before the move (cannon already on (0,5)): a quiet red move does not
    // report it again (author decision 2026-10-02: only newly caused).
    e = Play(5,9,4,9, I(Gn,5,9,R), I(Gn,3,0,K), I(Ca,0,5,R), I(Ch,0,0,K), I(So,1,0,K), I(So,0,1,K));
    C("打死車: already trapped -> not reported again: " + S(e), !Has(e, TacticalEventType.TrappedChariot));
    // Chariots instead: red chariot (5,3)->(0,3) attacks the black chariot (0,0); every
    // reply leaves it capturable by a red chariot ((8,3) recaptures on (0,3)) - not 打死車.
    e = Play(5,3,0,3, I(Gn,5,9,R), I(Gn,3,0,K), I(Ch,5,3,R), I(Ch,8,3,R), I(Ch,0,0,K), I(So,1,0,K));
    C("打死車: chariot attacker -> none: " + S(e), !Has(e, TacticalEventType.TrappedChariot));

    // --- pure API: board untouched, dark chess empty ---
    var b = new Board(); b.Initialize(new List<PieceInfo>(trapPos));
    var snap = TacticalAnalysis.TakeSnapshot(b, R);
    b.AdvanceTurn(); b.MovePiece(2,5,0,5);
    var mv = new MoveRecord(b.GetPiece(0,5).CurrentInfo.Clone(), 2,5,0,5, null);
    int n = b.GetAllPieces().Count; var hist = b.GetPiece(0,0).History.Count;
    var pe = TacticalAnalysis.Analyze(b, mv, snap);
    C("pure Analyze: same result, board intact: " + S(pe), pe.Any(x => x.Type == TacticalEventType.TrappedChariot) && b.GetAllPieces().Count == n && b.GetPiece(0,0).Type == Ch && b.GetPiece(0,5).Type == Ca && b.GetPiece(0,0).History.Count == hist && b.GetPiece(0,1).Y == 1);
    var hb = new Board(BoardType.HalfCenter); hb.Initialize(new List<PieceInfo>());
    C("no check rules -> no events", TacticalAnalysis.Analyze(hb, mv, TacticalAnalysis.TakeSnapshot(hb, R)).Count == 0);

    // --- normal opening play: 炮二平五 is not a tactic ---
    var og = new GameManager(); int raised = 0; og.TacticalEvents += _ => raised++;
    og.TryMove(7,7,4,7);
    C("opening central cannon: no event", raised == 0);
    // Opening 1. cannon takes horse (炮打馬): 吃馬 raised.
    og = new GameManager(); List<TacticalEvent> oe = null; og.TacticalEvents += x => oe = x.ToList();
    og.TryMove(1,7,1,0);
    C("opening cannon takes horse: 吃馬: " + S(oe), Has(oe, TacticalEventType.CaptureHorse));
    var sw = System.Diagnostics.Stopwatch.StartNew();
    for (int i = 0; i < 20; i++) { var pg = new GameManager(); pg.TryMove(7,7,4,7); pg.TryMove(7,0,6,2); pg.TryMove(4,7,4,3); }
    Console.WriteLine($"  timing: {sw.ElapsedMilliseconds / 60.0:F2} ms per move (incl. GameManager bookkeeping)");
    f += F;
  }
}
