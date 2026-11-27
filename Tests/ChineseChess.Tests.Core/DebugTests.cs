/* ----- ----- ----- ----- */
// DebugTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.2
/* ----- ----- ----- ----- */

using System;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Application.Settings;
using Engine.Diagnostics;
using Engine.Logging;
static class DebugTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  public static void Run(ref int f) {
    var keys = PlayerSettingsFile.KeyNames;
    var debugKeys = new[] { "verbose_log", "console_trace", "label_backgrounds", "layout_outlines", "star_effect_frames", "show_fps", "show_network_latency" };
    C("debug: [debug] has the seven keys", debugKeys.All(k => keys.Contains(("debug", k))));
    C("debug: old [log] debug key is gone", !keys.Any(k => k.Section == "log"));
    var d = PlayerSettings.Defaults;
    C("debug: defaults (logs, label frames, text-box outlines on; star frames, readouts off)", d.Debug.VerboseLog && d.Debug.ConsoleTrace && d.Debug.LabelBackgrounds && d.Debug.LayoutOutlines && !d.Debug.StarEffectFrames && !d.Debug.ShowFps && !d.Debug.ShowNetworkLatency);
    var gen = PlayerSettingsFile.Generate(d);
    C("debug: generated file has [debug] section, no [log]", gen.Contains("[debug]") && !gen.Contains("[log]") && gen.Contains("label_backgrounds = true") && gen.Contains("verbose_log = true"));
    C("debug: label frame description keeps the persisted key", gen.Contains("標籤紅框") && gen.Contains("只有 DEBUG 等級紀錄內容畫 1 單位細紅框") && gen.Contains("label_backgrounds = true"));
    var path = Path.Combine(Path.GetTempPath(), "cc3-debug-" + Guid.NewGuid().ToString("N") + ".ini");
    try {
      var s = PlayerSettings.Defaults; s.Debug.ShowFps = true; s.Debug.LabelBackgrounds = false; s.Debug.VerboseLog = false;
      C("debug: saved", PlayerSettingsFile.Save(s, path));
      var r = PlayerSettingsFile.Load(path);
      C("debug: reload keeps the switches", r.Debug.ShowFps && r.Debug.LayoutOutlines && !r.Debug.VerboseLog && !r.Debug.LabelBackgrounds);
      C("debug: clone / equality include them", PlayerSettingsFile.Clone(s).Debug.ShowFps && !PlayerSettingsFile.AreEqual(s, PlayerSettings.Defaults));
    } finally { File.Delete(path); }
    var game = SettingsMenuContent.PagesFor(SettingsScreen.Game);
    var dbg = game.Last();
    C("debug: DEBUG tab sections 紀錄/視覺除錯/效能與連線", dbg.Title == "開發人員選項" && dbg.Sections.Count == 3 && dbg.Sections[0].Header.Contains("紀錄") && dbg.Sections[1].Header.Contains("視覺除錯") && dbg.Sections[2].Header.Contains("效能與連線"));
    C("debug: DEBUG tab rows", dbg.Sections.SelectMany(x => x.Items).Select(i => i.Name)
        .SequenceEqual(new[] { "除錯訊息", "主控台追蹤訊息", "標籤紅框", "排版外框", "星空特效範圍框", "顯示 FPS", "顯示網路延遲" })
      && dbg.Sections.SelectMany(x => x.Items).All(i => i.Kind == SettingsItemKind.Toggle && i.IsImplemented));
    C("debug: DEBUG 訊息 no longer on the 遊戲 tab", !game[2].Sections.SelectMany(x => x.Items).Any(i => i.Name == "除錯訊息"));
    var t = PlayerSettings.Defaults; t.Debug.LabelBackgrounds = false; t.Debug.ShowFps = true; t.Debug.VerboseLog = false; t.Names.PlayerName = "Ann";
    dbg.ResetToDefaults(t, PlayerSettings.Defaults);
    C("debug: 恢復初始 on DEBUG resets only the debug switches", t.Debug.LabelBackgrounds && !t.Debug.ShowFps && t.Debug.VerboseLog && t.Names.PlayerName == "Ann");
    var lb = (SettingsToggleItem)dbg.Sections[1].Items[0]; lb.Set(t, false);
    C("debug: toggle edits [debug] label_backgrounds", !t.Debug.LabelBackgrounds && !lb.Get(t));
    var saved = (DebugOptions.VerboseLog, DebugOptions.ConsoleTrace, DebugOptions.LabelBackgrounds, DebugOptions.LayoutOutlines, DebugOptions.StarEffectFrames, DebugOptions.ShowFps, DebugOptions.ShowNetworkLatency);
    new DebugSettings { VerboseLog = false, ConsoleTrace = false, LabelBackgrounds = true, LayoutOutlines = true, StarEffectFrames = true, ShowFps = true, ShowNetworkLatency = true }.Apply();
    C("debug: DebugSettings.Apply pushes all seven", !DebugOptions.VerboseLog && !DebugOptions.ConsoleTrace && DebugOptions.LabelBackgrounds && DebugOptions.LayoutOutlines && DebugOptions.StarEffectFrames && DebugOptions.ShowFps && DebugOptions.ShowNetworkLatency);
    var outW = Console.Out; var sw = new StringWriter(); Console.SetOut(sw);
    try { AppLogger.Log("dbg-hidden", LogLevel.DEBUG); DebugOptions.VerboseLog = true; AppLogger.Log("dbg-shown", LogLevel.DEBUG); }
    finally { Console.SetOut(outW); }
    C("debug: AppLogger DEBUG lines follow DebugOptions.VerboseLog", !sw.ToString().Contains("dbg-hidden") && sw.ToString().Contains("dbg-shown"));
    (DebugOptions.VerboseLog, DebugOptions.ConsoleTrace, DebugOptions.LabelBackgrounds, DebugOptions.LayoutOutlines, DebugOptions.StarEffectFrames, DebugOptions.ShowFps, DebugOptions.ShowNetworkLatency) = saved;
    var fc = new FrameRateCounter(0.5);
    fc.AddFrame(10.0);
    C("fps: nothing before the first sample", fc.FramesPerSecond == null);
    for (int i = 1; i <= 30; i++) fc.AddFrame(10.0 + i / 60.0);
    C("fps: 60 Hz frames measure 60", fc.FramesPerSecond.HasValue && Math.Abs(fc.FramesPerSecond.Value - 60) < 1e-6);
    for (int i = 1; i <= 15; i++) fc.AddFrame(10.5 + i / 30.0);
    C("fps: next sample at 30 Hz measures 30", Math.Abs(fc.FramesPerSecond.Value - 30) < 1e-6);
    fc.AddFrame(5.0);
    C("fps: a clock going back restarts the sample, keeps the last value", Math.Abs(fc.FramesPerSecond.Value - 30) < 1e-6);
    fc.Reset();
    C("fps: Reset forgets the measurement", fc.FramesPerSecond == null);
    bool threw = false; try { new FrameRateCounter(0); } catch (ArgumentOutOfRangeException) { threw = true; }
    C("fps: non-positive sample time rejected", threw);
    f += F;
  }
}
