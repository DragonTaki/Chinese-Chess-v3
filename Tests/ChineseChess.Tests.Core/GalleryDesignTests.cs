/* ----- ----- ----- ----- */
// GalleryDesignTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/15
// Version: v1.1
/* ----- ----- ----- ----- */

using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Engine.Geometry;
using Engine.Platform;
using Engine.Styles;
using Engine.Styles.Catalog;
using Xunit;

[Trait("Category", "Fast")]
public sealed class GalleryDesignTests
{
    [Fact]
    public void EveryRegistrationBuildsForEveryPreviewAccent()
    {
        var catalog = StyleCatalog.CreateDefault();
        Assert.Equal(catalog.All.Count, catalog.All.Select(e => e.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var entry in catalog.All)
            foreach (var accent in DesignStyles.PreviewAccents.Append(DesignStyles.DefaultAccent))
            {
                var style = entry.Create(accent);
                Assert.NotNull(style);
                Assert.True(entry.Kind switch
                {
                    ComponentKind.Button => style is IButtonDrawStyle,
                    ComponentKind.Label => style is LabelStyle,
                    ComponentKind.ToggleSwitch => style is ToggleSwitchStyle,
                    ComponentKind.Checkbox => style is CheckboxStyle,
                    ComponentKind.TextField or ComponentKind.NumberField => style is TextFieldStyle,
                    ComponentKind.Dropdown => style is DropdownStyle,
                    ComponentKind.Slider => style is SliderStyle,
                    ComponentKind.TabBar => style is TabBarStyle,
                    _ => style is FrameStyle or IBoxDrawStyle or BorderStyle
                }, entry.Name);
            }
    }

    [Fact]
    public void EveryComponentHasDifferentShapesAndTreatmentsThatSurviveRecoloring()
    {
        var catalog = StyleCatalog.CreateDefault();
        foreach (var kind in Enum.GetValues<ComponentKind>())
        {
            var designs = catalog.ForKind(kind).Where(e => DesignStyles.SurfaceOf(e.Factory()) != null).ToArray();
            Assert.True(designs.Length >= 8);
            Assert.True(designs.Select(e => DesignStyles.SurfaceOf(e.Factory()).Shape).Distinct().Count() >= 4);
            Assert.Equal(DesignStyles.ForKind(kind).Count(), designs.Length);
            Assert.Contains(designs, e => DesignStyles.SurfaceOf(e.Factory()).CornerRadius == 0f);
            foreach (var entry in designs)
            {
                var original = DesignStyles.SurfaceOf(entry.Factory());
                foreach (var accent in DesignStyles.PreviewAccents)
                {
                    var recolored = DesignStyles.SurfaceOf(entry.Create(accent));
                    Assert.Equal(original.Shape, recolored.Shape);
                    Assert.Equal(original.Treatment, recolored.Treatment);
                    Assert.Equal(original.CornerRadius, recolored.CornerRadius);
                    // Slider tracks intentionally use a dark version of the accent.
                    if (kind != ComponentKind.Slider) Assert.Equal(accent.ToArgb(), recolored.Accent.ToArgb());
                    Assert.NotEqual(original.Accent.ToArgb(), recolored.Accent.ToArgb());
                }
            }
        }
    }

    [Fact]
    public void CuratedNamesUseOnlyPracticalShapesAndPillsAreLimitedToNaturalControls()
    {
        foreach (var kind in Enum.GetValues<ComponentKind>())
        {
            var designs = DesignStyles.ForKind(kind).ToArray();
            bool pill = kind is ComponentKind.Button or ComponentKind.TabBar or ComponentKind.ToggleSwitch or ComponentKind.Slider;
            Assert.Equal(pill ? 12 : 11, designs.Length);
            Assert.Equal(pill, designs.Any(d => d.Shape == DesignShape.Pill));
            foreach (var name in new[] { "Square-Solid", "Square-Outline", "Square-VerticalGradient", "Small-Solid", "Small-Glass", "Small-Outline",
                "Medium-Solid", "Medium-HorizontalGradient", "Large-Solid", "Large-Glow", "Large-TwoTone" })
                Assert.Contains(designs, d => d.Name == name);
            Assert.All(designs, d => Assert.Contains(d.Shape, new[] { DesignShape.Rectangle, DesignShape.SmallRadius,
                DesignShape.MediumRadius, DesignShape.LargeRadius, DesignShape.Pill }));
        }
    }

    [Fact]
    public void RenderingPreservesPathsAndGradientsAcrossStatesAndAccents()
    {
        var previous = GraphicsBackend.Factory;
        var factory = DispatchProxy.Create<IGraphicsFactory, GalleryRecordingProxy>();
        var recording = (GalleryRecordingProxy)(object)factory;
        GraphicsBackend.Factory = factory;
        try
        {
            var graphics = DispatchProxy.Create<IGraphics, GalleryRecordingProxy>();
            var signatures = new HashSet<string>();
            foreach (var design in DesignStyles.Designs)
            {
                var surface = new DesignSurface { Shape = design.Shape, Treatment = design.Treatment, Accent = Color.RoyalBlue };
                string baseline = null;
                foreach (var accent in new[] { Color.RoyalBlue, Color.Coral })
                    foreach (var state in new[] { new ButtonVisualState(true, false, false), new ButtonVisualState(true, true, false),
                        new ButtonVisualState(true, true, true), new ButtonVisualState(false, false, false) })
                    {
                        recording.Paths.Clear();
                        recording.Colors.Clear();
                        recording.Gradients.Clear();
                        surface.WithAccent(accent).DrawSurface(graphics, new LayoutF(0f, 0f, 200f, 60f), state.Enabled, state.Hovered, state.Pressed);
                        string signature = string.Join("|", recording.Paths.Select(path => string.Join(";", path.Segments)));
                        baseline ??= signature;
                        Assert.Equal(baseline, signature);
                        Assert.NotEmpty(recording.Colors);
                        if (!state.Enabled) Assert.All(recording.Colors, color => Assert.True(color.A <= 102));
                        if (design.Treatment is ColorTreatment.VerticalGradient or ColorTreatment.HorizontalGradient)
                            Assert.Single(recording.Gradients);
                    }
                signatures.Add(baseline);
            }
            Assert.True(signatures.Count >= 4);
        }
        finally { GraphicsBackend.Factory = previous; }
    }

    [Fact]
    public void ParameterlessRegistrationsAndSharedDefaultsArePreserved()
    {
        var catalog = new StyleCatalog();
        object sentinel = new object();
        var legacy = catalog.Register(ComponentKind.Button, "Custom/Legacy", () => sentinel);
        Assert.Same(sentinel, legacy.Factory());
        Assert.Same(sentinel, legacy.Create());
        Assert.Same(sentinel, legacy.Create(Color.Red));
        var original = new StatefulButtonStyle { FillColor = Color.Blue, CornerRadius = 17f };
        var entry = catalog.Register(ComponentKind.Button, "Custom/Shared", () => original);
        var recolored = Assert.IsType<StatefulButtonStyle>(entry.Create(Color.Red));
        Assert.NotSame(original, recolored);
        Assert.Equal(Color.Blue, original.FillColor);
        Assert.Equal(original.CornerRadius, recolored.CornerRadius);
        Assert.NotEqual(original.FillColor, recolored.FillColor);
        var builtIns = StyleCatalog.CreateDefault();
        foreach (var frame in FrameStyles.All)
        {
            var frameEntry = builtIns.ForKind(ComponentKind.Frame).Single(e => e.Name == "Frame/" + frame.Kind);
            Assert.Same(frame, frameEntry.Factory());
            Assert.Same(frame, frameEntry.Create());
        }
    }
}

public class GalleryRecordingProxy : DispatchProxy
{
    public readonly List<GalleryRecordingPath> Paths = new();
    public readonly List<Color> Colors = new();
    public readonly List<GradientDirection> Gradients = new();

    protected override object Invoke(MethodInfo method, object[] args)
    {
        if (method.Name == "CreatePath")
        {
            var path = new GalleryRecordingPath();
            Paths.Add(path);
            return path;
        }
        foreach (var argument in args)
            if (argument is Color color) Colors.Add(color);
        if (method.Name == "CreateLinearGradientBrush")
            Gradients.Add((GradientDirection)args[3]);
        if (method.ReturnType == typeof(IBrush)) return DispatchProxy.Create<IBrush, GalleryRecordingProxy>();
        if (method.ReturnType == typeof(IPen)) return DispatchProxy.Create<IPen, GalleryRecordingProxy>();
        if (method.ReturnType == typeof(IMatrix)) return DispatchProxy.Create<IMatrix, GalleryRecordingProxy>();
        return method.ReturnType == typeof(void) ? null : method.ReturnType.IsValueType ? Activator.CreateInstance(method.ReturnType) : null;
    }
}

public sealed class GalleryRecordingPath : IGraphicsPath
{
    public readonly List<string> Segments = new();
    public void StartFigure() => Segments.Add("Start");
    public void CloseFigure() => Segments.Add("Close");
    public void AddLine(float x1, float y1, float x2, float y2) => Segments.Add($"Line {x1} {y1} {x2} {y2}");
    public void AddArc(RectangleF bounds, float startAngle, float sweepAngle) => Segments.Add($"Arc {bounds} {startAngle} {sweepAngle}");
    public void AddArc(float x, float y, float width, float height, float startAngle, float sweepAngle) => AddArc(new RectangleF(x, y, width, height), startAngle, sweepAngle);
    public void AddBezier(float x1, float y1, float x2, float y2, float x3, float y3, float x4, float y4) => Segments.Add($"Bezier {x1} {y1} {x2} {y2} {x3} {y3} {x4} {y4}");
    public void Transform(IMatrix matrix) { }
    public IGraphicsPath Clone() { var clone = new GalleryRecordingPath(); clone.Segments.AddRange(Segments); return clone; }
    public void Dispose() { }
}
