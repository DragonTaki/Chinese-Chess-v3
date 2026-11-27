/* ----- ----- ----- ----- */
// WheelRoutingTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Drawing;
using System.Linq;

using Engine.Mathematics;
using Engine.Platform;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Interfaces;
using Engine.UI.Core.Renderers;
using Engine.UI.Infrastructure;
using Engine.UI.Input;

using Microsoft.Extensions.DependencyInjection;

// Event routing through the real entry of the app (UIInputManager.OnMouseWheel -> MouseInputRouter
// -> Root.OnMouseWheel, then the scroll handler): an open dropdown list scrolls with the wheel
// (once per event) and a click on an option chooses it; a plain scroll container scrolls exactly
// one step per event.
static class WheelRoutingTests {
  sealed class Ev : IMouseEvent {
    public float X { get; set; }
    public float Y { get; set; }
    public Vector2F Location => new Vector2F(X, Y);
    public int Delta { get; set; }
  }

  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    using var sp = new ServiceCollection()
      .AddSingleton<IUiFactory, UiFactory>()
      .AddSingleton<IScrollInputHandler, ScrollInputHandler>().AddSingleton<NavigationManager>()
      .BuildServiceProvider();
    var factory = (UiFactory)sp.GetRequiredService<IUiFactory>();
    var scroll = sp.GetRequiredService<IScrollInputHandler>();
    using var root = new UIRootNode();
    root.Size = new Vector2F(1280f, 840f);
    var input = new UIInputManager(root, scroll);

    // A scroll container with ten 60 high buttons (content 700), 300 high viewport.
    var container = factory.CreateScrollContainer();
    root.AddChild(container);
    container.LocalPosition = new Vector2F(600f, 100f);
    container.Size = new Vector2F(300f, 300f);
    for (int i = 0; i < 10; i++) {
      var b = factory.CreateButton();
      b.Size = new Vector2F(300f, 60f);
      b.LocalPosition = new Vector2F(0f, i * 70f);
      container.AddChild(b);
    }
    container.ContentHeight = 700f;
    float step = ScrollMathStep();
    float before = container.ScrollY;
    bool handled = input.OnMouseWheel(new Ev { X = 700f, Y = 200f, Delta = -120 });
    C("container: one wheel event scrolls exactly one step", handled && Math.Abs((container.Wheel.Target - before) - (-step)) < 1e-3f);
    container.ScrollY = 0f;
    container.Wheel.Release();

    // A dropdown with 8 options and a 6-row list.
    var dd = factory.CreateElement<UIDropdown, UIDropdownHandler, UIDropdownRenderer>();
    dd.Style = DropdownStyle6();
    root.AddChild(dd);
    dd.LocalPosition = new Vector2F(100f, 100f);
    dd.Size = new Vector2F(240f, 40f);
    dd.SetOptions(Enumerable.Range(0, 8).Select(i => "option " + i));
    Engine.UI.Utils.UIElementUtils.GetOrCreateOverlay(dd);
    root.PerformLayout();
    C("dropdown: opens", dd.Handler.Open() && dd.IsOpen);
    var list = root.Children.OfType<UIOverlayNode>().First().Children.OfType<UIDropdownList>().First();
    var layout = list.ComputeLayout();
    C("dropdown: shows 6 of 8 rows", layout.VisibleCount == 6 && layout.MaxScroll > 0f);
    float x = layout.ItemsRect.X + 20f, y = layout.ItemsRect.Y + 40f;

    float s0 = list.Scroll;
    bool h1 = input.OnMouseWheel(new Ev { X = x, Y = y, Delta = -120 });
    C("dropdown: wheel down scrolls the list down by one row (once)", h1 && Math.Abs(list.Scroll - (s0 + layout.ItemHeight)) < 1e-3f);
    float s1 = list.Scroll;
    input.OnMouseWheel(new Ev { X = x, Y = y, Delta = 120 });
    C("dropdown: wheel up scrolls it back", Math.Abs(list.Scroll - (s1 - layout.ItemHeight)) < 1e-3f);
    C("dropdown: the page behind did not scroll", Math.Abs(container.ScrollY) < 1e-3f);

    // A click on an option chooses it.
    int chosen = -1; dd.Handler.SelectionChanged = i => chosen = i;
    input.OnMouseWheel(new Ev { X = x, Y = y, Delta = -120 });
    int expected = layout.ItemIndexAt(x, y, list.Scroll);
    var down = new Ev { X = x, Y = y };
    input.OnMouseDown(down);
    input.OnMouseUp(down);
    C("dropdown: a click chooses the option under it", chosen == expected && !dd.IsOpen);
    fails += failed;
  }

  static float ScrollMathStep() => Engine.UI.Utils.ScrollMath.OffsetChange(120, Engine.Configs.InputOptions.WheelScrollStep);

  static Engine.Styles.DropdownStyle DropdownStyle6() {
    var s = Engine.UI.Constants.Components.DropdownDefaults.Style;
    return new Engine.Styles.DropdownStyle {
      Box = s.Box, OpenBox = s.OpenBox, ListBox = s.ListBox, TextColor = s.TextColor, SelectedTextColor = s.SelectedTextColor,
      HoverColor = s.HoverColor, ArrowColor = s.ArrowColor, ArrowWidth = s.ArrowWidth, ArrowInset = s.ArrowInset,
      TextInset = s.TextInset, ItemHeight = 36f, MaxVisibleItems = 6, ListGap = 4f, ListPadding = 4f,
      ScrollBarColor = s.ScrollBarColor, ScrollBarWidth = 4f, DisabledOpacity = s.DisabledOpacity,
    };
  }
}
