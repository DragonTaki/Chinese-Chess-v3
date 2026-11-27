/* ----- ----- ----- ----- */
// FrameStyleTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.4
/* ----- ----- ----- ----- */

using System;
using System.Drawing;
using System.Linq;

using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;

using Engine.Configs;
using Engine.Diagnostics;
using Engine.Platform;
using Engine.Styles;

static class FrameStyleTests {
  // The outline the filled panel strokes (radius 14), built the way the style does, as recorded points
  static System.Collections.Generic.List<PointF> RecordingOutline(FrameStyle style, RectangleF bounds, FrameTail tail) {
    var inner = new RectangleF(bounds.X + style.Inset, bounds.Y + style.Inset, bounds.Width - style.Inset * 2f, bounds.Height - style.Inset * 2f);
    using var path = (RecordingPath)FrameGeometry.CreateOutline(inner, 14f, style.ClampedTail(bounds, tail));
    return path.Points;
  }

  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }

    var all = FrameStyles.All;
    var kinds = Enum.GetValues<FrameStyleKind>();
    C("frames: eight styles including the glow + panel one", all.Count == 8 && all.Any(s => s.Kind == FrameStyleKind.GlowPanel && s.Name == "Glow + panel"));
    C("frames: one style per kind, in the kinds' order", all.Select(s => s.Kind).SequenceEqual(kinds));
    C("frames: names are non-empty and unique", all.All(s => !string.IsNullOrWhiteSpace(s.Name)) && all.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() == all.Count);
    C("frames: Of / IndexOf / At round-trip", all.All(s => FrameStyles.Of(s.Kind) == s && FrameStyles.At(FrameStyles.IndexOf(s.Kind)) == s));
    C("frames: Find by name and by kind name (any case) round-trips", all.All(s => FrameStyles.Find(s.Name) == s && FrameStyles.Find(s.Kind.ToString().ToLowerInvariant()) == s));
    C("frames: an unknown or empty name falls back to the default", FrameStyles.Find("nope") == FrameStyles.Default && FrameStyles.Find(null) == FrameStyles.Default && FrameStyles.Find("") == FrameStyles.Default);
    C("frames: an unknown kind falls back to the default", FrameStyles.Of((FrameStyleKind)999) == FrameStyles.Default && FrameStyles.IndexOf((FrameStyleKind)999) == FrameStyles.IndexOf(FrameStyles.DefaultKind));
    C("frames: At keeps the index within the list", FrameStyles.At(-3) == all[0] && FrameStyles.At(99) == all[all.Count - 1]);
    C("frames: the default is not a dashed style (no dashed kind exists) and is the filled panel", FrameStyles.DefaultKind == FrameStyleKind.FilledPanel);
    C("frames: insets are not negative", all.All(s => s.Inset >= 0f));

    // Tail position
    float top = 100f, height = 400f, radius = 20f, half = 24f;
    C("tail: inside the straight part stays where it is", FrameGeometry.ClampTailCentre(top, height, radius, half, 300f) == 300f);
    C("tail: above the straight part is moved down to it", FrameGeometry.ClampTailCentre(top, height, radius, half, 90f) == top + radius + half);
    C("tail: below the straight part is moved up to it", FrameGeometry.ClampTailCentre(top, height, radius, half, 999f) == top + height - radius - half);
    C("tail: a frame too short for the tail gets it in the middle", FrameGeometry.ClampTailCentre(0f, 40f, 10f, 24f, 5f) == 20f);
    C("tail: radius is limited to half of the shorter side", FrameGeometry.ClampRadius(50f, 100f, 30f) == 15f && FrameGeometry.ClampRadius(-5f, 100f, 30f) == 0f);

    // The setting
    var s = new DebugSettings();
    C("frames: the setting defaults to the registry's default", s.MenuFrameStyle == FrameStyles.DefaultKind);
    var key = s.Keys.First(k => k.Name == "menu_frame_style");
    C("frames: the key is written by the kind's name", key.Format() == FrameStyles.DefaultKind.ToString() && key.DefaultText == FrameStyles.DefaultKind.ToString());
    C("frames: the key takes a style name and rejects an unknown one", key.TryApply("SoftGlow") && s.MenuFrameStyle == FrameStyleKind.SoftGlow && !key.TryApply("Dashed") && s.MenuFrameStyle == FrameStyleKind.SoftGlow);
    s.Apply();
    C("frames: Apply pushes the choice to the engine's switchboard", DebugOptions.MenuFrameStyle == FrameStyleKind.SoftGlow);
    DebugOptions.MenuFrameStyle = FrameStyles.DefaultKind;

    // The developer options row was removed (author 2026-10-14): no style dropdown is offered any more
    var item = SettingsMenuContent.GamePages.SelectMany(p => p.Sections).SelectMany(x => x.Items).OfType<SettingsChoiceItem>().FirstOrDefault(i => i.Name == SettingsTexts.MenuFrameStyle);
    C("frames: the developer options no longer offer a style dropdown", item == null);

    // The bubble's area cut out of the main menu frame
    var panel = new RectangleF(0f, 100f, 200f, 400f);
    var oldFactory = GraphicsBackend.Factory;
    GraphicsBackend.Factory = RecordingFactory.Create();
    try {
      var tailShown = new FrameTail(300f, 28f, 24f);
      var filled = FrameStyles.Of(FrameStyleKind.FilledPanel);
      using var plain = (RecordingPath)filled.CreateShapePath(panel, tailShown, 0f);
      using var grown = (RecordingPath)filled.CreateShapePath(panel, tailShown, 1.5f);
      float left = panel.X + filled.Inset;
      var tip = plain.Points.OrderBy(pt => pt.X).First();
      C("cutout: the path has the tail's point at the tail's middle, depth to the left of the frame's left line", Math.Abs(tip.X - (left - 28f)) < 0.01f && Math.Abs(tip.Y - 300f) < 0.01f);
      C("cutout: nothing of the path is left of the tail's point", plain.Points.All(pt => pt.X >= tip.X - 0.01f));
      C("cutout: the tail's base is the tail's height on the left line", plain.Points.Contains(new PointF(left, 276f)) && plain.Points.Contains(new PointF(left, 324f)));
      C("cutout: the path equals the outline the frame is stroked along", plain.Points.SequenceEqual(RecordingOutline(FrameStyles.Of(FrameStyleKind.FilledPanel), panel, tailShown)));
      var gtip = grown.Points.OrderBy(pt => pt.X).First();
      C("cutout: growing moves the point further left and the base wider", gtip.X < tip.X && grown.Points.Max(pt => pt.Y) > plain.Points.Max(pt => pt.Y) - 0.01f && grown.Points.Min(pt => pt.X) < plain.Points.Min(pt => pt.X));
      C("cutout: no tail means the path stays within the frame's bounds", ((RecordingPath)filled.CreateShapePath(panel, null, 0f)).Points.All(pt => pt.X >= left - 0.01f));
      C("cutout: every style gives a path, the none style only the tail's triangle", all.All(st => { using var path = (RecordingPath)st.CreateShapePath(panel, tailShown, 1.5f); return path.Points.Count > 0; })
        && ((RecordingPath)FrameStyles.Of(FrameStyleKind.None).CreateShapePath(panel, tailShown, 0f)).Points.Max(pt => pt.X) < panel.X + FrameStyle.EdgeMargin + 2f);
    } finally { GraphicsBackend.Factory = oldFactory; }
    C("gap: every style clamps the tail like the geometry does (inside the bounds' height)", all.All(s => { var c = s.ClampedTail(panel, new FrameTail(9999f, 28f, 24f)); return c.CentreY < panel.Bottom && c.Depth == 28f; }));
    C("gap: a style clamps a tail above the frame down into it", all.All(s => s.ClampedTail(panel, new FrameTail(-50f, 28f, 24f)).CentreY > panel.Top));
    C("gap: a tail inside the straight part is not moved", all.All(s => s.ClampedTail(panel, new FrameTail(300f, 28f, 24f)).CentreY == 300f));

    // Distance between the two menu frames' outlines (design units; both frames are drawn under the same scale)
    const float MainPanelRight = 360f;
    bool sameGap = true, tipOver = true, shorter = true;
    foreach (var st in all) {
      float mainLine = MainPanelRight - st.Inset;
      float before = (MainPanelRight + st.Inset) - mainLine;   // submenu frame started at the panel edge
      float left = MenuFrameLayout.FrameLeft(MainPanelRight, st.Inset);
      float after = (left + st.Inset) - mainLine;
      float tip = left + st.Inset - MenuFrameLayout.TailDepth;
      Console.WriteLine($"frame gap {st.Name}: inset {st.Inset}, before {before}, after {after}, frame left {left}, tail tip {tip} ({mainLine - tip} past the main outline)");
      sameGap &= Math.Abs(after - MenuFrameLayout.Gap) < 0.001f;
      tipOver &= Math.Abs((mainLine - tip) - MenuFrameLayout.TailReach) < 0.001f && tip > MainPanelRight - 40f - 1f - 40f;
      shorter &= after < before + 0.001f && after <= before * 0.8f + 0.001f;
    }
    C("frame gap: every style ends up with the same outline-to-outline distance", sameGap);
    C("frame gap: the distance is smaller than before in every style (at most 0.8 of it)", shorter);
    C("frame gap: the tail's point is past the main outline by the tail reach and still in the main menu's panel", tipOver);
    C("frame gap: the default style's distance is two thirds of its old one", Math.Abs(MenuFrameLayout.Gap - 2f / 3f * 2f * FrameStyles.Default.Inset) < 1f);

    fails += failed;
  }
}

// A path that only records the end points of its lines (arcs are skipped), and a factory that makes them.
sealed class RecordingPath : IGraphicsPath {
  public readonly System.Collections.Generic.List<PointF> Points = new();
  public void StartFigure() { }
  public void CloseFigure() { }
  public void AddLine(float x1, float y1, float x2, float y2) { Points.Add(new PointF(x1, y1)); Points.Add(new PointF(x2, y2)); }
  public void AddArc(RectangleF bounds, float startAngle, float sweepAngle) { }
  public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) { }
  public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) { }
  public void Transform(IMatrix matrix) { }
  public IGraphicsPath Clone() { var c = new RecordingPath(); c.Points.AddRange(Points); return c; }
  public void Dispose() { }
}

class RecordingFactory : System.Reflection.DispatchProxy {
  public static IGraphicsFactory Create() => System.Reflection.DispatchProxy.Create<IGraphicsFactory, RecordingFactory>();
  protected override object Invoke(System.Reflection.MethodInfo method, object[] args) => method.Name == "CreatePath" ? new RecordingPath() : null;
}
