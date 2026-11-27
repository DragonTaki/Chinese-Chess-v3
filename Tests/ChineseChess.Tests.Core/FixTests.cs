// FixTests.cs
// Update Date: 2026/10/13
// Version: v1.1
using Chinese_Chess_v3.Game.Application.Session;
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.InfoBoards;
// Fixes from the author's 2026-10-02 late answers (behaviour judged wrong).
static class FixTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  public static void Run(ref int f) {
    // 回到主畫面 needs no confirm before any move: HasPlayedMoves.
    var g = new GameManager();
    g.ResetBoardToDefault();
    C("fresh game: no played moves", !g.HasPlayedMoves);
    g.TryMove(1,7,4,7);
    C("after a move: played moves", g.HasPlayedMoves);
    // Local player names (設定 → 玩家一／二／三名稱): game, result dialog, info board fallback.
    g.SetPlayerNames("Ann", "", null);
    C("names: set / unnamed is null", g.NameOf(PlayerSide.Player1) == "Ann" && g.NameOf(PlayerSide.Player2) == null && g.NameOf(PlayerSide.Player3) == null && g.NameOf(PlayerSide.None) == null);
    var msg = Chinese_Chess_v3.Game.Application.Texts.GameTexts.GameOverMessage(PlayerSide.Player2, null, PieceColor.Black, GameOverReason.Checkmate, BoardType.Full);
    C("result: default name + colour: " + msg.Replace("\n", " / "), msg.StartsWith("玩家二（黑方）獲勝"));
    msg = Chinese_Chess_v3.Game.Application.Texts.GameTexts.GameOverMessage(PlayerSide.Player1, "Ann", PieceColor.Red, GameOverReason.Resign, BoardType.Full);
    C("result: set name + colour", msg.StartsWith("Ann（紅方）獲勝"));
    var ps = Chinese_Chess_v3.Game.Configs.PlayerSettings.Defaults;
    C("settings: default local names", ps.Names.Player1Name == "玩家一" && ps.Names.Player2Name == "玩家二" && ps.Names.Player3Name == "玩家三");
    ps.Names.Player2Name = "Bo";
    var copy = Chinese_Chess_v3.Game.Configs.PlayerSettingsFile.Clone(ps);
    var g2 = new GameManager(); copy.Names.ApplyPlayerNamesTo(g2);
    C("settings: names survive the file keys and reach the game", copy.Names.Player2Name == "Bo" && g2.NameOf(PlayerSide.Player2) == "Bo" && g2.NameOf(PlayerSide.Player1) == "玩家一"
      && Chinese_Chess_v3.Game.Configs.PlayerSettingsFile.KeyNames.Contains(("player", "player3_name")));
    // 時間到不判負: the clock runs on into overtime, shown negative, TimeUp raised once.
    var t = new TestTimer(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5)) { ContinueAfterTimeUp = true, EnableStepTimer = false };
    int ups = 0; t.TimeUp += () => ups++;
    t.StartStep(); t.Tick(TimeSpan.FromSeconds(12)); t.Tick(TimeSpan.FromSeconds(1));
    C("overtime: keeps running, negative display, one TimeUp: " + new ClockFormatter().GetTotalTimeString(t), t.State == TimerState.Active && t.IsOvertime && ups == 1 && new ClockFormatter().GetTotalTimeString(t).StartsWith("-00:03"));
    var t2 = new TestTimer(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5)) { EnableStepTimer = false };
    t2.StartStep(); t2.Tick(TimeSpan.FromSeconds(12));
    C("lose on time-up: clock stops at zero", t2.State == TimerState.Terminated && new ClockFormatter().GetTotalTimeString(t2) == "00:00.00");
    var gm = new GameManager(new Rules { EndGameWhenTimesUp = false }); gm.ResetBoardToDefault();
    C("game: lose-off sets ContinueAfterTimeUp", gm.Player1.Timer.ContinueAfterTimeUp && !new GameManager().Player1.Timer.ContinueAfterTimeUp);
    // HalfCenter restart of a custom layout keeps the layout; a shuffled game reshuffles.
    var hg = new GameManager();
    var layout = new List<PieceInfo> { new PieceInfo(PieceType.Chariot,1,1,PieceColor.Red,PlayerSide.Player1,true), new PieceInfo(PieceType.General,6,2,PieceColor.Black,PlayerSide.Player2,true) };
    hg.LoadCustomBoard(layout, PieceColor.Red, BoardType.HalfCenter);
    hg.TryMove(1,1,1,2); hg.TryMove(6,2,6,3);
    hg.Restart();
    C("half restart: custom layout back", hg.Board.Type == BoardType.HalfCenter && hg.Board.GetAllPieces().Count == 2 && hg.Board.GetPiece(1,1)?.Type == PieceType.Chariot && hg.Board.GetPiece(6,2)?.Type == PieceType.General && hg.Moves.Count == 0);
    hg.Restart();
    C("half restart: still custom on a second restart", hg.Board.GetAllPieces().Count == 2 && hg.Board.GetPiece(1,1)?.Type == PieceType.Chariot);
    hg.StartHalfCenter(true, HalfCenterDealer.Create());
    hg.Restart();
    C("half restart: a shuffled game reshuffles (32 pieces)", hg.Board.GetAllPieces().Count == 32);
    // A custom position starting already mated / stalemated: loaded, ended at once, not announced.
    var mg = new GameManager(); bool? flag = null; mg.GameOver += _ => flag = mg.IsReplaying;
    mg.LoadCustomBoard(Chinese_Chess_v3.Game.Core.Pgn.XiangqiFen.Parse("R2k5/R8/9/9/9/9/9/9/9/4K4 b").Pieces, PieceColor.Black);
    C("start mated: loaded and ended as Checkmate, not announced", mg.IsGameOver && mg.Result?.Reason == GameOverReason.Checkmate && mg.Winner == PlayerSide.Player2 && flag == true && !mg.IsReplaying && mg.Board.GetAllPieces().Count == 4);
    var sg = new GameManager();
    sg.LoadCustomBoard(Chinese_Chess_v3.Game.Core.Pgn.XiangqiFen.Parse("3k5/9/9/9/9/9/9/9/9/4K4 w").Pieces);
    C("normal custom start: not over", !sg.IsGameOver);
    // 計時預設 on each rule tab: choosing fills 局時/步時/加秒; shown choice follows the values.
    var rp = Chinese_Chess_v3.Game.Application.Settings.SettingsMenuContent.RulePage(GameKind.Traditional);
    var preset = (Chinese_Chess_v3.Game.Application.Settings.SettingsChoiceItem)rp.Sections.SelectMany(x => x.Items).First(i => i.Name == "計時預設");
    var st = Chinese_Chess_v3.Game.Configs.PlayerSettings.Defaults;
    preset.SetIndex(st, 4);
    var tr = st.Rules.RulesFor(GameKind.Traditional);
    C("preset: 超快棋 fills 5 min / 60 s / 3 s", tr.TotalTimeMinutes == 5 && tr.StepTimeSeconds == 60 && tr.IncrementSeconds == 3 && preset.GetIndex(st) == 4);
    tr.IncrementSeconds = 4;
    C("preset: other values show 自訂", preset.GetIndex(st) == PlayerTimerPresets.Presets.Count && preset.Options.Last() == "自訂");
    f += F;
  }
  class TestTimer : PlayerTimer {
    public TestTimer(TimeSpan total, TimeSpan step) : base(total, step) { }
    public void Tick(TimeSpan d) => OnUpdate(d);
  }
}
