/* ----- ----- ----- ----- */
// OnlineMappingTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Network.Protocol;

static class OnlineMappingTests {
  static int F;
  static void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + "online mapping: " + name); if (!ok) F++; }
  static PositionDto Position(GameManager g) => new PositionDto {
    ToMove = (int)g.CurrentTurn,
    Pieces = g.Board.GetAllPieces().Where(p => !p.CurrentInfo.IsDead).Select(p => new PieceDto {
      Type = p.Type.ToString(), Color = p.Color.ToString(), Side = (int)p.Side,
      X = p.X, Y = p.Y, FaceUp = p.CurrentInfo.IsFaceUp,
    }).Reverse().ToList(),
  };
  public static void Run(ref int fails) {
    F = 0;
    var start = new StartGameDto {
      Kind = "Traditional",
      Rules = new Dictionary<string, bool> {
        ["canGeneralSeeGeneral"] = true, ["canGeneralLeavePalace"] = true,
        ["canAdvisorLeavePalace"] = true, ["canElephantEyeBlocked"] = false,
        ["canHorseLegHobbled"] = false, ["canCaptureOwnPiece"] = true,
        ["canSuicide"] = true,
      },
      Timer = new TimerSettingsDto { Mode = "CountDown", TotalMinutes = 17, StepSeconds = 23, StepTimer = false, IncrementSeconds = 4 },
    };
    var rules = OnlineRoomSettings.RulesFrom(start);
    C("six server switches only", rules.CanGeneralSeeGeneral && rules.CanGeneralLeavePalace && rules.CanAdvisorLeavePalace &&
      !rules.CanElephantEyeBlocked && !rules.CanHorseLegHobbled && rules.CanCaptureOwnPiece && !rules.CanSuicide);
    C("server timer", rules.TotalTimeLimit == TimeSpan.FromMinutes(17) && rules.StepTimeLimit == TimeSpan.FromSeconds(23) &&
      rules.IncrementPerMove == TimeSpan.FromSeconds(4) && !rules.EnableStepTimer && rules.TimerMode == TimerMode.CountDown && rules.EndGameWhenTimesUp);
    C("count up never loses on time", !OnlineRoomSettings.RulesFrom(start with { Timer = start.Timer with { Mode = "CountUp" } }).EndGameWhenTimesUp);
    var defaults = OnlineRoomSettings.RulesFrom(new StartGameDto());
    C("missing switches and timer use defaults", !defaults.CanCaptureOwnPiece && defaults.CanHorseLegHobbled && defaults.TotalTimeLimit == new Rules().TotalTimeLimit);
    C("fresh rules each time", !ReferenceEquals(defaults, OnlineRoomSettings.RulesFrom(new StartGameDto())));
    var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    var update = JsonSerializer.Deserialize<GameUpdateDto>("{\"from\":[0,6],\"to\":[0,5]}", options);
    C("GameUpdate reads coordinates", update.From.SequenceEqual(new[] {0,6}) && update.To.SequenceEqual(new[] {0,5}));
    var g = new GameManager();
    g.StartRemote(BoardConfigLoader.Load(), new Rules(), PlayerSide.Player1, PlayerSide.Player1, new[] {"A", "B"});
    var initial = Position(g);
    var copy = new GameManager();
    copy.StartRemote(OnlinePosition.PiecesFrom(initial), new Rules(), PlayerSide.Player2, (PlayerSide)initial.ToMove, new[] {"A", "B"});
    C("position round trip ignores list order", OnlinePosition.Matches(copy, initial));
    C("turn mismatch", !OnlinePosition.Matches(copy, initial with { ToMove = 2 }));
    var changed = initial with { Pieces = initial.Pieces.Select((p, i) => i == 0 ? p with { Side = p.Side == 1 ? 2 : 1 } : p).ToList() };
    C("owner mismatch", !OnlinePosition.Matches(copy, changed));
    C("unchanged position has no move", !OnlinePosition.FindMove(copy, initial, out _, out _));
    C("normal move applied", g.ApplyRemoteMove(0,6,0,5));
    var next = Position(g);
    C("normal move diff", OnlinePosition.FindMove(copy, next, out var from, out var to) && from == new GridPoint(0,6) && to == new GridPoint(0,5));
    C("piece mismatch", !OnlinePosition.Matches(copy, next));
    copy.ApplyRemoteMove(from.X, from.Y, to.X, to.Y);
    C("matches after confirmed move", OnlinePosition.Matches(copy, next));
    g.ApplyRemoteMove(0,3,0,4); copy.ApplyRemoteMove(0,3,0,4);
    C("capture applied", g.ApplyRemoteMove(0,5,0,4));
    next = Position(g);
    C("capture diff", OnlinePosition.FindMove(copy, next, out from, out to) && from == new GridPoint(0,5) && to == new GridPoint(0,4));
    copy.ApplyRemoteMove(from.X, from.Y, to.X, to.Y);
    C("capture position excludes dead pieces", OnlinePosition.Matches(copy, next));
    C("multiple moves cannot be inferred", !OnlinePosition.FindMove(copy, initial, out _, out _));
    var clocks = OnlinePosition.ClocksFrom(new ClocksDto {
      Sides = new List<ClockSideDto> {new ClockSideDto {UsedMs = -456, StepMs = 123}, new ClockSideDto {UsedMs = 2345, StepMs = 789}},
      ToMove = 1, Away = new List<bool> {false, true},
    }, out var active);
    C("elapsed clock mapping preserves negative total and away turn", active == PlayerSide.Player2 && clocks.Count == 2 &&
      clocks[0] == new ClockState(TimeSpan.FromMilliseconds(123), TimeSpan.FromMilliseconds(-456)) &&
      clocks[1] == new ClockState(TimeSpan.FromMilliseconds(789), TimeSpan.FromMilliseconds(2345)));
    foreach (var reason in new[] {GameOverReason.TimeUp, GameOverReason.Disconnect, GameOverReason.Resign, GameOverReason.Checkmate, GameOverReason.Stalemate, GameOverReason.NoPiecesLeft})
      C("end reason " + reason, OnlinePosition.EndFrom(new EndGameDto {Winner = 2, Reason = reason.ToString()}) == (PlayerSide.Player2, reason));
    C("draw and unknown reason", OnlinePosition.EndFrom(new EndGameDto {Winner = 0, Reason = "FutureReason"}) == (PlayerSide.None, GameOverReason.Other));
    C("first player winner", OnlinePosition.EndFrom(new EndGameDto {Winner = 1, Reason = "Resign"}).Winner == PlayerSide.Player1);
    fails += F;
  }
}
