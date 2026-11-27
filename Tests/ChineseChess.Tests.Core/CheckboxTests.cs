/* ----- ----- ----- ----- */
// CheckboxTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/14
// Version: v1.1
/* ----- ----- ----- ----- */

using System;
using System.Drawing;
using System.IO;
using System.Linq;

using Engine.Localization;
using Engine.Mathematics;
using Engine.Platform;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Interfaces;
using Engine.UI.Core.Renderers;
using Engine.UI.Infrastructure;
using Engine.UI.Input;

using Microsoft.Extensions.DependencyInjection;

static class CheckboxTests {
  sealed class Click : IMouseEvent {
    public float X { get; set; }
    public float Y { get; set; }
    public Vector2F Location => new Vector2F(X, Y);
    public int Delta => 0;
  }
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    using var sp = new ServiceCollection().AddSingleton<IUiFactory, UiFactory>().AddSingleton<NavigationManager>().BuildServiceProvider();
    var factory = sp.GetRequiredService<IUiFactory>();
    using var root = new UIRootNode();
    var box = factory.CreateElement<UICheckbox, UICheckboxHandler, UICheckboxRenderer>();
    root.AddChild(box);
    C("checkbox: starts unchecked and enabled", !box.IsChecked && box.IsEnabled);
    int changes = 0; bool reported = false;
    box.Changed += value => { changes++; reported = value; };
    box.IsChecked = true;
    C("checkbox: state synchronization raises no event", box.IsChecked && changes == 0);
    C("checkbox: toggling reports the new state once", box.Handler.Toggle() && !box.IsChecked && !reported && changes == 1);
    var click = new Click { X = 200f, Y = 20f };
    C("checkbox: mouse click uses the same change event", box.OnMouseClick(click) && box.IsChecked && reported && changes == 2);
    var hit = box.GetCurrentAbsoluteBounds();
    C("checkbox: label end of the row is clickable", ReferenceEquals(box.HitTestDeep(new PointF(hit.X + hit.Width - 1f, hit.Y + hit.Height / 2f)), box));
    box.IsEnabled = false;
    C("checkbox: disabled mouse and toggle preserve state and event count", !box.OnMouseClick(click) && !box.Handler.Toggle() && box.IsChecked && changes == 2);
    var focus = new KeyboardFocus();
    focus.SetFocus(box.Handler);
    C("checkbox: disabled keyboard drops focus without changing state", !focus.OnTextInput(' ') && focus.Focused == null && !box.IsFocused && changes == 2);
    box.IsEnabled = true;
    focus.SetFocus(box.Handler);
    C("checkbox: focused Space toggles once", focus.OnTextInput(' ') && !box.IsChecked && changes == 3 && box.IsFocused);
    C("checkbox: unrelated typing and paste do nothing", !focus.OnTextInput('x') && !((IKeyboardInputTarget)box.Handler).HandlePaste(" ") && changes == 3);
    var field = factory.CreateElement<UITextField, UITextFieldHandler, UITextFieldRenderer>();
    root.AddChild(field); box.NextFocus = field;
    C("checkbox: Tab moves focus to the next target", focus.OnKey(UIKey.Tab) && ReferenceEquals(focus.Focused, field.Handler) && !box.IsFocused && changes == 3);
    focus.SetFocus(box.Handler);
    C("checkbox: Enter toggles and ends focus", focus.OnKey(UIKey.Enter) && box.IsChecked && changes == 4 && focus.Focused == null);
    focus.SetFocus(box.Handler);
    C("checkbox: Escape ends focus without a change", focus.OnKey(UIKey.Escape) && focus.Focused == null && changes == 4);
    focus.SetFocus(box.Handler); box.Dispose();
    C("checkbox: disposed target loses focus and cannot toggle", !focus.OnKey(UIKey.Enter) && focus.Focused == null && !box.Handler.Toggle() && changes == 4);
    C("login: remember label is the complete phrase", Lang.Get("online.remember_login") == "\u8a18\u4f4f\u5e33\u865f\u5bc6\u78bc");
    C("login: every language avoids the abbreviated remember label", Directory.GetFiles(TestPaths.Repository + "/Assets/Lang", "*.json").All(file => !File.ReadAllText(file).Contains("\u8a18\u4f4f\u5e33\u5bc6")));
    fails += failed;
  }
}
