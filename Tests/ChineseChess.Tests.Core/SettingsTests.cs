// SettingsTests.cs
// Update Date: 2026/10/14
// Version: v1.6
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Application.Services;
using Engine.Timing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
using Engine.Configs;
// Engine/Configs/IniDocument (generic INI reader/writer) and Game/Configs/PlayerSettingsFile
// (player settings load / repair rule, docs/SETTINGS.md).
static class SettingsTests {
  sealed class PageDialogs : IDialogService {
    public int Calls;
    public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback) { Calls++; }
  }

  /// The text of a fresh settings file holding the defaults (compared with tools/settings-default.golden.ini).
  public static string GenerateDefaultFile() => PlayerSettingsFile.Generate(PlayerSettings.Defaults);
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static string NL => Environment.NewLine;
  static string Lines(params string[] ls) => string.Concat(ls.Select(l => l + NL));

  public static void Run(ref int f) {
    { // the generated default file must stay exactly as before (settings-entry refactor, 2026-10-05)
      string golden = Path.Combine(AppContext.BaseDirectory, "Data", "settings-default.golden.ini");
      C("settings: generated default file matches the golden file", File.Exists(golden) && File.ReadAllText(golden) == GenerateDefaultFile());
    }
    { // one entry reads the file and hands each area its values; Load then applies every area
      string tmp = Path.Combine(Path.GetTempPath(), "cc3-entry-" + Guid.NewGuid().ToString("N") + ".ini");
      var savedStatics = (Engine.Diagnostics.DebugOptions.ShowFps, Engine.Configs.InputOptions.WheelScrollStep, Engine.Timing.TimerSettings.GameAnimationFPS, Engine.Logging.AppLogger.CurrentUser);
      try {
        File.WriteAllText(tmp, "[debug]\nshow_fps = true\n[input]\nwheel_scroll_step = 45\n[display]\nfps = 120\n[player]\nname = Ann\n");
        var s = PlayerSettings.Defaults; var file = PlayerSettingsFile.Open(s, tmp);
        int names = 0, rules = 0; s.Names.Applied += () => names++; s.Rules.Applied += () => rules++;
        file.Read();
        C("entry: Read hands each area its value", s.Debug.ShowFps && s.Input.WheelScrollStep == 45f && s.FrameRate.Fps == 120 && s.Names.PlayerName == "Ann");
        C("entry: Read applies nothing", names == 0 && rules == 0);
        file.Load();
        C("entry: Load applies every area", Engine.Diagnostics.DebugOptions.ShowFps && Engine.Configs.InputOptions.WheelScrollStep == 45f
          && Engine.Timing.TimerSettings.GameAnimationFPS == 120 && Engine.Logging.AppLogger.CurrentUser == "Ann" && names == 1 && rules == 1);
        C("entry: missing keys were added to the file", File.ReadAllText(tmp).Contains("[rules.traditional]") && File.ReadAllText(tmp).Contains("verbose_log"));
      } finally {
        File.Delete(tmp);
        (Engine.Diagnostics.DebugOptions.ShowFps, Engine.Configs.InputOptions.WheelScrollStep, Engine.Timing.TimerSettings.GameAnimationFPS, Engine.Logging.AppLogger.CurrentUser) = savedStatics;
      }
    }
    Ini();
    string dir = Path.Combine(Path.GetTempPath(), "cc3-settings-test-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try { Load(dir); Fps(dir); LessonLayoutOption(dir); PreGamePages(dir); } finally { try { Directory.Delete(dir, true); } catch { } }
    f += F;
  }

  static void LessonLayoutOption(string dir) {
    string path = Path.Combine(dir, "lesson-layout.ini");
    var settings = PlayerSettings.Defaults;
    C("lesson layout defaults to keeping the main menu", settings.Lessons.Layout == LessonLayout.KeepMainMenu);
    foreach (var layout in Enum.GetValues<LessonLayout>()) {
      settings.Lessons.Layout = layout;
      C("lesson layout saves " + layout, PlayerSettingsFile.Save(settings, path));
      var restored = PlayerSettingsFile.Load(path);
      C("lesson layout round trip " + layout, restored.Lessons.Layout == layout
        && PlayerSettingsFile.Clone(restored).Lessons.Layout == layout);
    }
    var item = SettingsMenuContent.GamePages.SelectMany(page => page.Sections).SelectMany(section => section.Items)
      .OfType<SettingsChoiceItem>().Single(choice => choice.Name == "教學頁面版面");
    C("lesson layout is an implemented dropdown with both choices", item.IsImplemented && item.Options.Count == 2);
    var editor = new SettingsScreenModel(SettingsScreen.Game, settings, PlayerSettingsFile.Open(settings, path), new PageDialogs());
    editor.SetChoice(item, 0);
    C("lesson layout choice saves immediately", PlayerSettingsFile.Load(path).Lessons.Layout == LessonLayout.InsetFrame);
  }

  static void PreGamePages(string dir) {
    var path = Path.Combine(dir, "pre-game.ini");
    var live = PlayerSettings.Defaults;
    var file = PlayerSettingsFile.Open(live, path);
    var dialogs = new PageDialogs();
    foreach (var kind in Enum.GetValues<GameKind>()) {
      var editor = new SettingsScreenModel(kind, live, file, dialogs);
      editor.Enter(0);
      editor.SelectTab(editor.Pages.Count - 1);  // 計時 is the last page
      var total = editor.CurrentPage.Sections.SelectMany(section => section.Items)
        .OfType<SettingsIntegerItem>().Single(item => item.Name == "局時");
      editor.SetInteger(total, 11 + (int)kind);
      editor.Exit();
      var restored = PlayerSettingsFile.Load(path);
      C("pre-game page edits persist under the existing mode keys: " + kind,
        editor.Pages.Count >= 1 && editor.Pages.Last().Title == "計時" && restored.Rules.RulesFor(kind).TotalTimeMinutes == 11 + (int)kind);
    }
    var aiEditor = new SettingsScreenModel(GameKind.Traditional, live, file, dialogs);
    aiEditor.SetChoice((SettingsChoiceItem)SettingsMenuContent.AiSection.Items[0], 5);
    aiEditor.SetChoice((SettingsChoiceItem)SettingsMenuContent.AiSection.Items[1], 1);
    var saved = PlayerSettingsFile.Load(path);
    C("pre-game AI choices persist under the existing AI keys", saved.Ai.PlayerSide == AiPlayerSide.Second
      && saved.Ai.Level == Chinese_Chess_v3.Game.Ai.EngineLevel.Strongest && dialogs.Calls == 0);
    live.Ai.OpeningName = "ECCO test opening"; live.Ai.TimerMode = Chinese_Chess_v3.Game.Core.Players.TimerMode.CountDown;
    aiEditor.CommitEdit();
    var reloaded = PlayerSettingsFile.Load(path);
    C("pre-game opening name and computer clock mode persist", reloaded.Ai.OpeningName == "ECCO test opening"
      && reloaded.Ai.TimerMode == Chinese_Chess_v3.Game.Core.Players.TimerMode.CountDown && new AiSettings().TimerMode == Chinese_Chess_v3.Game.Core.Players.TimerMode.CountUp
      && new AiSettings().OpeningName == "");
    var modeItem = (SettingsChoiceItem)SettingsMenuContent.AiTimerSection.Items[0];
    modeItem.SetIndex(live, 1);
    C("the pre-game clock-mode row edits the computer game's own mode, not the Traditional rules", live.Ai.TimerMode == Chinese_Chess_v3.Game.Core.Players.TimerMode.CountUp && modeItem.GetIndex(live) == 1);
  }

  // [display] fps: one of 30/60/120/144, default 60; round trip through the file; invalid values reset.
  static void Fps(string dir) {
    string path = Path.Combine(dir, "fps", "settings.ini");
    var w = new List<string>();
    var s = PlayerSettingsFile.Load(path, w);
    C("fps: default 60 and VSync true, written under [display]", s.FrameRate.VSync && s.FrameRate.Fps == 60 && FrameRateSettings.FpsOptions.SequenceEqual(new[] { 30, 60, 120, 144, 0 })
      && IniDocument.Parse(File.ReadAllText(path)).TryGetValue("display", "fps", out var v) && v == "60");
    s.FrameRate.Fps = 144;
    C("fps: saved", PlayerSettingsFile.Save(s, path) && File.ReadAllText(path).Contains("fps = 144"));
    C("fps: reload gives 144", PlayerSettingsFile.Load(path).FrameRate.Fps == 144);
    C("fps: clone / equality include it", PlayerSettingsFile.Clone(s).FrameRate.Fps == 144 && !PlayerSettingsFile.AreEqual(s, PlayerSettings.Defaults));
    s.FrameRate.Fps = 0;
    s.FrameRate.VSync = false;
    C("fps: unlimited and VSync saved", PlayerSettingsFile.Save(s, path));
    var unlimited = PlayerSettingsFile.Load(path);
    C("fps: unlimited sentinel and VSync round trip", unlimited.FrameRate.Fps == 0 && !unlimited.FrameRate.VSync && unlimited.FrameRate.EffectiveFps == 200);
    var clone = PlayerSettingsFile.Clone(unlimited);
    C("fps: unlimited and VSync clone", clone.FrameRate.Fps == 0 && !clone.FrameRate.VSync && PlayerSettingsFile.AreEqual(clone, unlimited));
    var oldRate = TimerSettings.GameAnimationFPS;
    var oldVSync = TimerSettings.VSync;
    int notifications = 0;
    void Changed(bool value) { notifications++; }
    TimerSettings.VSync = true;
    TimerSettings.VSyncChanged += Changed;
    try {
      unlimited.FrameRate.Apply();
      C("fps: unlimited applies 200 and VSync live change", TimerSettings.GameAnimationFPS == 200 && !TimerSettings.VSync && notifications == 1);
      unlimited.FrameRate.Apply();
      C("vsync: unchanged setting does not repeat notifications", notifications == 1);
    } finally {
      TimerSettings.VSyncChanged -= Changed;
      TimerSettings.GameAnimationFPS = oldRate;
      TimerSettings.VSync = oldVSync;
    }
    s.FrameRate.Fps = 144;
    PlayerSettingsFile.Save(s, path);
    foreach (var bad in new[] { "75", "abc", "-60", "60.0" }) {
      File.WriteAllText(path, File.ReadAllText(path).Replace("fps = 144", "fps = " + bad).Replace("fps = 60", "fps = " + bad));
      w.Clear(); var r = PlayerSettingsFile.Load(path, w);
      C($"fps: invalid '{bad}' -> default 60, file reset", r.FrameRate.Fps == 60 && w.Any(x => x.Contains("fps")) && File.ReadAllText(path).Contains("fps = 60"));
    }
    File.WriteAllText(path, Lines("[display]", "fps = 30"));
    C("fps: 30 accepted", PlayerSettingsFile.Load(path).FrameRate.Fps == 30);
  }

  static void Ini() {
    string text = "\uFEFF# top\r\nglobal = 1\r\n\r\n[A]\r\n; c\r\nk = v = w # not a comment\r\nK = later\r\n[b]\r\nx=\r\n";
    C("ini: parses", IniDocument.TryParse(text, out var d, out var err));
    C("ini: global section", d.TryGetValue("", "global", out var g) && g == "1");
    C("ini: value keeps = and #", d.TryGetValue("a", "k", out _) && d.Entries.First(e => e.Section == "A").Value == "v = w # not a comment");
    C("ini: key case-insensitive, last wins", d.TryGetValue("a", "k", out var k) && k == "later" && d.IsRepeated("A", "K"));
    C("ini: empty value", d.TryGetValue("B", "x", out var x) && x == "");
    C("ini: missing key", !d.TryGetValue("A", "nope", out _));
    C("ini: unchanged round trip", d.ToString() == Lines("# top", "global = 1", "", "[A]", "; c", "k = v = w # not a comment", "K = later", "[b]", "x="));

    foreach (var bad in new[] { "just text", "[open", "[]", "= value", "a = 1\n\0\0" })
      C($"ini: malformed \"{bad.Replace("\0", "\\0").Replace("\n", "\\n")}\"", !IniDocument.TryParse(bad, out _, out var e) && !string.IsNullOrEmpty(e));
    C("ini: empty text parses", IniDocument.TryParse("", out var empty, out _) && empty.ToString() == "");

    var doc = IniDocument.Parse(Lines("[a]", "x = 1", "", "[b]", "y = 2"));
    doc.AddEntry("a", "z", "3", new[] { "about z" });
    doc.AddEntry("c", "w", "4");
    doc.SetValue("b", "y", "20");
    C("ini: add into section / new section / set value", doc.ToString() == Lines("[a]", "x = 1", "", "# about z", "z = 3", "", "[b]", "y = 20", "", "[c]", "w = 4"));
    C("ini: comment before entry", doc.InsertCommentBefore("B", "Y", "note") && doc.ToString().Contains(Lines("[b]", "# note", "y = 20")));
    bool threw = false; try { doc.SetValue("a", "x", "two\nlines"); } catch (ArgumentException) { threw = true; }
    C("ini: multi-line value rejected", threw);
  }

  static string ReplaceFirst(string text, string a, string b) { int i = text.IndexOf(a); return i < 0 ? text : text.Substring(0, i) + b + text.Substring(i + a.Length); }
  const GameKind T = GameKind.Traditional, DH = GameKind.DarkHalf, OH = GameKind.OpenHalf, TK = GameKind.ThreeKingdoms;

  static void Load(string dir) {
    string path = Path.Combine(dir, "sub", "settings.ini");
    var defaults = PlayerSettings.Defaults;

    // Missing file: created from the defaults.
    var w = new List<string>();
    var s = PlayerSettingsFile.Load(path, w);
    C("load: missing file created", File.Exists(path) && w.Count == 1);
    C("load: missing file -> defaults", s.Rules.RulesFor(T).TotalTimeMinutes == 30 && s.Rules.RulesFor(TK).StepTimeSeconds == 300 && s.Hints.ShowLegalMoveHints && s.Input.WheelScrollStep == 30f && s.Folders.EndgameUserFolder == "" && s.Folders.OpeningUserFolder == "");
    string generated = File.ReadAllText(path);
    C("load: generated file has every key", PlayerSettingsFile.KeyNames.All(k => generated.Contains(NL + k.Key + " =")));
    C("load: generated file documents keys", generated.Contains("預設值：30") && Enum.GetValues<GameKind>().All(k => generated.Contains("[" + PlayerSettingsFile.RulesSection(k) + "]")) && !generated.Contains("[timer]") && generated.Contains("[endgame]") && generated.Contains("[opening]"));
    w.Clear(); PlayerSettingsFile.Load(path, w);
    C("load: generated file reloads clean and unchanged", w.Count == 0 && File.ReadAllText(path) == generated);
    C("load: generated text equals Generate(defaults)", generated == PlayerSettingsFile.Generate(defaults));

    // Malformed: backed up, recreated; a second backup never overwrites the first.
    File.WriteAllText(path, "this is not ini\n");
    w.Clear(); s = PlayerSettingsFile.Load(path, w);
    C("load: malformed backed up to .bak", File.Exists(path + ".bak") && File.ReadAllText(path + ".bak") == "this is not ini\n");
    C("load: malformed recreated with defaults", File.ReadAllText(path) == generated && s.Rules.RulesFor(T).TotalTimeMinutes == 30 && w.Count == 1);
    File.WriteAllText(path, "[broken\n");
    PlayerSettingsFile.Load(path);
    C("load: second malformed -> newest in .bak, previous rotated to .bak2", File.ReadAllText(path + ".bak") == "[broken\n" && File.ReadAllText(path + ".bak2") == "this is not ini\n");
    File.WriteAllText(path, "[third\n");
    PlayerSettingsFile.Load(path);
    C("load: third malformed -> .bak/.bak2/.bak3 newest to oldest", File.ReadAllText(path + ".bak") == "[third\n" && File.ReadAllText(path + ".bak2") == "[broken\n" && File.ReadAllText(path + ".bak3") == "this is not ini\n");

    // Partial file: valid values kept, missing keys added, comments and unknown keys kept.
    string partial = Lines("# my own note", "[RULES.TRADITIONAL]", "total_minutes = 10", "  step_seconds=45  ", "", "[hints]", "legal_moves = off", "colour = blue");
    File.WriteAllText(path, partial);
    w.Clear(); s = PlayerSettingsFile.Load(path, w);
    C("load: partial values used", s.Rules.RulesFor(T).TotalTimeMinutes == 10 && s.Rules.RulesFor(T).StepTimeSeconds == 45 && s.Rules.RulesFor(DH).TotalTimeMinutes == 30 && !s.Hints.ShowLegalMoveHints && s.Hints.ShowHangingPieceHints);
    string repaired = File.ReadAllText(path);
    C("load: partial keeps user lines", repaired.StartsWith(Lines("# my own note", "[RULES.TRADITIONAL]", "total_minutes = 10", "  step_seconds=45  ")) && repaired.Contains("legal_moves = off") && repaired.Contains("colour = blue"));
    C("load: partial missing keys added", PlayerSettingsFile.KeyNames.All(k => IniDocument.Parse(repaired).TryGetValue(k.Section, k.Key, out _)));
    C("load: partial warned per missing key + unknown", w.Count(m => m.Contains("missing")) == PlayerSettingsFile.KeyNames.Count - 3 && w.Count(m => m.Contains("unknown")) == 1);
    C("load: missing key went into its existing section", repaired.IndexOf("increment_seconds") < repaired.IndexOf("[hints]"));
    w.Clear(); PlayerSettingsFile.Load(path, w);
    C("load: repaired file reloads with only the unknown-key warning", w.Count == 1 && w[0].Contains("unknown") && File.ReadAllText(path) == repaired);

    // Invalid values: default used, value reset in the file with the old value noted.
    File.WriteAllText(path, ReplaceFirst(repaired.Replace("total_minutes = 10", "total_minutes = abc").Replace("legal_moves = off", "legal_moves = maybe"), "mode = CountDown", "mode = 1")
      .Replace("wheel_scroll_step = 30", "wheel_scroll_step = 9999"));
    w.Clear(); s = PlayerSettingsFile.Load(path, w);
    C("load: invalid -> defaults", s.Rules.RulesFor(T).TotalTimeMinutes == 30 && s.Hints.ShowLegalMoveHints && s.Rules.RulesFor(T).TimerMode == TimerMode.CountDown && s.Input.WheelScrollStep == 30f && s.Rules.RulesFor(T).StepTimeSeconds == 45);
    C("load: invalid warned", w.Count(m => m.Contains("invalid")) == 4);
    string fixedText = File.ReadAllText(path);
    C("load: invalid reset in file, old value noted", fixedText.Contains("total_minutes = 30") && fixedText.Contains("「abc」") && fixedText.Contains("legal_moves = true") && fixedText.Contains("mode = CountDown"));
    w.Clear(); PlayerSettingsFile.Load(path, w);
    C("load: fixed file reloads without invalid warnings", !w.Any(m => m.Contains("invalid")));

    // Value forms.
    File.WriteAllText(path, Lines("[rules.traditional]", "mode = countup", "step_timer = No", "[input]", "wheel_scroll_step = 12.5", "[player]", "name =", "[endgame]", "user_folder = puzzles"));
    s = PlayerSettingsFile.Load(path);
    C("load: enum / bool words / float / empty string", s.Rules.RulesFor(T).TimerMode == TimerMode.CountUp && !s.Rules.RulesFor(T).StepTimerEnabled && s.Rules.RulesFor(DH).TimerMode == TimerMode.CountDown && s.Input.WheelScrollStep == 12.5f && s.Names.PlayerName == "");
    C("settings: relative endgame folder under the user data folder", s.Folders.ResolvedEndgameUserFolder == Path.GetFullPath(Path.Combine(SystemSettings.UserDataFolder, "puzzles")));
    C("settings: empty endgame folder -> default", PlayerSettings.Defaults.Folders.ResolvedEndgameUserFolder == SystemSettings.DefaultUserEndgameFolder);

    // Save keeps the file's comments, updates values.
    File.WriteAllText(path, Lines("# keep me", "[hints]", "legal_moves = true"));
    var toSave = PlayerSettings.Defaults; toSave.Hints.ShowLegalMoveHints = false; toSave.Rules.RulesFor(T).TotalTimeMinutes = 15;
    C("save: written", PlayerSettingsFile.Save(toSave, path));
    string saved = File.ReadAllText(path);
    C("save: comments kept, values updated, keys added", saved.StartsWith(Lines("# keep me", "[hints]", "legal_moves = false")) && saved.Contains("total_minutes = 15"));
    var back = PlayerSettingsFile.Load(path);
    C("save: reload gives the saved values", !back.Hints.ShowLegalMoveHints && back.Rules.RulesFor(T).TotalTimeMinutes == 15 && back.Rules.RulesFor(OH).TotalTimeMinutes == 30);

    // Save: missing / incomplete / unknown lines / malformed (backup) / atomic (no temp left).
    string spath = Path.Combine(dir, "save", "settings.ini");
    var sv = PlayerSettings.Defaults; sv.Names.PlayerName = "Ann"; sv.Rules.RulesFor(DH).IsChariotRushHorseDiagonal = true;
    C("save: missing file created", PlayerSettingsFile.Save(sv, spath) && File.ReadAllText(spath) == PlayerSettingsFile.Generate(sv));
    File.WriteAllText(spath, Lines("# mine", "[rules.dark_half]", "chariot_rush_horse_diagonal = false", "; keep", "[x]", "unknown = 1"));
    sv.Hints.ShowHangingPieceHints = false;
    C("save: incomplete file saved", PlayerSettingsFile.Save(sv, spath));
    string st = File.ReadAllText(spath);
    C("save: comments and unknown lines kept, values set, missing keys added",
      st.StartsWith(Lines("# mine", "[rules.dark_half]", "chariot_rush_horse_diagonal = true", "; keep")) && st.Contains(Lines("[x]", "unknown = 1")) && st.Contains("hanging_pieces = false")
      && PlayerSettingsFile.KeyNames.All(k => IniDocument.Parse(st).TryGetValue(k.Section, k.Key, out _)));
    C("save: missing key went into its existing section", st.IndexOf("can_capture_hidden_piece") < st.IndexOf("[x]"));
    var sback = PlayerSettingsFile.Load(spath);
    C("save: reload gives saved values", sback.Names.PlayerName == "Ann" && sback.Rules.RulesFor(DH).IsChariotRushHorseDiagonal && !sback.Rules.RulesFor(OH).IsChariotRushHorseDiagonal && !sback.Hints.ShowHangingPieceHints);
    C("save: no temp file left, no backup for a good file", !File.Exists(spath + ".tmp") && !File.Exists(spath + ".bak"));
    File.WriteAllText(spath, "garbage line\n");
    C("save: malformed file saved", PlayerSettingsFile.Save(sv, spath));
    C("save: malformed backed up, then replaced", File.ReadAllText(spath + ".bak") == "garbage line\n" && File.ReadAllText(spath) == PlayerSettingsFile.Generate(sv));
    File.WriteAllText(spath, "[again\n");
    PlayerSettingsFile.Save(sv, spath);
    C("save: second backup rotates", File.ReadAllText(spath + ".bak") == "[again\n" && File.ReadAllText(spath + ".bak2") == "garbage line\n");

    // Copy / Clone / AreEqual / ApplyTo (the settings screen's working copy and live rules).
    var ca = PlayerSettings.Defaults; ca.Names.PlayerName = "Bo"; ca.Rules.RulesFor(T).TotalTimeMinutes = 12; ca.Rules.RulesFor(T).TimerMode = TimerMode.CountUp; ca.Input.WheelScrollStep = 44.5f; ca.Rules.RulesFor(T).HorseLegCanBeHobbled = false; ca.Rules.RulesFor(DH).IsChariotRushHorseDiagonal = true; ca.Folders.EndgameUserFolder = "mine";
    var cb = PlayerSettingsFile.Clone(ca);
    C("copy: clone equals the original", !ReferenceEquals(ca, cb) && PlayerSettingsFile.AreEqual(ca, cb) && cb.Names.PlayerName == "Bo" && cb.Rules.RulesFor(T).TimerMode == TimerMode.CountUp && cb.Rules.RulesFor(DH).IsChariotRushHorseDiagonal && cb.Input.WheelScrollStep == 44.5f && cb.Folders.EndgameUserFolder == "mine");
    cb.Hints.ShowLegalMoveHints = false;
    C("copy: AreEqual sees a difference, the original is untouched", !PlayerSettingsFile.AreEqual(ca, cb) && ca.Hints.ShowLegalMoveHints);
    PlayerSettingsFile.Copy(ca, cb);
    C("copy: Copy restores", PlayerSettingsFile.AreEqual(ca, cb) && cb.Hints.ShowLegalMoveHints);
    cb.Rules.RulesFor(OH).IsAllowChainCapture = true;
    C("copy: AreEqual sees a difference in one kind's rules", !PlayerSettingsFile.AreEqual(ca, cb) && !ca.Rules.RulesFor(OH).IsAllowChainCapture);
    PlayerSettingsFile.Copy(ca, cb);
    var live = new GameRuleSets(); var liveT = live[T];
    ca.Rules.ApplyTo(live);
    C("applyto: same objects updated per kind, equals CreateRules", ReferenceEquals(live[T], liveT) && liveT.TotalTimeLimit == TimeSpan.FromMinutes(12) && liveT.TimerMode == TimerMode.CountUp && !liveT.CanHorseLegHobbled && !liveT.IsChariotRushHorseDiagonal
      && live[DH].IsChariotRushHorseDiagonal && live[DH].TimerMode == TimerMode.CountDown && liveT.CanElephantEyeBlocked == ca.Rules.RulesFor(T).CreateRules().CanElephantEyeBlocked && live[DH].IsCannonMustJumpToCapture == ca.Rules.RulesFor(DH).IsCannonMustJumpToCapture);

    // Rules built from the settings reach the game.
    var rs = PlayerSettings.Defaults; var rt = rs.Rules.RulesFor(T); rt.TotalTimeMinutes = 7; rt.StepTimeSeconds = 90; rt.IncrementSeconds = 5; rt.CanGeneralSeeGeneral = true; rt.EndGameWhenTimesUp = false;
    var gm = new GameManager(rs.Rules.CreateRuleSets());
    C("rules: clocks from settings", gm.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(7) && gm.Player2.Timer.StepTimeLimit == TimeSpan.FromSeconds(90) && gm.Player1.Timer.IncrementPerMove == TimeSpan.FromSeconds(5));
    C("rules: toggles from settings", gm.Board.GameRules.CanGeneralSeeGeneral && !gm.Board.GameRules.EndGameWhenTimesUp);
    var plain = new GameManager();
    C("rules: default GameManager keeps the old clocks", plain.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(30) && plain.Player1.Timer.StepTimeLimit == TimeSpan.FromMinutes(5) && !plain.Board.GameRules.CanGeneralSeeGeneral);

    // Dark-chess rule keys: defaults match Rules, file round trip, CreateRules passes them on.
    var dr = new Rules(); var dd = PlayerSettings.Defaults.Rules.RulesFor(DH);
    C("dark: defaults equal Rules defaults", dd.CanCaptureHiddenPiece == dr.CanCaptureHiddenPiece && dd.IsCaptureHiddenPieceStrongerSuicide == dr.IsCaptureHiddenPieceStrongerSuicide
      && dd.IsAllowChainCapture == dr.IsAllowChainCapture && dd.IsChariotRushHorseDiagonal == dr.IsChariotRushHorseDiagonal && dd.IsCannonMustJumpToCapture == dr.IsCannonMustJumpToCapture);
    C("dark: generated file has a commented [rules.dark_half] section", generated.Contains("[rules.dark_half]") && generated.Contains("capture_hidden_stronger_suicide = true") && generated.Contains("暗吃"));
    var dkAll = PlayerSettings.Defaults; var dk = dkAll.Rules.RulesFor(DH);
    dk.CanCaptureHiddenPiece = true; dk.IsCaptureHiddenPieceStrongerSuicide = false; dk.IsAllowChainCapture = true; dk.IsChariotRushHorseDiagonal = true; dk.IsCannonMustJumpToCapture = false;
    File.WriteAllText(path, PlayerSettingsFile.Generate(dkAll));
    var dl = PlayerSettingsFile.Load(path).Rules.RulesFor(DH);
    C("dark: every key round-trips through the file", dl.CanCaptureHiddenPiece && !dl.IsCaptureHiddenPieceStrongerSuicide && dl.IsAllowChainCapture && dl.IsChariotRushHorseDiagonal && !dl.IsCannonMustJumpToCapture);
    var dgm = new GameManager(dkAll.Rules.CreateRuleSets()); dgm.StartHalfCenter(true, HalfCenterDealer.Create(1)); var dgr = dgm.Rules;
    C("dark: CreateRuleSets passes them to a 暗棋半盤 game", dgr.IsHiddenChess && dgr.CanCaptureHiddenPiece && !dgr.IsCaptureHiddenPieceStrongerSuicide && dgr.IsAllowChainCapture && dgr.IsChariotRushHorseDiagonal && !dgr.IsCannonMustJumpToCapture);
    File.WriteAllText(path, Lines("[rules.dark_half]", "can_capture_hidden_piece = maybe"));
    dl = PlayerSettingsFile.Load(path).Rules.RulesFor(DH);
    C("dark: invalid value -> default", !dl.CanCaptureHiddenPiece);

    // Per-kind sections hold only their kind's keys; 暗棋/揭棋 are not settings.
    var gdoc = IniDocument.Parse(generated);
    bool Has(GameKind k, string key) => gdoc.TryGetValue(PlayerSettingsFile.RulesSection(k), key, out _);
    C("kinds: every section has the timer keys", Enum.GetValues<GameKind>().All(k => new[] { "total_minutes", "step_seconds", "increment_seconds", "step_timer", "mode", "lose_on_time_up" }.All(key => Has(k, key))));
    C("kinds: full-board keys only in traditional / flip", Has(T, "horse_leg_blocks") && Has(GameKind.Flip, "general_can_see_general") && !Has(DH, "horse_leg_blocks") && !Has(TK, "general_can_see_general"));
    C("kinds: hidden-capture keys only in dark_half", Has(DH, "can_capture_hidden_piece") && Has(DH, "capture_hidden_stronger_suicide") && !Has(OH, "can_capture_hidden_piece") && Has(OH, "allow_chain_capture") && Has(OH, "cannon_must_jump"));
    C("kinds: three_kingdoms has win_condition and the 14 team keys (no team_setup)", !Has(TK, "team_setup") && Has(TK, "win_condition") && Has(TK, "team_red_chariot") && Has(TK, "team_black_soldier")
      && !Has(T, "win_condition") && !Has(T, "team_red_chariot") && !Has(TK, "cannon_must_jump"));
    C("kinds: no is_hidden_chess / [timer] / [rules] / [dark_chess]", !generated.Contains("is_hidden_chess") && !generated.Contains("[rules]") && !generated.Contains("[dark_chess]"));
    var tk = PlayerSettings.Defaults; tk.Rules.RulesFor(TK).HalfCrossWinCondition = HalfCrossWinCondition.FirstTo200; tk.Rules.RulesFor(TK).HalfCrossTeams = Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms.ThreeKingdomsTeamSplit.Standard.With(Chinese_Chess_v3.Game.Core.Pieces.PieceColor.Red, Chinese_Chess_v3.Game.Core.Pieces.PieceType.Chariot, 3); tk.Rules.RulesFor(OH).IsAllowChainCapture = true;
    File.WriteAllText(path, PlayerSettingsFile.Generate(tk));
    var tkl = PlayerSettingsFile.Load(path);
    C("kinds: 三國 choices and per-kind values round-trip", tkl.Rules.RulesFor(TK).HalfCrossWinCondition == HalfCrossWinCondition.FirstTo200 && tkl.Rules.RulesFor(TK).HalfCrossTeams.TeamOf(Chinese_Chess_v3.Game.Core.Pieces.PieceColor.Red, Chinese_Chess_v3.Game.Core.Pieces.PieceType.Chariot) == 3
      && tkl.Rules.RulesFor(OH).IsAllowChainCapture && !tkl.Rules.RulesFor(DH).IsAllowChainCapture && PlayerSettingsFile.AreEqual(tk, tkl));
    var tkr = tk.Rules.CreateRuleSets();
    C("kinds: 三國 choices reach the ThreeKingdoms rules only", tkr[TK].HalfCrossWinCondition == HalfCrossWinCondition.FirstTo200 && tkr[TK].HalfCrossTeams.PieceCount(3) == 12 && tkr[T].HalfCrossTeams.PieceCount(3) == 10 && tkr[T].HalfCrossWinCondition == HalfCrossWinCondition.Points && PlayerSettings.Defaults.Rules.RulesFor(TK).HalfCrossWinCondition == HalfCrossWinCondition.Points);
    C("kinds: OptionsFor matches the agreed lists", RuleSettings.OptionsFor(T).Count == 6 && RuleSettings.OptionsFor(DH).Count == 7 && RuleSettings.OptionsFor(OH).Count == 5 && RuleSettings.OptionsFor(TK).Count == 0
      && !RuleSettings.OptionsFor(OH).Contains(RuleOption.CanCaptureHiddenPiece));
  }
}
