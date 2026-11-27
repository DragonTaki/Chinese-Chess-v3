using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Engine.Localization;
// The engine's localization (Lang): file format, parameters, list joining, fallbacks; and the
// game's zh-TW.json being complete for the keys the logic layer uses.
static class LangTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  public static void Run(ref int f) {
    string Game = TestPaths.Repository + "/Assets/Lang";
    var dir = Path.Combine(Path.GetTempPath(), "langtest-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(dir);
    try {
      File.WriteAllText(Path.Combine(dir, "zh-TW.json"), "// comment\n{ \"a.b\": \"甲{0}乙{1}\", \"common.list_separator\": \"、\", \"only.fallback\": \"預設\", }\n");
      File.WriteAllText(Path.Combine(dir, "en.json"), "{ \"a.b\": \"{1} then {0}\", \"common.list_separator\": \", \" }");
      Lang.Load(dir);
      C("lang: comments and trailing commas, numbered parameters", Lang.Get("a.b", 1, "x") == "甲1乙x" && Lang.CurrentLanguage == "zh-TW");
      C("lang: a list is one parameter joined by the language's separator", Lang.JoinList(new[] { "車", "馬", "炮" }) == "車、馬、炮");
      C("lang: a missing key shows the key itself", Lang.Get("no.such.key") == "no.such.key" && !Lang.Has("no.such.key"));
      Lang.Load(dir, "en");
      C("lang: another language may reorder the parameters", Lang.Get("a.b", 1, "x") == "x then 1" && Lang.JoinList(new[] { "a", "b" }) == "a, b");
      C("lang: a key missing in the language falls back to zh-TW", Lang.Get("only.fallback") == "預設");
      Lang.Load(dir, "xx");
      C("lang: a missing language file falls back to zh-TW", Lang.Get("a.b", 1, 2) == "甲1乙2");
      Lang.Use("zh-TW", new Dictionary<string, string> { ["bad"] = "{0}{1}" });
      C("lang: a text that does not fit its parameters is shown as is", Lang.Get("bad", 1) == "{0}{1}");
    } finally {
      Directory.Delete(dir, true);
      Lang.Load(Game);
    }

    // Every key the logic layer's texts use exists in zh-TW.json (scanned from the source).
    var keys = new HashSet<string>();
    foreach (var file in Directory.GetFiles(TestPaths.Repository + "/Game", "*.cs", SearchOption.AllDirectories).Where(p => !p.Contains("/obj/")))
      foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "Lang\\.Get\\(\"([a-z0-9_.]+)\""))
        keys.Add(m.Groups[1].Value);
    var missing = keys.Where(k => !Lang.Has(k)).ToList();
    C($"lang: zh-TW.json has every key the code uses ({keys.Count} keys)", missing.Count == 0);
    foreach (var k in missing) Console.WriteLine("  missing: " + k);
    f += F;
  }
}
