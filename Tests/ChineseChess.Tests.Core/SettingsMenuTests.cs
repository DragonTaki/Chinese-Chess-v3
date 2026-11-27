// SettingsMenuTests.cs
// Update Date: 2026/10/13
// Version: v1.2
using Engine.Configs;
using Engine.Timing;
using System;
using System.Linq;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.Settings;
// Game/Application/Settings/SettingsMenuContent.cs (pure model of the two settings screens,
// docs/SETTINGS.md §4): tabs, rows per game kind, what each control edits.
static class SettingsMenuTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }

  public static void Run(ref int f) {
    var game = SettingsMenuContent.PagesFor(SettingsScreen.Game);
    C("menu: 遊戲設定 tabs 畫面/聲音/遊戲/DEBUG", game.Select(p => p.Title).SequenceEqual(new[] { "畫面", "聲音", "遊戲", "開發人員選項" }));
    var rules = Enum.GetValues<GameKind>().Select(SettingsMenuContent.RulePage).ToArray();
    C("menu: pre-game pages = the five game kinds", rules.Select(p => p.Title).SequenceEqual(new[] { "傳統大盤", "揭棋大盤", "暗棋半盤", "明棋半盤", "三國半盤" }));

    C("menu: pre-game pages are split into 規則 and 計時 (one row on exactly one page)", Enum.GetValues<GameKind>().All(k => {
      var pages = SettingsMenuContent.PreGamePages(k);
      return pages.Select(p => p.Title).SequenceEqual(new[] { "規則", "計時" })
        && pages.SelectMany(p => p.Sections).SelectMany(x => x.Items).Count() == SettingsMenuContent.RulePage(k).Sections.SelectMany(x => x.Items).Count();
    }));
    C("menu: computer pre-game pages 規則 / 計時 / 電腦", SettingsMenuContent.ComputerPages.Select(p => p.Title).SequenceEqual(new[] { "規則", "計時", "電腦" }));

    var items = game.SelectMany(p => p.Sections).SelectMany(s => s.Items).ToList();
    var byName = items.ToDictionary(i => i.Name);
    C("menu: real game settings are implemented", new[] { "滾輪捲動量", "FPS", "玩家名稱", "可走位置提示", "無根子提示", "除錯訊息" }.All(n => byName[n].IsImplemented));
    C("menu: placeholders not implemented, but no 未實作 mark on screen", new[] { "解析度", "顯示模式", "UI 縮放", "主音量", "音樂", "音效", "靜音", "走子動畫速度", "棋盤樣式", "棋子樣式", "語言" }
      .All(n => !byName[n].IsImplemented && byName[n].RowText(PlayerSettings.Defaults) == n));
    C("menu: no row text says 未實作", game.Concat(rules).SelectMany(p => p.Sections).SelectMany(x => x.Items).All(i => !i.RowText(PlayerSettings.Defaults).Contains("未實作")));
    C("menu: item kinds", byName["玩家名稱"].Kind == SettingsItemKind.Text && byName["FPS"].Kind == SettingsItemKind.Choice && byName["滾輪捲動量"].Kind == SettingsItemKind.Number && byName["除錯訊息"].Kind == SettingsItemKind.Toggle);

    // Placeholders never touch PlayerSettings.
    var s = PlayerSettings.Defaults; var before = PlayerSettingsFile.Clone(s);
    ((SettingsChoiceItem)byName["語言"]).SetIndex(s, 1); ((SettingsToggleItem)byName["靜音"]).Set(s, true);
    C("menu: placeholders do not change the settings", PlayerSettingsFile.AreEqual(s, before) && UnimplementedSettings.LanguageIndex == 1 && UnimplementedSettings.Mute);
    UnimplementedSettings.LanguageIndex = 0; UnimplementedSettings.Mute = false;
    var fps = (SettingsChoiceItem)byName["FPS"];
    C("menu: FPS is a real choice including unlimited, 60 by default", fps.Options.SequenceEqual(new[] { "30", "60", "120", "144", "無限" }) && fps.GetIndex(s) == 1 && fps.ValueText(s) == "60");
    fps.SetIndex(s, 3);
    C("menu: FPS choice edits [display] fps", s.FrameRate.Fps == 144 && fps.GetIndex(s) == 3);
    fps.SetIndex(s, 4);
    C("menu: unlimited choice persists zero and keeps localized label", s.FrameRate.Fps == 0 && fps.ValueText(s) == "無限");
    var vsync = (SettingsToggleItem)byName["垂直同步"];
    var supportsVSync = TimerSettings.SupportsVSync;
    C("menu: VSync implementation follows host capability", vsync.IsImplemented == supportsVSync);
    try {
      TimerSettings.SupportsVSync = true;
      vsync.Set(s, false);
      C("menu: supported VSync edits persisted display setting", !s.FrameRate.VSync);
      TimerSettings.SupportsVSync = false;
      vsync.Set(s, true);
      C("menu: unsupported VSync leaves setting and conventional wording unchanged", !s.FrameRate.VSync && vsync.RowText(s) == "垂直同步");
    } finally { TimerSettings.SupportsVSync = supportsVSync; }
    s.FrameRate.Fps = 60;
    ((SettingsTextItem)byName["玩家名稱"]).Set(s, "Ann"); ((SettingsToggleItem)byName["可走位置提示"]).Set(s, false);
    C("menu: real items edit the settings", s.Names.PlayerName == "Ann" && !s.Hints.ShowLegalMoveHints && ((SettingsTextItem)byName["玩家名稱"]).MaxLength == PlayerNameSettings.PlayerNameMaxLength);
    var wheel = (SettingsNumberItem)byName["滾輪捲動量"];
    C("menu: wheel step range from PlayerSettings", wheel.Min == InputSettings.WheelScrollStepMin && wheel.Max == InputSettings.WheelScrollStepMax && wheel.ValueText(s) == "30");

    // Rule tabs: the kind's options, then the timer section.
    foreach (var kind in Enum.GetValues<GameKind>()) {
      var page = rules[(int)kind];
      var toggles = page.Sections.SelectMany(x => x.Items).Where(i => i.Kind == SettingsItemKind.Toggle).Select(i => i.Name).ToList();
      var timer = page.Sections.Last();
      C($"menu: {page.Title} timer section", timer.Header.Contains("計時") && timer.Items.Select(i => i.Name).SequenceEqual(new[] { "計時方式", "計時預設", "局時", "步時", "加秒", "限制步時", "超時判負" }));
      C($"menu: {page.Title} rule switches = OptionsFor + timer switches", toggles.Count == RuleSettings.OptionsFor(kind).Count + 2);
    }
    C("menu: local rule pages exclude computer settings", rules.All(page => page.Sections.All(section => section.Header != SettingsMenuContent.AiSection.Header)));
    var ai = SettingsMenuContent.AiSection.Items.Cast<SettingsChoiceItem>().ToArray();
    C("menu: computer choices include three sides and six levels", ai[1].Options.Count == 3 && ai[0].Options.Count == 6);
    var aiSettings = PlayerSettings.Defaults;
    ai[1].SetIndex(aiSettings, 1); ai[0].SetIndex(aiSettings, 5);
    C("menu: computer rows edit existing AI settings", aiSettings.Ai.PlayerSide == AiPlayerSide.Second && (int)aiSettings.Ai.Level == 5);
    var tk = rules[(int)GameKind.ThreeKingdoms].Sections.First().Items;
    C("menu: 三國 has 勝負方式 (計分 default) and 14 team rows", tk.Count == 15 && tk.All(i => i.Kind == SettingsItemKind.Choice && i.IsImplemented)
      && ((SettingsChoiceItem)tk[0]).ValueText(PlayerSettings.Defaults) == "計分（預設）" && ((SettingsChoiceItem)tk[0]).Options.Count == 4
      && tk[4].Name == "紅俥 隊伍" && ((SettingsChoiceItem)tk[4]).ValueText(PlayerSettings.Defaults) == "第二隊" && ((SettingsChoiceItem)tk[8]).ValueText(PlayerSettings.Defaults) == "第一隊");
    C("menu: no 暗棋 switch anywhere", !game.Concat(rules).SelectMany(p => p.Sections).SelectMany(x => x.Items).Any(i => i.Name.Contains("暗棋") && !i.Name.Contains("吃")));
    C("menu: author's rule labels", rules[(int)GameKind.Traditional].Sections.First().Items.Select(i => i.Name)
        .SequenceEqual(new[] { "無視王見王規則", "將帥無視九宮範圍", "士無視九宮範圍", "象眼可被塞", "馬腳可被蹩", "可吃己方棋子" })
      && rules[(int)GameKind.DarkHalf].Sections.First().Items.Select(i => i.Name)
        .SequenceEqual(new[] { "暗吃", "吃更大暗棋會自殺", "連吃", "車衝馬斜", "砲需隔一子吃棋", "可吃己方棋子", "可撞大子自殺" }));

    // A switch on one kind's tab edits only that kind.
    var r = PlayerSettings.Defaults;
    var dark = rules[(int)GameKind.DarkHalf].Sections.First().Items.OfType<SettingsToggleItem>().First(i => i.Name == "連吃");
    dark.Set(r, true);
    C("menu: 暗棋半盤 連吃 edits DarkHalf only", r.Rules.RulesFor(GameKind.DarkHalf).IsAllowChainCapture && !r.Rules.RulesFor(GameKind.OpenHalf).IsAllowChainCapture);

    // Timer mode choice and the count-up note.
    var trad = rules[(int)GameKind.Traditional].Sections.Last().Items;
    var mode = (SettingsChoiceItem)trad[0]; var stepTimer = (SettingsToggleItem)trad[5];
    C("menu: countdown: time-limit switch available", mode.ValueText(r) == "倒數" && stepTimer.IsAvailable(r) && stepTimer.RowText(r) == "限制步時");
    mode.SetIndex(r, 1);  // the dropdown's 正數
    C("menu: count-up: switch disabled, row says 正數不限時", r.Rules.RulesFor(GameKind.Traditional).TimerMode == TimerMode.CountUp && mode.ValueText(r) == "正數"
      && !stepTimer.IsAvailable(r) && stepTimer.RowText(r) == "限制步時（正數不限時）" && r.Rules.RulesFor(GameKind.Flip).TimerMode == TimerMode.CountDown);
    mode.SetIndex(r, 0);
    C("menu: timer mode back to countdown", r.Rules.RulesFor(GameKind.Traditional).TimerMode == TimerMode.CountDown);
    var total = (SettingsIntegerItem)trad[2]; var step = (SettingsIntegerItem)trad[3]; var inc = (SettingsIntegerItem)trad[4];
    C("menu: timer numbers are Integer items (typed fields, no slider)", trad[2].Kind == SettingsItemKind.Integer && trad[3].Kind == SettingsItemKind.Integer && trad[4].Kind == SettingsItemKind.Integer
      && total.Unit == "分鐘" && step.Unit == "秒" && inc.Unit == "秒");
    C("menu: 局時 value and range", total.Get(r) == 30 && total.Min == RuleSettings.TotalTimeMinutesMin && total.Max == RuleSettings.TotalTimeMinutesMax
      && step.Min == RuleSettings.StepTimeSecondsMin && step.Max == RuleSettings.StepTimeSecondsMax && inc.Min == RuleSettings.IncrementSecondsMin && inc.Max == RuleSettings.IncrementSecondsMax);
    total.Set(r, 45);
    C("menu: integer item writes the rule", r.Rules.RulesFor(GameKind.Traditional).TotalTimeMinutes == 45);
    f += F;
  }
}
