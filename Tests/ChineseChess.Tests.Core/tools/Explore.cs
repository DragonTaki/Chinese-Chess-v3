using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
static class Explore {
  // Plays the given ICCS line from fen, then lists every legal move of the side to move with its events and reply count.
  public static void Run(string fen, string line) {
    var g = new GameManager();
    g.StartEndgame(new EndgamePuzzle { Fen = fen, Title = "x", FileName = "x" });
    List<TacticalEvent> last = null; g.TacticalEvents += e => last = e.ToList();
    foreach (var t in line.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
      var m = IccsMove.Parse(t); last = null;
      bool ok = g.TryMove(m.FromX, m.FromY, m.ToX, m.ToY);
      Console.WriteLine($"{t}: {(ok ? "ok" : "REJECTED")} events={(last == null ? "-" : string.Join(",", last.Select(x => x.Type)))} over={g.IsGameOver} {g.Result?.Reason}");
    }
    if (g.IsGameOver) return;
    var fenNow = XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn));
    Console.WriteLine($"now {fenNow}");
    foreach (var p in g.Board.GetAllPieces().Where(p => p.Side == g.CurrentTurn).ToList())
      foreach (var (x, y) in p.GetLegalMoves(g.Board)) {
        var h = new GameManager(); List<TacticalEvent> ev = null; h.TacticalEvents += e => ev = e.ToList();
        h.StartEndgame(new EndgamePuzzle { Fen = fenNow, Title = "x", FileName = "x" });
        h.TryMove(p.X, p.Y, x, y);
        int replies = h.IsGameOver ? 0 : h.Board.GetAllPieces().Where(q => q.Side == h.CurrentTurn).Sum(q => q.GetLegalMoves(h.Board).Count);
        var mv = new IccsMove(p.X, p.Y, x, y);
        if (ev != null) Console.WriteLine($"  {mv} {p.Type}: {string.Join(",", ev.Select(e => e.Type))} replies={replies}");
      }
  }
}
