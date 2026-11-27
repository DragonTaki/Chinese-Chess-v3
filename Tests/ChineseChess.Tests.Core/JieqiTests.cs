using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.RulesHost;
// 揭棋 (DARK-CHESS-RULES §1.3): the deal, face-down pieces moving as their square's piece and
// turning face up, revealed advisors/elephants freed, undo, restart, no saving, the rules host.
static class JieqiTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;

    var deal = JieqiDealer.Deal(new Engine.Randomization.RandomTable(64, 5));
    var classic = PieceConstants.InitialClassicPieces;
    bool squaresOk = deal.Count == 32 && deal.Select(p => (p.X, p.Y)).ToHashSet().SetEquals(classic.Select(p => (p.X, p.Y)));
    bool generalsUp = deal.Where(p => p.Type == PieceType.General).All(p => p.IsFaceUp && classic.Any(c => c.Type == PieceType.General && c.X == p.X && c.Y == p.Y && c.Color == p.Color));
    bool othersDown = deal.Where(p => p.Type != PieceType.General).All(p => !p.IsFaceUp);
    bool ownSquares = deal.All(p => classic.Single(c => c.X == p.X && c.Y == p.Y).Color == p.Color);
    bool sameSets = new[] { PieceColor.Red, PieceColor.Black }.All(col =>
      deal.Where(p => p.Color == col).Select(p => p.Type).OrderBy(t => t).SequenceEqual(classic.Where(p => p.Color == col).Select(p => p.Type).OrderBy(t => t)));
    C("jieqi deal: generals up, 15 face-down per side on own squares, full sets", squaresOk && generalsUp && othersDown && ownSquares && sameSets);
    var again = JieqiDealer.Deal(new Engine.Randomization.RandomTable(64, 5));
    C("jieqi deal: same seed same layout", deal.Select(p => $"{p.X}{p.Y}{p.Type}").SequenceEqual(again.Select(p => $"{p.X}{p.Y}{p.Type}")));

    var g = new GameManager();
    g.StartJieqi(JieqiDealer.Create(5));
    C("jieqi start: 揭棋 board, red (Player1) to move, cannot be saved", g.Board.IsJieqi && g.Board.Type == BoardType.Full && g.CurrentTurn == R
      && g.ColorOf(R) == PieceColor.Red && !g.CanSave);

    // The piece on red's left chariot square moves as a chariot whatever it is.
    var hidden = g.Board.GetPiece(0, 9);
    var moves = hidden.GetLegalMoves(g.Board).OrderBy(m => m.y).ToList();
    C("jieqi: face-down piece moves as its square's piece (chariot: 2 moves)", !hidden.CurrentInfo.IsFaceUp && moves.SequenceEqual(new List<(int, int)> { (0, 7), (0, 8) }));
    string realType = hidden.Type.ToString();
    C("jieqi: move made", g.TryMove(0, 9, 0, 7));
    C("jieqi: the piece is turned face up after moving, notation as the chariot", hidden.CurrentInfo.IsFaceUp && g.LastMove.Notation == "俥九進二"
      && g.LastMove.Kind == MoveKind.Move && g.Moves.Count == 1);
    var bh = g.Board.GetPiece(0, 0);
    C("jieqi: black's move", g.TryMove(0, 0, 0, 2));
    var undone = g.Undo();
    C("jieqi undo: both pieces back face down on their squares", undone.Count == 2 && g.Board.GetPiece(0, 9) == hidden && !hidden.CurrentInfo.IsFaceUp
      && g.Board.GetPiece(0, 0) == bh && !bh.CurrentInfo.IsFaceUp && g.CurrentTurn == R && g.Moves.Count == 0);

    g.Restart();
    var redealt = g.Board.GetAllPieces();
    C("jieqi restart: a fresh dealt 揭棋 game", g.Board.IsJieqi && redealt.Count == 32 && redealt.Count(p => !p.CurrentInfo.IsFaceUp) == 30 && g.Moves.Count == 0);

    // A revealed advisor may leave the palace in 揭棋 only.
    List<PieceInfo> Pos() => new List<PieceInfo> {
      new PieceInfo(PieceType.General, 4, 9, PieceColor.Red, R), new PieceInfo(PieceType.General, 3, 0, PieceColor.Black, K),
      new PieceInfo(PieceType.Advisor, 3, 7, PieceColor.Red, R) };
    var jb = new Board(BoardType.Full, new Rules(), isJieqi: true); jb.Initialize(Pos());
    var nb = new Board(BoardType.Full, new Rules()); nb.Initialize(Pos());
    C("jieqi: a revealed advisor leaves the palace; not in standard xiangqi",
      ActionResolver.IsLegalMove(jb, R, 3, 7, 2, 6) && !ActionResolver.IsLegalMove(nb, R, 3, 7, 2, 6));

    // Rules host: kind Flip.
    var pieces = deal.Select(p => new { type = p.Type.ToString(), color = p.Color.ToString(), side = p.Color == PieceColor.Red ? 1 : 2, x = p.X, y = p.Y, faceUp = p.IsFaceUp }).ToArray();
    var r = JsonNode.Parse(RequestHandler.Handle(JsonSerializer.Serialize(new { id = "j", op = "validate", kind = "Flip",
      position = new { toMove = 1, pieces }, action = new { type = "move", from = new[] { 0, 9 }, to = new[] { 0, 7 } } })));
    var moved = r["position"]?["pieces"]?.AsArray().FirstOrDefault(p => (int)p["x"] == 0 && (int)p["y"] == 7);
    C("jieqi host: Flip kind, move reveals the piece", r != null && (bool)r["ok"] && (bool)r["legal"] && moved != null && (bool)moved["faceUp"]
      && r["record"]["revealed"] != null && (string)r["record"]["notation"] == "俥九進二");
    f += F;
  }
}
