/* ----- ----- ----- ----- */
// RemoteModeTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.Texts;

static class RemoteModeTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + "remote: " + n); if (!ok) F++; }
  static GameManager G(PlayerSide local = PlayerSide.Player1, PlayerSide turn = PlayerSide.Player1) {
    var g = new GameManager();
    g.SetPlayerNames("Local1", "Local2", "Local3");
    g.StartRemote(BoardConfigLoader.Load(), new Rules(), local, turn, new[] { "Online1", "Online2" });
    return g;
  }
  public static void Run(ref int f) {
    F = 0;
    var r = PlayerSide.Player1; var k = PlayerSide.Player2;
    var g = G(); MoveRequest request = null; int requests = 0;
    g.MoveRequested += m => { request = m; requests++; g.IsInputLocked = true; };
    var soldier = g.Board.GetPiece(0,6);
    g.HandleClick(0,6); g.HandleClick(0,5);
    C("click requests without moving or recording", request == new MoveRequest(0,6,0,5) && requests == 1 && g.Board.GetPiece(0,6) == soldier && g.Board.GetPiece(0,5) == null && g.Moves.Count == 0 && g.CurrentTurn == r && g.SelectedPiece == null);
    g.HandleClick(2,6);
    C("locked input cannot select", g.SelectedPiece == null);
    C("direct local move cannot apply in remote mode", !g.TryMove(0,6,0,5));
    C("confirmed move ignores lock", g.ApplyRemoteMove(0,6,0,5) && g.CurrentTurn == k);
    g.IsInputLocked = false; g.HandleClick(0,3);
    C("opponent turn cannot select", g.SelectedPiece == null);
    C("remote setup and moves do not start clocks", g.Player1.Timer.State == TimerState.Idle && g.Player2.Timer.State == TimerState.Idle);
    var clocks = new[] { new ClockState(TimeSpan.FromMilliseconds(123), TimeSpan.FromMilliseconds(-456)), new ClockState(TimeSpan.FromMilliseconds(789), TimeSpan.FromMilliseconds(2345)) };
    g.SyncClocks(clocks, k);
    C("server step and used times map exactly including negative increment total", g.Player1.Timer.GetClockState() == clocks[0] && g.Player2.Timer.GetClockState() == clocks[1] && g.Player1.Timer.State == TimerState.Idle && g.Player2.Timer.State == TimerState.Active);
    C("confirmed reply ignores local side", g.ApplyRemoteMove(0,3,0,4));
    C("move does not change synchronized clocks", g.Player1.Timer.GetClockState() == clocks[0] && g.Player2.Timer.GetClockState() == clocks[1] && g.Player2.Timer.State == TimerState.Active);
    g.Undo(); g.Restart(); g.PauseGame();
    C("local controls do nothing", g.Moves.Count == 2 && !g.IsPaused && !g.CanUndo && !g.Resign(r) && !g.IsGameOver);
    g.IsInputLocked = true; g.ResetBoardToDefault();
    C("local setup restores names and input state", !g.IsRemote && !g.IsInputLocked && g.NameOf(r) == "Local1" && g.NameOf(k) == "Local2");
    g = G(k, k);
    C("remote black-to-move keeps red as Player1 and online names", g.CurrentTurn == k && g.LocalSide == k && g.ColorOf(r) == PieceColor.Red && g.NameOf(k) == "Online2");
    g.ClearBoard(); C("clear exits remote", !g.IsRemote && g.NameOf(r) == "Local1");
    g = G(k); g.IsInputLocked = true;
    C("resume replays both sides while locked", g.ApplyRemoteMove(0,6,0,5) && g.ApplyRemoteMove(0,3,0,4) && g.ApplyRemoteMove(2,6,2,5) && g.Moves.Count == 3 && g.CurrentTurn == k && g.Board.GetPiece(0,4).Side == k);
    g = G();
    g.StartRemote(XiangqiFen.Parse("3k5/8R/9/9/9/R8/9/9/9/4K4 w").Pieces, new Rules(), r, r, new[] { "A", "B" });
    int endings = 0; g.GameOver += _ => endings++;
    C("mating confirmation continues until server ending", g.ApplyRemoteMove(0,5,0,0) && g.IsInCheck && !g.Board.HasAnyLegalMove(k) && !g.IsGameOver && endings == 0 && g.CurrentTurn == k);
    g.EndRemote(r, GameOverReason.Checkmate); g.EndRemote(r, GameOverReason.Checkmate);
    C("server ends exactly once with mating position", g.IsGameOver && endings == 1 && g.Result.Reason == GameOverReason.Checkmate && g.Result.CheckingPieces.Count == 1);
    g = G();
    g.SyncClocks(new[] { new ClockState(TimeSpan.FromDays(1), TimeSpan.FromDays(1)), default(ClockState) }, r);
    g.UpdateTimers(); C("local timeout cannot end remote game", !g.IsGameOver);
    g.EndRemote(k, GameOverReason.Disconnect);
    C("disconnect server reason retained", g.Result.Reason == GameOverReason.Disconnect);
    C("new reasons localized", GameTexts.GameOverReasonText(GameOverReason.Disconnect, BoardType.Full) == "斷線" && GameTexts.GameOverReasonText(GameOverReason.Other, BoardType.Full) == "對局已結束");
    f += F;
  }
}
