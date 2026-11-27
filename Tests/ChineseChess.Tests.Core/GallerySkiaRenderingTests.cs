/* ----- ----- ----- ----- */
// GallerySkiaRenderingTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/15
// Update Date: 2026/10/15
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Drawing;
using Engine.Geometry;
using Engine.Mathematics;
using Engine.Platform;
using Engine.Platform.Skia;
using Engine.Styles;
using Engine.Styles.Catalog;
using Engine.UI.Core.Bases;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Renderers;
using Engine.UI.Infrastructure;
using Engine.UI.Input;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

[Trait("Category", "Fast")]
public sealed class GallerySkiaRenderingTests
{
    private static readonly SKColor[] Backdrops = { new SKColor(20, 24, 34), new SKColor(247, 248, 252) };
    private static readonly ButtonVisualState[] States = {
        new ButtonVisualState(true, false, false), new ButtonVisualState(true, true, false),
        new ButtonVisualState(true, true, true), new ButtonVisualState(false, false, false)
    };

    [Fact]
    public void EveryCuratedDesignRendersThroughItsComponentOnBothBackdrops()
    {
        var previous = GraphicsBackend.Factory;
        GraphicsBackend.Factory = new SkiaGraphicsFactory();
        try
        {
            using var services = new ServiceCollection().AddSingleton<Engine.UI.Core.Interfaces.IUiFactory, UiFactory>()
                .AddSingleton<NavigationManager>().BuildServiceProvider();
            var factory = new UiFactory(services);
            using var font = GraphicsBackend.Factory.CreateFont(GraphicsBackend.Factory.GenericSansSerifFontFamily, 16f);
            using var bitmap = new SKBitmap(260, 100);
            using var canvas = new SKCanvas(bitmap);
            using var graphics = new SkiaGraphics(canvas);
            var focus = new KeyboardFocus();
            foreach (var kind in Enum.GetValues<ComponentKind>())
                foreach (var design in DesignStyles.ForKind(kind))
                    foreach (var backdrop in Backdrops)
                        foreach (var state in States)
                        {
                            canvas.Clear(backdrop);
                            var style = DesignStyles.Create(kind, design.Shape, design.Treatment, Color.CornflowerBlue);
                            using var sample = CreateSample(factory, kind, style, font, state);
                            if (sample != null)
                            {
                                sample.LocalPosition = new Vector2F(12f, 16f);
                                sample.Size = new Vector2F(kind == ComponentKind.ToggleSwitch ? 92f : 232f, 60f);
                                sample.IsEnabled = state.Enabled;
                                if (state.Enabled && state.Pressed)
                                {
                                    if (sample is UITextField field) focus.SetFocus(field.Handler);
                                    if (sample is UINumberField number) focus.SetFocus(number.Handler);
                                    if (sample is UICheckbox checkbox) focus.SetFocus(checkbox.Handler);
                                }
                                sample.Draw(graphics);
                                focus.ClearFocus();
                            }
                            else
                                ((DesignSurface)style).DrawSurface(graphics, new LayoutF(12f, 16f, 232f, 60f),
                                    state.Enabled, state.Hovered, state.Pressed);
                            Assert.True(ChangedPixels(bitmap, backdrop, 0, 0, bitmap.Width, bitmap.Height) > 20,
                                $"Invisible design: {kind}/{design.Name}, {state}, backdrop {backdrop}");
                        }
        }
        finally { GraphicsBackend.Factory = previous; }
    }

    [Fact]
    public void RoundedPathsLeaveCornersClearAndHaveThreeDifferentCornerAreas()
    {
        var previous = GraphicsBackend.Factory;
        GraphicsBackend.Factory = new SkiaGraphicsFactory();
        try
        {
            using var bitmap = new SKBitmap(240, 160);
            using var canvas = new SKCanvas(bitmap);
            using var graphics = new SkiaGraphics(canvas);
            using var brush = GraphicsBackend.Factory.CreateSolidBrush(Color.CornflowerBlue);
            foreach (var backdrop in Backdrops)
            {
                foreach (var kind in Enum.GetValues<ComponentKind>())
                {
                    var missingCornerPixels = new List<int>();
                    foreach (var shape in new[] { DesignShape.Rectangle, DesignShape.SmallRadius, DesignShape.MediumRadius, DesignShape.LargeRadius })
                    {
                        canvas.Clear(backdrop);
                        canvas.Save();
                        canvas.Scale(4f);
                        var surface = DesignStyles.SurfaceOf(DesignStyles.Create(kind, shape, ColorTreatment.Solid, Color.CornflowerBlue));
                        using var path = surface.CreatePath(new RectangleF(8f, 8f, 40f, 28f));
                        graphics.FillPath(brush, path);
                        canvas.Restore();
                        if (shape == DesignShape.Rectangle)
                            Assert.NotEqual(backdrop, bitmap.GetPixel(32, 32));
                        else
                        {
                            Assert.Equal(backdrop, bitmap.GetPixel(32, 32));
                            missingCornerPixels.Add(48 * 48 - ChangedPixels(bitmap, backdrop, 32, 32, 48, 48));
                        }
                    }
                    Assert.True(missingCornerPixels[0] < missingCornerPixels[1]);
                    Assert.True(missingCornerPixels[1] < missingCornerPixels[2]);
                }
            }
        }
        finally { GraphicsBackend.Factory = previous; }
    }

    [Fact]
    public void ThinSurfacesAndSliderFillNearTheMinimumStillDraw()
    {
        var previous = GraphicsBackend.Factory;
        GraphicsBackend.Factory = new SkiaGraphicsFactory();
        try
        {
            using var bitmap = new SKBitmap(100, 40);
            using var canvas = new SKCanvas(bitmap);
            using var graphics = new SkiaGraphics(canvas);
            foreach (var backdrop in Backdrops)
                foreach (var design in DesignStyles.ForKind(ComponentKind.Slider))
                    foreach (var state in States)
                    {
                        canvas.Clear(backdrop);
                        var surface = new DesignSurface { Shape = design.Shape, Treatment = design.Treatment, Accent = Color.CornflowerBlue };
                        surface.DrawSurface(graphics, new LayoutF(12f, 12f, 4f, 6f), state.Enabled, state.Hovered, state.Pressed);
                        Assert.True(ChangedPixels(bitmap, backdrop, 8, 8, 16, 16) > 0, design.Name);
                    }
        }
        finally { GraphicsBackend.Factory = previous; }
    }

    private static int ChangedPixels(SKBitmap bitmap, SKColor backdrop, int left, int top, int width, int height)
    {
        int count = 0;
        for (int y = top; y < top + height; y++)
            for (int x = left; x < left + width; x++)
            {
                var color = bitmap.GetPixel(x, y);
                if (Math.Abs(color.Red - backdrop.Red) + Math.Abs(color.Green - backdrop.Green) + Math.Abs(color.Blue - backdrop.Blue) > 12)
                    count++;
            }
        return count;
    }

    private static UIElementBase CreateSample(UiFactory factory, ComponentKind kind, object style, IFont font, ButtonVisualState state)
    {
        switch (kind)
        {
            case ComponentKind.Button:
                var button = new UIStyledButton();
                var handler = new UIButtonHandler();
                var renderer = new UIButtonRenderer();
                handler.Init(factory, button); renderer.Init(button); button.Init(factory, handler, renderer);
                button.Style = (IButtonDrawStyle)style; button.Text = string.Empty;
                button.IsHovered = state.Hovered; button.IsPressed = state.Pressed;
                return button;
            case ComponentKind.Label:
                var label = factory.CreateElement<UILabel, UILabelHandler, UILabelRenderer>();
                label.BackgroundDesign = ((LabelStyle)style).BackgroundDesign;
                label.Text = string.Empty;
                return label;
            case ComponentKind.ToggleSwitch:
                var toggle = factory.CreateElement<UIToggleSwitch, UIToggleSwitchHandler, UIToggleSwitchRenderer>();
                toggle.Style = (ToggleSwitchStyle)style; toggle.IsOn = !state.Pressed;
                return toggle;
            case ComponentKind.Checkbox:
                var checkbox = factory.CreateElement<UICheckbox, UICheckboxHandler, UICheckboxRenderer>();
                checkbox.Style = (CheckboxStyle)style; checkbox.Text = string.Empty; checkbox.IsChecked = state.Pressed;
                return checkbox;
            case ComponentKind.TextField:
                var field = factory.CreateElement<UITextField, UITextFieldHandler, UITextFieldRenderer>();
                field.Style = (TextFieldStyle)style; field.Font = font;
                return field;
            case ComponentKind.NumberField:
                var number = factory.CreateElement<UINumberField, UINumberFieldHandler, UINumberFieldRenderer>();
                number.Style = (TextFieldStyle)style; number.Font = font;
                return number;
            case ComponentKind.Dropdown:
                var dropdown = factory.CreateElement<UIDropdown, UIDropdownHandler, UIDropdownRenderer>();
                dropdown.Style = (DropdownStyle)style; dropdown.Font = font;
                return dropdown;
            case ComponentKind.Slider:
                var slider = factory.CreateElement<UISlider, UISliderHandler, UISliderRenderer>();
                slider.Style = (SliderStyle)style; slider.SetRange(0f, 100f, 1f); slider.Value = 50f;
                return slider;
            case ComponentKind.TabBar:
                var tabs = factory.CreateElement<UITabBar, UITabBarHandler, UITabBarRenderer>();
                tabs.Style = (TabBarStyle)style; tabs.SetTabs(new[] { string.Empty, string.Empty });
                tabs.SelectedIndex = state.Pressed ? 1 : 0;
                return tabs;
            default: return null;
        }
    }
}
