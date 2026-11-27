// PreGameSetupTests.cs
// Update Date: 2026/10/13
// Version: v1.0
using System;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.UI.Menus.KindMenu;
// Author decision 22 (2026-10-13): the pre-game settings are split into pages (規則 / 計時, plus 電腦 for a computer
// game), the bottom row 返回 / 重置 / 開始遊戲 is fixed, and 重置 restores this mode's defaults.
static class PreGameSetupTests {
  sealed class Dialogs : IDialogService {
    public int Calls;
    public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback) { Calls++; }
  }
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }

  static string[] Names(SettingsMenuPage page) => page.Sections.SelectMany(s => s.Items).Select(i => i.Name).ToArray();

  static bool Same(RuleSettings a, RuleSettings b, GameKind kind) =>
    RuleSettings.OptionsFor(kind).All(o => a.Get(o) == b.Get(o))
    && a.TotalTimeMinutes == b.TotalTimeMinutes && a.StepTimeSeconds == b.StepTimeSeconds && a.IncrementSeconds == b.IncrementSeconds
    && a.TimerMode == b.TimerMode && a.StepTimerEnabled == b.StepTimerEnabled && a.EndGameWhenTimesUp == b.EndGameWhenTimesUp
    && a.HalfCrossWinCondition == b.HalfCrossWinCondition && a.HalfCrossTeams.Equals(b.HalfCrossTeams);

  /// Moves every setting the pages show away from its default.
  static void Scramble(SettingsScreenModel model) {
    foreach (var item in model.Pages.SelectMany(p => p.Sections).SelectMany(s => s.Items)) {
      switch (item) {
        case SettingsToggleItem t: t.Set(model.Live, !t.Get(PlayerSettings.Defaults)); break;
        case SettingsChoiceItem c: c.SetIndex(model.Live, c.GetIndex(PlayerSettings.Defaults) == 0 ? 1 : 0); break;
        case SettingsIntegerItem n: n.Set(model.Live, n.Get(PlayerSettings.Defaults) == n.Min ? n.Min + 1 : n.Min); break;
      }
    }
  }

  public static void Run(ref int f) {
    var clockNames = new[] { "計時方式", "計時預設", "局時", "步時", "加秒", "限制步時", "超時判負" };

    // Page contents: every row on exactly one page; the clock only on 計時.
    foreach (var kind in Enum.GetValues<GameKind>()) {
      var pages = PreGameSetup.PagesFor(kind);
      var all = pages.SelectMany(Names).ToArray();
      var expected = SettingsMenuContent.RulePage(kind).Sections.SelectMany(s => s.Items).Select(i => i.Name).ToArray();
      C($"pre-game pages {kind}: every row of the mode appears once, in order", all.SequenceEqual(expected) && all.Distinct().Count() == all.Length);
      C($"pre-game pages {kind}: 規則 then 計時", pages.Select(p => p.Title).SequenceEqual(new[] { "規則", "計時" }));
      C($"pre-game pages {kind}: clock rows only on 計時", Names(pages[1]).SequenceEqual(clockNames) && Names(pages[0]).All(n => !clockNames.Contains(n)));
    }
    var computer = PreGameSetup.ComputerPages;
    var computerAll = computer.SelectMany(Names).ToArray();
    var computerExpected = SettingsMenuContent.AiRuleSections.SelectMany(s => s.Items).Select(i => i.Name)
      .Concat(SettingsMenuContent.AiSection.Items.Select(i => i.Name)).ToArray();
    C("pre-game pages computer: 規則 / 計時 / 電腦", computer.Select(p => p.Title).SequenceEqual(new[] { "規則", "計時", "電腦" }) && PreGameSetup.ComputerPageIndex == 2);
    C("pre-game pages computer: every row once", computerAll.OrderBy(x => x).SequenceEqual(computerExpected.OrderBy(x => x)) && computerAll.Distinct().Count() == computerAll.Length);
    C("pre-game pages computer: clock rows only on 計時, strength and side on 電腦",
      Names(computer[1]).SequenceEqual(clockNames) && Names(computer[0]).All(n => !clockNames.Contains(n))
      && Names(computer[2]).SequenceEqual(SettingsMenuContent.AiSection.Items.Select(i => i.Name)) && Names(computer[2]).Contains("電腦強度"));

    // The bottom row.
    var row = PreGameSetup.BottomRow;
    C("bottom row: 返回, 重置, 開始遊戲 in that order", row.Select(b => b.Text).SequenceEqual(new[] { "返回", "重置", "開始遊戲" })
      && row.Select(b => b.Action).SequenceEqual(new[] { PreGameAction.Back, PreGameAction.Reset, PreGameAction.Start }));

    // The vertical split at the panel's default design height (840): tab bar, scrolling area, fixed row never overlap.
    const float panel = 840f, marginY = 40f, tabBar = 52f, tabGap = 16f;
    float top = SetupLayout.ScrollTop(marginY, tabBar, tabGap), height = SetupLayout.ScrollHeight(panel, marginY, tabBar, tabGap), rowTop = SetupLayout.RowTop(panel, marginY);
    C("layout: scrolling area lies between the tab bar and the fixed bottom row", top >= marginY + tabBar && height > 0f && top + height <= rowTop
      && rowTop + SetupLayout.RowHeight <= panel - marginY + 0.001f && SetupLayout.ScrollBottom(marginY) == panel - top - height);
    C("layout: the three buttons fit one row", 3 * SetupLayout.ButtonWidth < 840f - 2 * 80f);
    C("layout: a too-small panel leaves a non-negative scroll height", SetupLayout.ScrollHeight(100f, marginY, tabBar, tabGap) == 0f);

    // 重置 per mode.
    string dir = Path.Combine(Path.GetTempPath(), "cc3-pregame-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try {
      var defaults = PlayerSettings.Defaults;
      foreach (var kind in Enum.GetValues<GameKind>()) {
        var other = Enum.GetValues<GameKind>().First(k => k != kind);
        var path = Path.Combine(dir, $"reset-{kind}.ini");
        var live = PlayerSettings.Defaults; var file = PlayerSettingsFile.Open(live, path); var dialogs = new Dialogs();
        var model = new SettingsScreenModel(kind, live, file, dialogs);
        Scramble(model);
        live.Rules.RulesFor(other).TotalTimeMinutes = 77; live.FrameRate.Fps = 144;
        bool changed = !Same(live.Rules.RulesFor(kind), defaults.Rules.RulesFor(kind), kind);
        model.ResetToDefaults();
        var saved = PlayerSettingsFile.Load(path);
        C($"reset {kind}: changed values were different, now the defaults, no dialog", changed && Same(live.Rules.RulesFor(kind), defaults.Rules.RulesFor(kind), kind) && dialogs.Calls == 0);
        C($"reset {kind}: persisted under the same keys", Same(saved.Rules.RulesFor(kind), defaults.Rules.RulesFor(kind), kind));
        C($"reset {kind}: other modes and general settings untouched", live.Rules.RulesFor(other).TotalTimeMinutes == 77 && live.FrameRate.Fps == 144
          && saved.Rules.RulesFor(other).TotalTimeMinutes == 77 && saved.FrameRate.Fps == 144);
      }

      // Computer game: rules, clock, strength, side and the assigned opening.
      {
        var path = Path.Combine(dir, "reset-computer.ini");
        var live = PlayerSettings.Defaults; var file = PlayerSettingsFile.Open(live, path); var dialogs = new Dialogs();
        var model = SettingsScreenModel.ForComputerGame(live, file, dialogs);
        Scramble(model);
        live.Ai.OpeningName = "ECCO test opening"; live.Rules.RulesFor(GameKind.Flip).TotalTimeMinutes = 77;
        model.CommitEdit();
        bool changed = live.Ai.Level != defaults.Ai.Level && live.Ai.PlayerSide != defaults.Ai.PlayerSide && live.Ai.TimerMode != defaults.Ai.TimerMode
          && PlayerSettingsFile.Load(path).Ai.OpeningName == "ECCO test opening";
        model.ResetToDefaults();
        var saved = PlayerSettingsFile.Load(path);
        bool Ok(PlayerSettings s) => s.Ai.Level == defaults.Ai.Level && s.Ai.PlayerSide == defaults.Ai.PlayerSide && s.Ai.TimerMode == defaults.Ai.TimerMode
          && s.Ai.OpeningName == "" && Same(s.Rules.RulesFor(GameKind.Traditional), defaults.Rules.RulesFor(GameKind.Traditional), GameKind.Traditional)
          && s.Rules.RulesFor(GameKind.Flip).TotalTimeMinutes == 77;
        C("reset computer: strength, side, clock, opening and rules were changed", changed);
        C("reset computer: all restored and persisted, other modes untouched, no dialog", Ok(live) && Ok(saved) && dialogs.Calls == 0);
      }
    } finally { try { Directory.Delete(dir, true); } catch { } }
    f += F;
  }
}
