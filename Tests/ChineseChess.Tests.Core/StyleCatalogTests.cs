/* ----- ----- ----- ----- */
// StyleCatalogTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Linq;

using Engine.Styles;
using Engine.Styles.Catalog;

static class StyleCatalogTests {
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    bool Rejects(Action action) { try { action(); return false; } catch (ArgumentException) { return true; } }

    // No graphics backend is needed to enumerate or register lazy factories.
    var catalog = StyleCatalog.CreateDefault();
    var kinds = Enum.GetValues<ComponentKind>();
    C("style catalog: all eleven component kinds are covered", kinds.Length == 11 && kinds.All(k => catalog.ForKind(k).Count > 0));
    C("style catalog: global names are non-empty and unique", catalog.All.All(e => !string.IsNullOrWhiteSpace(e.Name)) && catalog.All.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == catalog.All.Count);
    C("style catalog: each kind owns its entries and unique names", kinds.All(k => catalog.ForKind(k).All(e => e.Kind == k) && catalog.ForKind(k).Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == catalog.ForKind(k).Count));
    C("style catalog: flat list equals the disjoint union of every kind", kinds.Sum(k => catalog.ForKind(k).Count) == catalog.All.Count && kinds.SelectMany(k => catalog.ForKind(k)).ToHashSet().SetEquals(catalog.All));
    C("style catalog: all entries have lazy factories", catalog.All.All(e => e.Factory != null));
    foreach (var kind in kinds) {
      int minimum = kind == ComponentKind.Button ? 7 : kind == ComponentKind.Label ? 6 : kind is ComponentKind.Frame or ComponentKind.DialogPanel ? 8 : 6;
      C("style catalog: " + kind + " meets the example minimum", catalog.ForKind(kind).Count >= minimum);
    }
    C("style catalog: eight named new button examples", new[] { "FilledPrimary", "Outline", "Ghost", "Danger", "Pill", "FlatTile", "Gradient", "SoftRaised" }.All(n => catalog.ForKind(ComponentKind.Button).Any(e => e.Name == "Button/" + n)));
    C("style catalog: labels cover all seven roles", new[] { "Title", "Heading", "Body", "Caption", "MutedHint", "Error", "Success" }.All(n => catalog.ForKind(ComponentKind.Label).Any(e => e.Name == "Label/" + n)));
    C("style catalog: every original frame identity appears in frames and dialog panels", FrameStyles.All.All(f => catalog.ForKind(ComponentKind.Frame).Any(e => e.Name == "Frame/" + f.Kind) && catalog.ForKind(ComponentKind.DialogPanel).Any(e => e.Name == "DialogPanel/" + f.Kind)));
    C("style catalog: every original frame name is retained in the catalog", FrameStyles.All.All(f => catalog.ForKind(ComponentKind.Frame).Any(e => e.Description == f.Name) && catalog.ForKind(ComponentKind.DialogPanel).Any(e => e.Description == f.Name)));
    C("style catalog: frame factories preserve original names and objects", FrameStyles.All.All(f => ReferenceEquals(catalog.ForKind(ComponentKind.Frame).Single(e => e.Name == "Frame/" + f.Kind).Factory(), f)));
    C("style catalog: every factory returns a compatible reusable style", catalog.All.All(e => {
      object style = e.Factory();
      return e.Kind switch {
        ComponentKind.Button => style is IButtonDrawStyle,
        ComponentKind.Label => style is LabelStyle,
        ComponentKind.ToggleSwitch => style is ToggleSwitchStyle,
        ComponentKind.Checkbox => style is CheckboxStyle,
        ComponentKind.TextField or ComponentKind.NumberField => style is TextFieldStyle,
        ComponentKind.Dropdown => style is DropdownStyle,
        ComponentKind.Slider => style is SliderStyle,
        ComponentKind.TabBar => style is TabBarStyle,
        ComponentKind.Frame or ComponentKind.DialogPanel => style is FrameStyle or IBoxDrawStyle or BorderStyle,
        _ => false
      };
    }));
    int before = catalog.All.Count;
    int called = 0;
    object sentinel = new();
    var flatView = catalog.All;
    var kindView = catalog.ForKind(ComponentKind.Button);
    var entry = catalog.Register(ComponentKind.Button, "Game/CustomButton", () => { called++; return sentinel; }, "Custom button");
    C("style catalog: Register adds to both live read-only views", catalog.All.Count == before + 1 && flatView.Contains(entry) && kindView.Contains(entry) && entry.Description == "Custom button");
    C("style catalog: Register never invokes the factory", called == 0);
    C("style catalog: caller can invoke the registered factory", ReferenceEquals(entry.Factory(), sentinel) && called == 1);
    C("style catalog: duplicate names rejected even across kinds and casing", Rejects(() => catalog.Register(ComponentKind.Label, "game/custombutton", () => sentinel)));
    C("style catalog: duplicate rejection leaves all lists unchanged", catalog.All.Count == before + 1 && !catalog.ForKind(ComponentKind.Label).Any(e => e.Name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase)));
    C("style catalog: invalid names rejected", new[] { null, "", "  ", " leading", "trailing " }.All(n => Rejects(() => catalog.Register(ComponentKind.Button, n, () => sentinel))));
    C("style catalog: invalid kind and null factory rejected", Rejects(() => catalog.Register((ComponentKind)999, "Test/Invalid", () => sentinel)) && Rejects(() => catalog.Register(ComponentKind.Button, "Test/Null", null)));
    C("style catalog: default catalogs are independent", !StyleCatalog.CreateDefault().All.Any(e => e.Name == "Game/CustomButton"));
    var blank = new StyleCatalog();
    C("style catalog: empty catalog is independently registrable", blank.All.Count == 0 && kinds.All(k => blank.ForKind(k).Count == 0));
    fails += failed;
  }
}
