using Chinese_Chess_v3.Game.Application.GameLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Saves;
// LAYER-SPLIT step 4: the list models (CategoryListModel, SavedGameCatalog) and deleting a save.
static class CatalogTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  class Log : IGameLog { public List<string> L = new(); public void AddMessage(string m) => L.Add(m); }
  class Nav : INavigator { public void Show(ScreenId s) { } public bool IsShown(ScreenId s) => false; }
  class Answer : IDialogService {
    public ConfirmDialogResult Result; public List<string> Asked = new();
    public void ShowConfirm(string m, ConfirmDialogType t, Action<ConfirmDialogResult> cb) { Asked.Add(m); cb(Result); }
  }
  static SavedGame S(string file, string cat = "", PgnOrigin o = PgnOrigin.User, GameMode mode = GameMode.Normal, string date = null) =>
    new SavedGame { FileName = file, Title = Path.GetFileNameWithoutExtension(file), Category = cat, Origin = o, Mode = mode, Date = date };

  public static void Run(ref int f) {
    Model();
    Saves();
    Delete();
    f += F;
  }

  static void Model() {
    var items = new List<SavedGame> { S("b.pgn", "B"), S("a.pgn", "A", PgnOrigin.User), S("a.pgn", "A", PgnOrigin.BuiltIn), S("c.pgn", "") };
    var m = new CategoryListModel<SavedGame>(w => { w.Add("bad"); return items; });
    var warnings = m.Reload();
    C("list: warnings returned", warnings.SequenceEqual(new[] { "bad" }));
    C("list: sorted by category, file name, built-in first",
      m.Items.Select(i => $"{i.Category}/{i.FileName}/{i.Origin}").SequenceEqual(new[] { "/c.pgn/User", "A/a.pgn/BuiltIn", "A/a.pgn/User", "B/b.pgn/User" }));
    C("list: no sections = one section named null", m.Sections.Count == 1 && m.Sections[0].Name == null
      && m.Sections[0].Categories.SequenceEqual(new[] { "", "A", "B" }));
    C("list: toggle hides (null section = empty)", !m.ToggleCategory(null, "A") && !m.IsCategoryShown("", "A") && m.IsCategoryShown(null, "B"));
    m.Reload();
    C("list: hidden category kept over reload", !m.IsCategoryShown(null, "A"));
    C("list: toggle again shows", m.ToggleCategory("", "A") && m.IsCategoryShown(null, "A"));

    var s = new CategoryListModel<SavedGame>(w => items, i => i.Category == "B" ? "後手" : "先手");
    s.Reload();
    C("list: sections in ordinal order (先手 before 後手)", s.Sections.Select(x => x.Name).SequenceEqual(new[] { "先手", "後手" }));
    s.ToggleCategory("先手", "A");
    C("list: same category in another section is its own toggle", !s.IsCategoryShown("先手", "A") && s.IsCategoryShown("後手", "A"));
    C("list: empty list has no sections", new CategoryListModel<SavedGame>(w => new List<SavedGame>()).Reload().Count == 0);
  }

  static void Saves() {
    var groups = SavedGameCatalog.Group(new[] {
      S("對局_大盤_20261001-153000.pgn"), S("對局_大盤_20261001-153000_2.pgn"), S("對局_大盤_20261002-090000.pgn"),
      S("old.pgn", date: "2026.09.30"), S("nodate.pgn"),
      S("開局_順炮_20261001-100000.pgn", mode: GameMode.Opening), null });
    C("saves: groups in mode order, empty left out", groups.Select(g => g.Header).SequenceEqual(new[] { "對局", "開局" }));
    C("saves: newest first, _2 before, [Date] then no date last",
      groups[0].Saves.Select(x => x.FileName).SequenceEqual(new[] {
        "對局_大盤_20261002-090000.pgn", "對局_大盤_20261001-153000_2.pgn", "對局_大盤_20261001-153000.pgn", "old.pgn", "nodate.pgn" }));
    C("saves: SaveTime from [Date]", SavedGameCatalog.SaveTime(S("x.pgn", date: "2026.09.30")) == new DateTime(2026, 9, 30));
    C("saves: SaveTime fallback MinValue", SavedGameCatalog.SaveTime(S("x.pgn")) == DateTime.MinValue && SavedGameCatalog.SaveTime(null) == DateTime.MinValue);
    C("saves: name and time from title", SavedGameCatalog.TryGetNameAndTime(S("殘局_七星聚會_20261001-153000.pgn"), out var n, out var t)
      && n == "七星聚會" && t == new DateTime(2026, 10, 1, 15, 30, 0));
    C("saves: renamed file has no name/time", !SavedGameCatalog.TryGetNameAndTime(S("我的棋.pgn"), out _, out _));
  }

  static void Delete() {
    string dir = Path.Combine(Path.GetTempPath(), "cc-delete-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try {
      string path = Path.Combine(dir, "對局_大盤_20261001-153000.pgn");
      File.WriteAllText(path, "*");
      var saved = S(Path.GetFileName(path)) with { FilePath = path };
      C("delete: file removed", SavedGameCatalog.TryDelete(saved, out var e1) && e1 == null && !File.Exists(path));
      C("delete: missing file is not an error", SavedGameCatalog.TryDelete(saved, out _));
      bool threw = false; try { SavedGameCatalog.TryDelete(S("x.pgn"), out _); } catch (ArgumentException) { threw = true; }
      C("delete: save without a file path throws", threw);

      var game = new GameManager(); var log = new Log(); var gameLog = new GameLogComposer(game); gameLog.SetLog(log);
      var dialogs = new Answer { Result = ConfirmDialogResult.No };
      var catalog = new SavedGameCatalog(dialogs, gameLog);
      File.WriteAllText(path, "*"); int done = 0;
      catalog.ConfirmDelete(saved, () => done++);
      C("delete: asks with the confirm text, no keeps the file", dialogs.Asked.SequenceEqual(new[] { "確定要刪除這個存檔？" }) && File.Exists(path) && done == 0);
      dialogs.Result = ConfirmDialogResult.Yes;
      catalog.ConfirmDelete(saved, () => done++);
      C("delete: yes deletes, then the list reloads", !File.Exists(path) && done == 1 && log.L.Count == 0);

      if (!OperatingSystem.IsWindows()) {
        File.WriteAllText(path, "*");
        File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try {
          bool ok = SavedGameCatalog.TryDelete(saved, out var err);
          C("delete: IO error returned, not thrown", !ok && !string.IsNullOrEmpty(err) && File.Exists(path));
          catalog.ConfirmDelete(saved, () => done++);
          C("delete: failure in the game log, list still reloads", done == 2 && log.L.Count == 1 && log.L[0].StartsWith("(Delete) 刪除存檔失敗："));
        } finally { File.SetUnixFileMode(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute); }
      }
    } finally { Directory.Delete(dir, true); }
  }
}
