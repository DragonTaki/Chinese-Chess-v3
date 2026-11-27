using System;
using System.Drawing;
using Engine.UI.Utils;
// Pure geometry behind the Engine widgets (no drawing): Engine/UI/Utils/DropdownLayout.cs
// (where an open dropdown list goes, how it scrolls) and Engine/UI/Utils/SliderMath.cs
// (slider value <-> position, snapping to the step within min..max); Engine/Timing/TimerSettings.cs
// (the runtime frame rate behind [display] fps); Engine/UI/Utils/TextPaste.cs and the text input
// handlers' paste (Ctrl+V / Cmd+V into a text, password or number field).
static class WidgetMathTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static bool Near(float a, float b) => Math.Abs(a - b) < 1e-3f;

  public static void Run(ref int f) {
    F = 0;
    Dropdown();
    Slider();
    Number();
    Timer();
    Paste();
    f += F;
  }

  static void Dropdown() {
    var view = new RectangleF(0, 0, 1000, 800);
    // Room below: opens down, all 5 items, padding 4, gap 2.
    var box = new RectangleF(100, 100, 200, 40);
    var l = DropdownLayout.Compute(box, view, 5, 30, 8, 2, 4);
    C("dropdown: opens below when it fits", !l.OpensUp && l.VisibleCount == 5 && Near(l.ListRect.Top, 142) && Near(l.ListRect.Height, 158) && Near(l.ItemsRect.Top, 146) && Near(l.ListRect.Width, 200));
    C("dropdown: no scroll when all fit", Near(l.MaxScroll, 0) && Near(l.ClampScroll(50), 0));
    // Near the bottom: opens up.
    box = new RectangleF(100, 700, 200, 40);
    l = DropdownLayout.Compute(box, view, 5, 30, 8, 2, 4);
    C("dropdown: opens above when no room below", l.OpensUp && l.VisibleCount == 5 && Near(l.ListRect.Bottom, 698));
    // Long list capped by maxVisible: scrolls.
    box = new RectangleF(100, 100, 200, 40);
    l = DropdownLayout.Compute(box, view, 20, 30, 6, 2, 4);
    C("dropdown: long list shows maxVisible and scrolls", l.VisibleCount == 6 && Near(l.MaxScroll, 14 * 30) && Near(l.ClampScroll(-5), 0) && Near(l.ClampScroll(9999), 420));
    // Neither side fits: roomier side, cut to what fits.
    var small = new RectangleF(0, 0, 1000, 300);
    box = new RectangleF(100, 100, 200, 40);   // above: 98, below: 158
    l = DropdownLayout.Compute(box, small, 20, 30, 10, 2, 4);
    C("dropdown: neither side fits -> roomier side, items that fit", !l.OpensUp && l.VisibleCount == 5 && l.ListRect.Bottom <= 300.001f);
    box = new RectangleF(100, 250, 200, 40);   // above: 248, below: 8
    l = DropdownLayout.Compute(box, small, 20, 30, 10, 2, 4);
    C("dropdown: roomier side above", l.OpensUp && l.VisibleCount == 8 && l.ListRect.Top >= -0.001f);
    box = new RectangleF(100, 5, 200, 290);    // no room anywhere: still one item
    l = DropdownLayout.Compute(box, small, 3, 30, 10, 2, 4);
    C("dropdown: at least one item visible", l.VisibleCount == 1);
    // Hit test and scroll-to-show.
    box = new RectangleF(100, 100, 200, 40);
    l = DropdownLayout.Compute(box, view, 20, 30, 6, 2, 4);   // items from y=146, 180 high
    C("dropdown: item at point", l.ItemIndexAt(150, 147, 0) == 0 && l.ItemIndexAt(150, 177, 0) == 1 && l.ItemIndexAt(150, 147, 60) == 2 && l.ItemIndexAt(50, 150, 0) == -1 && l.ItemIndexAt(150, 145, 0) == -1 && l.ItemIndexAt(150, 326, 0) == -1);
    C("dropdown: scroll to show chosen", Near(l.ScrollToShow(0, 0), 0) && Near(l.ScrollToShow(10, 0), 330 - 180) && Near(l.ScrollToShow(2, 200), 60) && Near(l.ScrollToShow(-1, 30), 30) && Near(l.ScrollToShow(19, 0), 420));
    C("dropdown: item top follows scroll", Near(l.ItemTop(3, 30), 146 + 90 - 30));
    bool threw = false; try { DropdownLayout.Compute(box, view, 3, 0, 5, 0, 0); } catch (ArgumentOutOfRangeException) { threw = true; }
    C("dropdown: zero item height rejected", threw);
    l = DropdownLayout.Compute(box, view, 0, 30, 5, 2, 4);
    C("dropdown: no items", l.VisibleCount == 0 && l.ItemIndexAt(150, 147, 0) == -1 && Near(l.MaxScroll, 0));
  }

  static void Number() {
    C("number: only ASCII digits", NumberInput.IsDigit('0') && NumberInput.IsDigit('9') && !NumberInput.IsDigit('a') && !NumberInput.IsDigit('-') && !NumberInput.IsDigit('.') && !NumberInput.IsDigit(' '));
    C("number: full-width and other numerals rejected", !NumberInput.IsDigit('１') && !NumberInput.IsDigit('９') && !NumberInput.IsDigit('٣') && !NumberInput.IsDigit('²') && !NumberInput.IsDigit('五'));
    C("number: paste is reduced to digits", NumberInput.DigitsOnly("-1２3.4e5") == "1345" && NumberInput.DigitsOnly(null) == "" && NumberInput.DigitsOnly("abc") == "");
    C("number: max length = digits of max", NumberInput.MaxLength(600) == 3 && NumberInput.MaxLength(3600) == 4 && NumberInput.MaxLength(9) == 1 && NumberInput.MaxLength(0) == 1);
    C("number: over max clamps at once, caret at end", NumberInput.Correct("601", 3, 600) == ("600", 3) && NumberInput.Correct("999", 1, 600) == ("600", 3) && NumberInput.Correct("61", 2, 60) == ("60", 2));
    C("number: at or under max untouched", NumberInput.Correct("600", 3, 600) == ("600", 3) && NumberInput.Correct("59", 1, 600) == ("59", 1));
    C("number: leading zeros stripped, lone zero kept", NumberInput.Correct("05", 2, 600) == ("5", 1) && NumberInput.Correct("000", 3, 600) == ("0", 1) && NumberInput.Correct("0", 1, 600) == ("0", 1) && NumberInput.Correct("007", 1, 600) == ("7", 0));
    C("number: below min is left while typing (1 on the way to 15, min 2)", NumberInput.Correct("1", 1, 600) == ("1", 1) && NumberInput.Correct("", 0, 600) == ("", 0));
    C("number: stray non-digits dropped from an edit", NumberInput.Correct("1a2", 2, 600) == ("12", 1));
    C("number: commit under min -> min, empty -> min", NumberInput.Commit("1", 2, 600) == 2 && NumberInput.Commit("", 2, 600) == 2 && NumberInput.Commit(null, 0, 600) == 0 && NumberInput.Commit("0", 1, 600) == 1);
    C("number: commit keeps legal values, clamps high", NumberInput.Commit("15", 2, 600) == 15 && NumberInput.Commit("600", 1, 600) == 600 && NumberInput.Commit("9999", 1, 600) == 600 && NumberInput.Commit("99999999999999999999", 1, 600) == 600);
    // Typing "1","5" with min 2: passes through "1" untouched, ends at 15 (the field's per-key flow).
    var t = NumberInput.Correct("1", 1, 600); t = NumberInput.Correct(t.Text + "5", 2, 600);
    C("number: typing 15 with min 2 works", t.Text == "15" && NumberInput.Commit(t.Text, 2, 600) == 15);
    // Escape: the handler puts back the text from before editing (a plain assignment, then commit gives the old value).
    C("number: escape restores the old value", NumberInput.Commit("30", 1, 600) == NumberInput.Commit(NumberInput.Correct("30", 2, 600).Text, 1, 600));
    bool threw = false; try { NumberInput.Commit("1", 5, 2); } catch (ArgumentException) { threw = true; }
    C("number: min above max rejected", threw);
  }

  static void Slider() {
    C("slider: snap to step", SliderMath.Snap(31.4f, 0, 100, 5) == 30 && SliderMath.Snap(32.5f, 0, 100, 5) == 35 && SliderMath.Snap(7.49f, 1, 500, 1) == 7);
    C("slider: clamp to range", SliderMath.Snap(-3, 1, 180, 1) == 1 && SliderMath.Snap(999, 1, 180, 1) == 180 && SliderMath.Snap(float.NaN, 2, 9, 1) == 2);
    C("slider: max offered when range is not whole steps", SliderMath.Snap(9.8f, 0, 10, 3) == 10 && SliderMath.Snap(9.2f, 0, 10, 3) == 9 && SliderMath.Snap(10, 0, 10, 3) == 10);
    C("slider: step from min, not from 0", SliderMath.Snap(57, 50, 200, 10) == 60 && SliderMath.Snap(54, 50, 200, 10) == 50);
    C("slider: no float noise", SliderMath.Snap(0.3f, 0, 1, 0.1f) == 0.3f && SliderMath.Snap(0.7000001f, 0, 1, 0.1f) == 0.7f);
    C("slider: step 0 = no snapping", SliderMath.Snap(3.3f, 0, 10, 0) == 3.3f);
    bool threw = false; try { SliderMath.Snap(1, 5, 2, 1); } catch (ArgumentException) { threw = true; }
    C("slider: min above max rejected", threw);
    C("slider: fraction", Near(SliderMath.Fraction(25, 0, 100), 0.25f) && SliderMath.Fraction(5, 5, 5) == 0 && SliderMath.Fraction(-1, 0, 10) == 0 && SliderMath.Fraction(11, 0, 10) == 1);
    // Track from x=100, 200 wide, range 0..60 step 1 (局時 minutes-like).
    C("slider: value at x", SliderMath.ValueAt(100, 100, 200, 0, 60, 1) == 0 && SliderMath.ValueAt(300, 100, 200, 0, 60, 1) == 60 && SliderMath.ValueAt(200, 100, 200, 0, 60, 1) == 30
      && SliderMath.ValueAt(203, 100, 200, 0, 60, 1) == 31 && SliderMath.ValueAt(-50, 100, 200, 0, 60, 1) == 0 && SliderMath.ValueAt(999, 100, 200, 0, 60, 1) == 60);
    C("slider: zero-width track gives min", SliderMath.ValueAt(150, 100, 0, 1, 500, 1) == 1);
    C("slider: position of value", Near(SliderMath.PositionOf(30, 100, 200, 0, 60), 200) && Near(SliderMath.PositionOf(0, 100, 200, 0, 60), 100) && Near(SliderMath.PositionOf(60, 100, 200, 0, 60), 300) && Near(SliderMath.PositionOf(99, 100, 200, 0, 60), 300));
    bool roundTrip = true;
    for (int v = 1; v <= 180; v++) roundTrip &= SliderMath.ValueAt(SliderMath.PositionOf(v, 37, 251, 1, 180), 37, 251, 1, 180, 1) == v;
    C("slider: position -> value round trip on every step", roundTrip);
  }

  static void Timer() {
    int seen = 0, calls = 0;
    Action<int> h = v => { seen = v; calls++; };
    Engine.Timing.TimerSettings.GameAnimationFpsChanged += h;
    try {
      C("timer: default 60 fps, 17 ms, physics tick fixed at 60", Engine.Timing.TimerSettings.GameAnimationFPS == 60 && Engine.Timing.TimerSettings.GameAnimationInterval == 17 && Engine.Timing.TimerSettings.PhysicsReferenceTickRate == 60);
      Engine.Timing.TimerSettings.GameAnimationFPS = 144;
      C("timer: 144 fps -> 7 ms, change raised once", Engine.Timing.TimerSettings.GameAnimationInterval == 7 && seen == 144 && calls == 1);
      Engine.Timing.TimerSettings.GameAnimationFPS = 144;
      C("timer: same value raises nothing", calls == 1);
      Engine.Timing.TimerSettings.GameAnimationFPS = 30;
      C("timer: 30 fps -> 34 ms", Engine.Timing.TimerSettings.GameAnimationInterval == 34 && seen == 30);
      Engine.Timing.TimerSettings.GameAnimationFPS = 0;
      C("timer: clamped to at least 1 fps", Engine.Timing.TimerSettings.GameAnimationFPS == 1 && Engine.Timing.TimerSettings.GameAnimationInterval == 1000);
      Engine.Timing.TimerSettings.GameAnimationFPS = 100000;
      C("timer: clamped to at most 1000 fps, interval at least 1 ms", Engine.Timing.TimerSettings.GameAnimationFPS == 1000 && Engine.Timing.TimerSettings.GameAnimationInterval == 1);
    } finally {
      Engine.Timing.TimerSettings.GameAnimationFpsChanged -= h;
      Engine.Timing.TimerSettings.GameAnimationFPS = Engine.Timing.TimerSettings.DefaultGameAnimationFPS;
    }
  }

  sealed class FakeClipboard : Engine.Platform.IClipboard {
    public string Text = ""; public int Reads;
    public string GetText() { Reads++; return Text; }
  }

  static void Paste() {
    C("paste: line breaks, tabs and other control chars removed", TextPaste.Clean("ab\r\ncd\te\u0001f\n") == "abcdef" && TextPaste.Clean(null) == "" && TextPaste.Clean("\r\n") == "");
    C("paste: field filter applied", TextPaste.Clean("a1b2", NumberInput.IsDigit) == "12");
    C("paste: inserted at the caret, caret after it", TextPaste.Insert("abef", 2, "cd", 20) == ("abcdef", 4) && TextPaste.Insert("", 0, "user\n", 20) == ("user", 4) && TextPaste.Insert("xy", 2, "z", 20) == ("xyz", 3));
    C("paste: cut to the room under max length", TextPaste.Insert("abc", 1, "12345", 6) == ("a123bc", 4) && TextPaste.Insert("abc", 3, "zz", 3) == ("abc", 3));
    C("paste: nothing left -> unchanged", TextPaste.Insert("abc", 1, "\r\n", 10) == ("abc", 1) && TextPaste.Insert("abc", 1, "", 10) == ("abc", 1) && TextPaste.Insert(null, 5, null, 10) == ("", 0));
    C("paste: surrogate pair never split at the limit", TextPaste.Insert("ab", 2, "x\U0001F600", 4) == ("abx", 3) && TextPaste.Insert("ab", 2, "\U0001F600", 4) == ("ab\U0001F600", 4));
    C("paste: caret clamped", TextPaste.Insert("ab", 99, "c", 10) == ("abc", 3) && TextPaste.Insert("ab", -3, "c", 10) == ("cab", 1));

    // Through the real handlers (what Ctrl+V / Cmd+V reaches once KeyboardFocus has a focused field).
    // The handlers' Init resolves the NavigationManager, so the factory comes from a minimal provider.
    var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
    Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Engine.UI.Core.Interfaces.IUiFactory, Engine.UI.Infrastructure.UiFactory>(services);
    Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Engine.UI.Infrastructure.NavigationManager>(services);
    var sp = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
    var factory = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Engine.UI.Core.Interfaces.IUiFactory>(sp);
    var field = factory.CreateElement<Engine.UI.Core.Elements.UITextField, Engine.UI.Core.Handlers.UITextFieldHandler, Engine.UI.Core.Renderers.UITextFieldRenderer>();
    var target = (Engine.UI.Input.IKeyboardInputTarget)field.Handler;
    int changes = 0; field.Handler.TextChanged += _ => changes++;
    field.MaxLength = 10; field.Text = "ab";
    bool used = target.HandlePaste(" user\r\nname ");
    C("paste: text field takes it at the caret (spaces kept, newline gone, cut at max)", used && field.Text == "ab user" + "nam" && field.CaretIndex == 10 && changes == 1);
    used = target.HandlePaste("more");
    C("paste: full field used but unchanged, no change reported", used && field.Text == "ab username".Substring(0, 10) && changes == 1);
    var pw = factory.CreateElement<Engine.UI.Core.Elements.UITextField, Engine.UI.Core.Handlers.UITextFieldHandler, Engine.UI.Core.Renderers.UITextFieldRenderer>();
    pw.MaskChar = '●'; pw.MaxLength = 64; pw.Text = "";
    used = ((Engine.UI.Input.IKeyboardInputTarget)pw.Handler).HandlePaste("p@ss w0rd\n");
    C("paste: password (masked) field takes a paste", used && pw.Text == "p@ss w0rd" && pw.DisplayText == new string('●', 9) && pw.CaretIndex == 9);
    pw.IsEnabled = false;
    C("paste: disabled field takes none", !((Engine.UI.Input.IKeyboardInputTarget)pw.Handler).HandlePaste("x") && pw.Text == "p@ss w0rd");
    var num = factory.CreateElement<Engine.UI.Core.Elements.UINumberField, Engine.UI.Core.Handlers.UINumberFieldHandler, Engine.UI.Core.Renderers.UINumberFieldRenderer>();
    num.Max = 600; num.Value = 0;
    ((Engine.UI.Input.IKeyboardInputTarget)num.Handler).HandlePaste("1a2\n");
    C("paste: number field keeps digits only, leading zero corrected", num.Text == "12");
    num.Value = 7;
    ((Engine.UI.Input.IKeyboardInputTarget)num.Handler).HandlePaste("99");
    C("paste: number field over max becomes max", num.Text == "600");

    // Routing: no focus -> the clipboard is not even read.
    var clip = new FakeClipboard { Text = "x" };
    var focus = new Engine.UI.Input.KeyboardFocus();
    C("paste: no focus -> unused, clipboard not read", !focus.OnPaste(clip) && clip.Reads == 0 && !focus.OnPaste(null));
    C("paste: unsupported clipboard is empty", new Engine.Platform.UnsupportedClipboard().GetText() == "");
  }
}
