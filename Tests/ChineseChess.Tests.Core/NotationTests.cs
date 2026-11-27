using Chinese_Chess_v3.Game.Application.GameLog;
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Notation;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// Move list (GameManager.Moves / MoveRecord), standard Chinese notation and ICCS.
static class NotationTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static void Eq(string n, string expected, string got) {
    bool ok = expected == got;
    Console.WriteLine((ok ? "PASS " : "FAIL ") + n + (ok ? "" : $"  (expected {expected}, got {got ?? "null"})"));
    if (!ok) F++;
  }
  const PlayerSide R = PlayerSide.Player1, K = PlayerSide.Player2;
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == R ? PieceColor.Red : PieceColor.Black, s, true);
  class Log : IGameLog { public List<string> L = new(); public void AddMessage(string m) => L.Add(m); }
  // Notation of the move (fx,fy)->(tx,ty) in a position (both generals added unless given).
  static string N(int fx, int fy, int tx, int ty, params PieceInfo[] ps) {
    var list = new List<PieceInfo>(ps);
    if (!list.Any(p => p.Type == PieceType.General && p.Side == R)) list.Add(I(PieceType.General, 4, 9, R));
    if (!list.Any(p => p.Type == PieceType.General && p.Side == K)) list.Add(I(PieceType.General, 4, 0, K));
    return ChineseMoveNotation.Format(list, fx, fy, tx, ty);
  }

  public static void Run(ref int f) {
    // --- Opening from the spec page (ICCS + notation pairs), played through GameManager ---
    var opening = new (string iccs, string zh)[] {
      ("h2e2", "炮二平五"), ("h7e7", "砲８平５"),
      ("e2e6", "炮五進四"), ("d9e8", "士４進５"),
      ("h0g2", "傌二進三"), ("h9g7", "馬８進７"),
      ("b2e2", "炮八平五"), ("b9c7", "馬２進３"),
      ("e6e4", "前炮退二"), ("i9h9", "車９平８"),
    };
    var gm = new GameManager(); var log = new Log(); new GameLogComposer(gm).SetLog(log);
    int recorded = 0; MoveRecord lastEvent = null;
    gm.MoveRecorded += m => { recorded++; lastEvent = m; };
    bool allLegal = true;
    foreach (var (iccs, _) in opening) {
      var mv = IccsMove.Parse(iccs);
      if (!gm.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY)) { allLegal = false; Console.WriteLine($"  !! {iccs} rejected"); break; }
    }
    C("opening: all 10 moves legal", allLegal);
    C("opening: Moves has 10 records, MoveRecorded raised 10x, last == LastMove", gm.Moves.Count == 10 && recorded == 10 && lastEvent == gm.LastMove && gm.Moves[9] == gm.LastMove);
    for (int i = 0; i < gm.Moves.Count && i < opening.Length; i++) {
      var m = gm.Moves[i];
      Eq($"opening ply {i + 1}: notation", opening[i].zh, m.Notation);
      Eq($"opening ply {i + 1}: ICCS", opening[i].iccs, m.Iccs);
    }
    C("opening: ply 1..10, move numbers 1,1,2,2,...,5,5, sides alternate",
      gm.Moves.Select((m, i) => m.Ply == i + 1 && m.MoveNumber == i / 2 + 1 && m.Side == (i % 2 == 0 ? R : K)).All(x => x));
    C("opening: 炮五進四 captures a black soldier and gives check; 炮二平五 no check",
      gm.Moves[2].Captured?.Type == PieceType.Soldier && gm.Moves[2].Captured.Side == K && gm.Moves[2].GivesCheck && !gm.Moves[0].GivesCheck && gm.Moves[0].Captured == null);
    C("opening: record carries type/color/from", gm.Moves[4].Type == PieceType.Horse && gm.Moves[4].Color == PieceColor.Red && gm.Moves[4].FromX == 7 && gm.Moves[4].FromY == 9);
    var zhLines = log.L.Where(l => l.StartsWith("第")).ToList();
    C("log: one notation line per move", zhLines.Count == 10);
    Eq("log line format (red)", "第1回合 紅：炮二平五", zhLines.ElementAtOrDefault(0));
    Eq("log line format (black)", "第1回合 黑：砲８平５", zhLines.ElementAtOrDefault(1));
    Eq("log line move 5 black", "第5回合 黑：車９平８", zhLines.ElementAtOrDefault(9));
    C("log: debug move lines kept", log.L.Count(l => l.StartsWith("(Action) Moved")) == 10);
    int moved = log.L.FindIndex(l => l.StartsWith("(Action) Moved"));
    C("log: notation line right after the first (Action) Moved line", moved >= 0 && log.L[moved + 1] == "第1回合 紅：炮二平五");
    C("Moves is read-only", !(gm.Moves is List<MoveRecord>) && gm.Moves is System.Collections.Generic.ICollection<MoveRecord> col && col.IsReadOnly);
    // ICCS round trip on the recorded moves.
    C("ICCS round trip on recorded moves", gm.Moves.All(m => IccsMove.Parse(m.Iccs) == new IccsMove(m.FromX, m.FromY, m.ToX, m.ToY)));
    bool squares = true;
    for (int x = 0; x < 9; x++) for (int y = 0; y < 10; y++) {
      string s = IccsMove.FormatSquare(x, y);
      if (!IccsMove.TryParseSquare(s[0], s[1], out int px, out int py) || px != x || py != y) squares = false;
    }
    C("ICCS round trip: all 90 squares", squares);
    Eq("ICCS writer: (7,7)->(4,7)", "h2e2", new IccsMove(7, 7, 4, 7).ToString());
    C("ICCS parse of H2-E2 == h2e2", IccsMove.Parse("H2-E2") == IccsMove.Parse("h2e2"));

    // --- Reset on new game / endgame ---
    gm.ResetBoardToDefault();
    C("new game: Moves empty, LastMove null", gm.Moves.Count == 0 && gm.LastMove == null && gm.ColorOf(R) == PieceColor.Red);
    gm.TryMove(7, 7, 4, 7);
    gm.ClearBoard();
    C("clear board: Moves empty", gm.Moves.Count == 0);

    // --- Black moves first (endgame-style): numbering like PGN ---
    var g2 = new GameManager(); var log2 = new Log(); new GameLogComposer(g2).SetLog(log2);
    g2.LoadCustomBoard(new List<PieceInfo> {
      I(PieceType.General, 4, 9, R), I(PieceType.General, 3, 0, K),
      I(PieceType.Chariot, 0, 9, R), I(PieceType.Chariot, 8, 0, K),
    }, PieceColor.Black);
    bool b1 = g2.TryMove(8, 0, 8, 3);  // 車９進３
    bool b2 = g2.TryMove(0, 9, 0, 5);  // 俥九進四
    C("black first: both moves legal, Player1 plays black and moves first", b1 && b2 && g2.ColorOf(R) == PieceColor.Black && g2.Moves[0].Side == R && g2.Moves[1].Side == K);
    Eq("black first: Player1's black move uses 1 2 3 numerals", "車９進３", g2.Moves.ElementAtOrDefault(0)?.Notation);
    Eq("notation: black chariot owned by Player1 (by colour)", "車９進３",
      ChineseMoveNotation.Format(new List<PieceInfo> {
        new(PieceType.General, 3, 0, PieceColor.Black, R), new(PieceType.Chariot, 8, 0, PieceColor.Black, R),
        new(PieceType.General, 4, 9, PieceColor.Red, K) }, 8, 0, 8, 3));
    Eq("notation: red chariot owned by Player2 (by colour)", "俥九進四",
      ChineseMoveNotation.Format(new List<PieceInfo> {
        new(PieceType.General, 3, 0, PieceColor.Black, R), new(PieceType.Chariot, 0, 9, PieceColor.Red, K),
        new(PieceType.General, 4, 9, PieceColor.Red, K) }, 0, 9, 0, 5));
    C("black first: numbers 1 (black), 2 (red)", g2.Moves.Count == 2 && g2.Moves[0].MoveNumber == 1 && g2.Moves[1].MoveNumber == 2);
    var z2 = log2.L.Where(l => l.StartsWith("第")).ToList();
    Eq("black first: log line 1", "第1回合 黑：車９進３", z2.ElementAtOrDefault(0));
    Eq("black first: log line 2", "第2回合 紅：俥九進四", z2.ElementAtOrDefault(1));
    g2.StartEndgame(new EndgamePuzzle { Fen = "4k4/9/9/9/9/9/9/9/9/4K4 w - - 0 1" });
    C("start endgame: Moves empty", g2.Moves.Count == 0);

    // --- Straight movers: 進/退 take steps, 平 the target file ---
    Eq("俥 進 steps", "俥九進四", N(0, 9, 0, 5, I(PieceType.Chariot, 0, 9, R)));
    Eq("俥 退 steps", "俥九退二", N(0, 5, 0, 7, I(PieceType.Chariot, 0, 5, R)));
    Eq("俥 平 file", "俥九平五", N(0, 5, 4, 5, I(PieceType.Chariot, 0, 5, R)));
    Eq("炮 進 steps", "炮二進四", N(7, 7, 7, 3, I(PieceType.Cannon, 7, 7, R)));
    Eq("炮 退 steps", "炮二退一", N(7, 7, 7, 8, I(PieceType.Cannon, 7, 7, R)));
    Eq("兵 進 steps", "兵七進一", N(2, 6, 2, 5, I(PieceType.Soldier, 2, 6, R)));
    Eq("兵 平 file", "兵七平六", N(2, 4, 3, 4, I(PieceType.Soldier, 2, 4, R)));
    Eq("帥 進", "帥五進一", N(4, 9, 4, 8));
    Eq("帥 平", "帥五平六", N(4, 8, 3, 8, I(PieceType.General, 4, 8, R)));
    Eq("帥 退", "帥五退一", N(4, 8, 4, 9, I(PieceType.General, 4, 8, R)));
    // --- Diagonal movers: always the target file ---
    Eq("傌 進 file", "傌二進三", N(7, 9, 6, 7, I(PieceType.Horse, 7, 9, R)));
    Eq("傌 退 file", "傌三退二", N(6, 7, 7, 9, I(PieceType.Horse, 6, 7, R)));
    Eq("傌 進 (one file sideways)", "傌三進四", N(6, 7, 5, 5, I(PieceType.Horse, 6, 7, R)));
    Eq("相 進", "相三進五", N(6, 9, 4, 7, I(PieceType.Elephant, 6, 9, R)));
    Eq("相 退", "相五退七", N(4, 7, 2, 9, I(PieceType.Elephant, 4, 7, R)));
    Eq("仕 進", "仕四進五", N(5, 9, 4, 8, I(PieceType.Advisor, 5, 9, R)));
    Eq("仕 退", "仕五退六", N(4, 8, 3, 9, I(PieceType.Advisor, 4, 8, R)));
    // Two advisors / elephants on one file: no 前/後.
    Eq("two 仕 on a file: front one 退, no prefix", "仕六退五", N(3, 7, 4, 8, I(PieceType.Advisor, 3, 9, R), I(PieceType.Advisor, 3, 7, R)));
    Eq("two 仕 on a file: back one 進, no prefix", "仕六進五", N(3, 9, 4, 8, I(PieceType.Advisor, 3, 9, R), I(PieceType.Advisor, 3, 7, R)));
    Eq("two 相 on a file: no prefix", "相五進三", N(4, 9, 6, 7, I(PieceType.Elephant, 4, 9, R), I(PieceType.Elephant, 4, 5, R)));
    // --- Black side: own files from Black's right (x + 1), full-width digits ---
    Eq("將 進", "將５進１", N(4, 0, 4, 1));
    Eq("將 平", "將５平４", N(4, 1, 3, 1, I(PieceType.General, 4, 1, K)));
    Eq("士 進", "士４進５", N(3, 0, 4, 1, I(PieceType.Advisor, 3, 0, K)));
    Eq("象 進", "象３進５", N(2, 0, 4, 2, I(PieceType.Elephant, 2, 0, K)));
    Eq("象 退", "象５退７", N(4, 2, 6, 0, I(PieceType.Elephant, 4, 2, K)));
    Eq("車 進 steps", "車１進３", N(0, 0, 0, 3, I(PieceType.Chariot, 0, 0, K)));
    Eq("車 退 steps", "車１退２", N(0, 3, 0, 1, I(PieceType.Chariot, 0, 3, K)));
    Eq("車 平 file", "車１平９", N(0, 3, 8, 3, I(PieceType.Chariot, 0, 3, K)));
    Eq("砲 進 steps", "砲２進４", N(1, 2, 1, 6, I(PieceType.Cannon, 1, 2, K)));
    Eq("馬 進 file", "馬２進３", N(1, 0, 2, 2, I(PieceType.Horse, 1, 0, K)));
    Eq("馬 退 file", "馬３退２", N(2, 2, 1, 0, I(PieceType.Horse, 2, 2, K)));
    Eq("卒 進", "卒１進１", N(0, 3, 0, 4, I(PieceType.Soldier, 0, 3, K)));
    Eq("卒 平", "卒１平２", N(0, 5, 1, 5, I(PieceType.Soldier, 0, 5, K)));
    Eq("black 9 steps uses ９", "車９進９", N(8, 0, 8, 9, I(PieceType.Chariot, 8, 0, K)));
    // --- 前/後 on one file ---
    var reds = new[] { I(PieceType.Chariot, 0, 9, R), I(PieceType.Chariot, 0, 5, R) };
    Eq("前俥 (red front = smaller y)", "前俥進一", N(0, 5, 0, 4, reds));
    Eq("後俥", "後俥進一", N(0, 9, 0, 8, reds));
    var blacks = new[] { I(PieceType.Chariot, 8, 0, K), I(PieceType.Chariot, 8, 4, K) };
    Eq("前車 (black front = larger y) 平", "前車平８", N(8, 4, 7, 4, blacks));
    C("no-move returns null", N(8, 0, 8, 0, blacks) == null);
    Eq("後車 進", "後車進２", N(8, 0, 8, 2, blacks));
    var rh = new[] { I(PieceType.Horse, 2, 9, R), I(PieceType.Horse, 2, 7, R) };
    Eq("前傌", "前傌進六", N(2, 7, 3, 5, rh));
    Eq("後傌", "後傌進八", N(2, 9, 1, 7, rh));
    var bh = new[] { I(PieceType.Horse, 1, 0, K), I(PieceType.Horse, 1, 2, K) };
    Eq("前馬 (black)", "前馬進３", N(1, 2, 2, 4, bh));
    Eq("後馬 (black)", "後馬進１", N(1, 0, 0, 2, bh));
    Eq("前炮 平", "前炮平六", N(4, 3, 3, 3, I(PieceType.Cannon, 4, 3, R), I(PieceType.Cannon, 4, 7, R)));
    Eq("different types on one file: no prefix", "俥九進一", N(0, 5, 0, 4, I(PieceType.Chariot, 0, 5, R), I(PieceType.Cannon, 0, 7, R)));
    Eq("other side's piece on the file: no prefix", "俥九進一", N(0, 5, 0, 4, I(PieceType.Chariot, 0, 5, R), I(PieceType.Chariot, 0, 2, K)));
    // --- Soldiers: 2 / 3 / 4 / 5 on one file ---
    Eq("2 兵 on a file: 前兵", "前兵平四", N(4, 2, 5, 2, I(PieceType.Soldier, 4, 2, R), I(PieceType.Soldier, 4, 3, R), I(PieceType.Soldier, 0, 3, R)));
    Eq("2 兵 on a file: 後兵", "後兵進一", N(4, 3, 4, 2, I(PieceType.Soldier, 4, 1, R), I(PieceType.Soldier, 4, 3, R), I(PieceType.Soldier, 0, 3, R)));
    var s3 = new[] { I(PieceType.Soldier, 4, 2, R), I(PieceType.Soldier, 4, 3, R), I(PieceType.Soldier, 4, 4, R) };
    Eq("3 兵: 前", "前兵平四", N(4, 2, 5, 2, s3));
    Eq("3 兵: 中", "中兵平六", N(4, 3, 3, 3, s3));
    Eq("3 兵: 後", "後兵平四", N(4, 4, 5, 4, s3));
    var s4 = new[] { I(PieceType.Soldier, 6, 1, R), I(PieceType.Soldier, 6, 2, R), I(PieceType.Soldier, 6, 3, R), I(PieceType.Soldier, 6, 4, R) };
    Eq("4 兵: front = 一兵", "一兵平二", N(6, 1, 7, 1, s4));
    Eq("4 兵: third = 三兵", "三兵平四", N(6, 3, 5, 3, s4));
    Eq("4 兵: last = 四兵", "四兵平四", N(6, 4, 5, 4, s4));
    var s5 = s4.Append(I(PieceType.Soldier, 6, 0, R)).ToArray();
    Eq("5 兵: front = 一兵", "一兵平二", N(6, 0, 7, 0, s5));
    Eq("5 兵: last = 五兵", "五兵平二", N(6, 4, 7, 4, s5));
    var b3 = new[] { I(PieceType.Soldier, 4, 7, K), I(PieceType.Soldier, 4, 6, K), I(PieceType.Soldier, 4, 5, K) };
    Eq("3 卒 (black): 前 = larger y", "前卒平４", N(4, 7, 3, 7, b3));
    Eq("3 卒 (black): 後", "後卒進１", N(4, 5, 4, 6, new[] { I(PieceType.Soldier, 4, 8, K), I(PieceType.Soldier, 4, 7, K), I(PieceType.Soldier, 4, 5, K) }));
    // --- Soldiers on two files (spec example: F8 F6 D8 D6 E7) ---
    var two = new[] { I(PieceType.Soldier, 5, 1, R), I(PieceType.Soldier, 5, 3, R), I(PieceType.Soldier, 3, 1, R), I(PieceType.Soldier, 3, 3, R), I(PieceType.Soldier, 4, 2, R) };
    Eq("two files: F8-E8 一兵平五", "一兵平五", N(5, 1, 4, 1, two));
    Eq("two files: F6-E6 二兵平五", "二兵平五", N(5, 3, 4, 3, two));
    Eq("two files: E7-E8 兵五進一 (single-soldier file stays plain)", "兵五進一", N(4, 2, 4, 1, two));
    Eq("two files: D8-E8 三兵平五", "三兵平五", N(3, 1, 4, 1, two));
    Eq("two files: D6-E6 四兵平五", "四兵平五", N(3, 3, 4, 3, two));
    // Same position with Black and Red swapped (spec: 一卒平５ - labels stay Chinese).
    var twoB = two.Select(p => I(PieceType.Soldier, 8 - p.X, 9 - p.Y, K)).ToArray();
    Eq("two files black: 一卒平５", "一卒平５", N(3, 8, 4, 8, twoB));
    Eq("two files black: 二卒平５", "二卒平５", N(3, 6, 4, 6, twoB));
    Eq("two files black: 卒５進１", "卒５進１", N(4, 7, 4, 8, twoB));
    Eq("two files black: 四卒平５", "四卒平５", N(5, 6, 4, 6, twoB));
    // 3 + 2 on two files: labels 一..五 across both.
    var t32 = new[] { I(PieceType.Soldier, 0, 1, R), I(PieceType.Soldier, 0, 2, R), I(PieceType.Soldier, 0, 3, R), I(PieceType.Soldier, 8, 2, R), I(PieceType.Soldier, 8, 3, R) };
    Eq("3+2: file 一 front = 一兵", "一兵平二", N(8, 2, 7, 2, t32));
    Eq("3+2: file 九 back = 五兵", "五兵平八", N(0, 3, 1, 3, t32));
    Eq("3+2: file 九 front = 三兵", "三兵進一", N(0, 1, 0, 0, t32));

    // --- Not the Full board: no notation / ICCS ---
    var half = new Board(BoardType.HalfCenter);
    C("HalfCenter board: notation null", ChineseMoveNotation.Format(half, 0, 0, 0, 1) == null);
    C("empty from-square: null", N(0, 0, 0, 1) == null);

    f += F;
  }
}
