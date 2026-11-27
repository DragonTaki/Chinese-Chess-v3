// AiOpeningBookTests.cs
// Update Date: 2026/10/12
// Version: v1.0
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;

static class AiOpeningBookTests {
  static IccsMove Move(string text) {
    if (!IccsMove.TryParse(text, out var move)) throw new ArgumentException(text);
    return move;
  }

  static OpeningLine Line(string category, PlayerSide side, params string[] moves) => new() {
    Title = category, PlayerSide = side, Fen = XiangqiFen.StartPosition,
    Moves = moves.Select(Move).ToArray()
  };

  public static void Run(ref int failures) {
    int failed = 0;
    void Check(string name, bool valid) {
      Console.WriteLine((valid ? "PASS " : "FAIL ") + name);
      if (!valid) failed++;
    }
    var red = Line("CentralCannon", PlayerSide.Player1, "h2e2", "h9g7");
    var black = Line("ScreenHorses", PlayerSide.Player2, "h2e2", "h9g7");
    var illegal = Line("ScreenHorses", PlayerSide.Player2, "h2e2", "h9e7");
    var special = red with { Title = "BlackToMove", Fen = XiangqiFen.StartPosition.Replace(" w", " b") };
    var alias = red with { Title = "CanonicalAlias", Fen = XiangqiFen.StartPosition.Replace("n", "h").Replace("N", "H") + " - - 0 1" };
    var book = new AiOpeningBook(new[] { illegal, red, black, black, special, alias });
    var game = new GameManager();
    Check("opening book styles belong to opponent side", book.StylesFor(PlayerSide.Player1).SequenceEqual(new[] { "CanonicalAlias", "CentralCannon" })
      && book.StylesFor(PlayerSide.Player2).SequenceEqual(new[] { "ScreenHorses" }));
    Check("opening book excludes wrong turn", !book.TryGetMove(game, PlayerSide.Player2, "ScreenHorses", out _));
    Check("opening book uses style of selected participant", !book.TryGetMove(game, PlayerSide.Player1, "ScreenHorses", out _));
    Check("opening book first move found without changing game", book.TryGetMove(game, PlayerSide.Player1, "CentralCannon", out var first)
      && first == Move("h2e2") && game.Moves.Count == 0);
    Check("opening book canonicalizes FEN aliases and counters", book.TryGetMove(game, PlayerSide.Player1, "CanonicalAlias", out _));
    Check("opening book human move accepted", game.TryMove(first.FromX, first.FromY, first.ToX, first.ToY));
    Check("opening book skips illegal reply and finds legal candidate", book.TryGetMove(game, PlayerSide.Player2, "ScreenHorses", out var reply)
      && reply == Move("h9g7") && game.Moves.Count == 1);
    Check("opening book reply accepted", game.TryMove(reply.FromX, reply.FromY, reply.ToX, reply.ToY));
    Check("opening book exhaustion falls back", !book.TryGetMove(game, PlayerSide.Player1, "CentralCannon", out _));
    game.Undo();
    Check("opening book undo derives progress from history", game.Moves.Count == 0 && book.TryGetMove(game, PlayerSide.Player1, "CentralCannon", out _));
    game.ResetBoardToDefault();
    Check("opening book human deviation accepted", game.TryMove(2, 6, 2, 5));
    Check("opening book deviation falls back", !book.TryGetMove(game, PlayerSide.Player2, "ScreenHorses", out _));
    game.ResetBoardToDefault();
    Check("opening book empty or unknown style falls back", !book.TryGetMove(game, PlayerSide.Player1, null, out _)
      && !book.TryGetMove(game, PlayerSide.Player1, "Missing", out _));
    var mutable = new List<IccsMove> { Move("h2e2") };
    var frozen = new AiOpeningBook(new[] { red with { Moves = mutable } });
    mutable[0] = Move("c3c4");
    Check("opening book snapshots source move lists", frozen.TryGetMove(game, PlayerSide.Player1, "CentralCannon", out var snapshot)
      && snapshot == Move("h2e2"));
    failures += failed;
  }
}
