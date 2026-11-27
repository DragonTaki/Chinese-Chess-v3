/* ----- ----- ----- ----- */
// ScrollRealSimTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.1
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;

using Engine.Mathematics;
using Engine.Platform;
using Engine.Timing;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Interfaces;
using Engine.UI.Infrastructure;
using Engine.UI.Input;

using Microsoft.Extensions.DependencyInjection;

static class ScrollRealSimTests {
  sealed class Ev : IMouseEvent {
    public float X { get; set; }
    public float Y { get; set; }
    public Vector2F Location => new Vector2F(X, Y);
    public int Delta { get; set; }
  }
  const float Dt = 1f / 60f;

  // Runs the real UIScrollContainer + handler + Physics2D with a manual clock. oldPath = the original
  // OnMouseWheel (Current += -notches*step, nothing else touched) applied directly, with the sign of the
  // current path flipped so both scroll the same way.
  public static List<float> Simulate(bool oldPath, float content, float viewport, float start, List<List<float>> events, int extra, bool drag = false, int releaseFrame = -1) {
    using var sp = new ServiceCollection().AddSingleton<IUiFactory, UiFactory>().AddSingleton<IScrollInputHandler, ScrollInputHandler>().AddSingleton<NavigationManager>().BuildServiceProvider();
    var factory = (UiFactory)sp.GetRequiredService<IUiFactory>();
    var scroll = sp.GetRequiredService<IScrollInputHandler>();
    using var root = new UIRootNode(); root.Size = new Vector2F(1280f, 840f);
    var input = new UIInputManager(root, scroll);
    var c = factory.CreateScrollContainer();
    root.AddChild(c);
    c.LocalPosition = new Vector2F(100f, 100f);
    c.Size = new Vector2F(300f, viewport);
    for (int i = 0; i < (int)(content / 70f); i++) { var b = factory.CreateButton(); b.Size = new Vector2F(300f, 60f); b.LocalPosition = new Vector2F(0f, i * 70f); c.AddChild(b); }
    c.ContentHeight = content;
    var timer = new ManualTimerProvider(); timer.Start(); GlobalTime.Timer = timer;
    c.ScrollY = start;
    var trace = new List<float>();
    int total = events.Count + extra;
    float pointerY = 100f + viewport / 2f;
    if (drag) scroll.OnMouseDown(new Ev { X = 200f, Y = pointerY });
    for (int f = 0; f < total; f++) {
      timer.Tick(Dt);
      if (drag && f == releaseFrame) { scroll.CancelDrag(); c.ScrollHandler.StartInertia(0f); }
      if (f < events.Count)
        foreach (var n in events[f]) {
          if (drag) {
            pointerY += Math.Clamp(ScrollMathDelta(n) / 120f, -1f, 1f) * 30f;
            scroll.OnMouseMove(new Ev { X = 200f, Y = pointerY });
          } else if (oldPath) {
            float notches = Math.Clamp(ScrollMathDelta(n) / 120f, -1f, 1f);
            c.Physics.Position.Current += new Vector2F(0, notches * 30f);
          } else input.OnMouseWheel(new Ev { X = 200f, Y = 100f + viewport / 2f, Delta = ScrollMathDelta(n) });
        }
      c.Update();
      c.Physics.SmoothUpdate();
      input.EndFrame();
      trace.Add(c.ScrollY);
    }
    return trace;
  }
  static int ScrollMathDelta(float n) => Engine.UI.Utils.ScrollMath.ToWheelDelta(n);

  static List<List<float>> Frames(int count) => Enumerable.Range(0, count).Select(_ => new List<float>()).ToList();
  public static List<List<float>> Flick(float sign, int n = 40, float seconds = 0.6f, float peak = 1.0f) {
    var ev = Frames((int)(seconds * 60));
    for (int i = 0; i < n; i++) ev[Math.Min(ev.Count - 1, i * ev.Count / n)].Add(sign * peak * MathF.Exp(-3f * i / n));
    return ev;
  }
  public static List<List<float>> SlowDrag(float sign, float seconds = 0.5f, float amount = 0.1f) {
    var ev = Frames((int)(seconds * 60));
    for (float t = 0; t < seconds; t += 0.008f) ev[Math.Min(ev.Count - 1, (int)(t * 60))].Add(sign * amount);
    return ev;
  }
  public static List<List<float>> Notches(float amount, int count) {
    var ev = Frames(count * 6 + 1);
    for (int i = 0; i < count; i++) ev[i * 6].Add(amount);
    return ev;
  }

  static string Metrics(List<float> t, float min) {
    int rev = 0, last = 0; float maxV = 0, maxJ = 0, prevV = 0; int settle = -1;
    for (int i = 1; i < t.Count; i++) {
      float v = t[i] - t[i - 1]; maxV = Math.Max(maxV, Math.Abs(v)); maxJ = Math.Max(maxJ, Math.Abs(v - prevV)); prevV = v;
      if (Math.Abs(v) > 1e-3f) { int s = Math.Sign(v); if (last != 0 && s != last) rev++; last = s; }
    }
    for (int i = t.Count - 1; i >= 0; i--) { if (t[i] < min - 0.01f || t[i] > 0.01f) { settle = i + 1; break; } }
    return $"maxV={maxV:0.0} maxJerk={maxJ:0.0} reversals={rev} lastOutFrame={settle} min={t.Min():0.#} max={t.Max():0.#}";
  }

  static int Reversals(List<float> t, int from) {
    int rev = 0, last = 0;
    for (int i = Math.Max(1, from); i < t.Count; i++) { float v = t[i] - t[i - 1]; if (Math.Abs(v) < 1e-3f) continue; int sg = Math.Sign(v); if (last != 0 && sg != last) rev++; last = sg; }
    return rev;
  }
  static float MaxStep(List<float> t) { float m = 0; for (int i = 1; i < t.Count; i++) m = Math.Max(m, Math.Abs(t[i] - t[i - 1])); return m; }
  static float MaxJerk(List<float> t) { float m = 0, pv = 0; for (int i = 1; i < t.Count; i++) { float v = t[i] - t[i - 1]; m = Math.Max(m, Math.Abs(v - pv)); pv = v; } return m; }
  static int LastOut(List<float> t, float min) { for (int i = t.Count - 1; i >= 0; i--) if (t[i] < min - 0.01f || t[i] > 0.01f) return i; return -1; }

  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok, string trace = null) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) { failed++; if (trace != null) Console.WriteLine("  trace: " + trace); } }
    string Tr(List<float> t) => string.Join(" ", t.Where((_, i) => i % 6 == 0).Select(x => x.ToString("0")));
    const float Min = -300f;
    var strong = Frames(1); strong[0].AddRange(Enumerable.Repeat(1f, 40));
    var held = Simulate(false, 500, 200, 0f, strong, 179, drag: true, releaseFrame: 60);
    var wheel = Simulate(false, 500, 200, 0f, strong, 179);
    Console.WriteLine($"  MEASURE strong: drag peak={held.Max():0.000} held1s={held[59]:0.000}; wheel peak={wheel.Max():0.000} frame1={wheel[1]:0.000}; drag frame1={held[1]:0.000}");

    C("strong wheel and held drag: equal peak", Math.Abs(held.Max() - wheel.Max()) < 0.001f);
    C("strong wheel and held drag: equal spring profile for one second", held.Take(60).Zip(wheel.Take(60), (d, w) => Math.Abs(d - w)).All(x => x < 0.001f));
    C("strong wheel: rebound within one frame", wheel[1] < wheel[0]);
    C("held drag: rebound within one frame while pointer stays down", held[1] < held[0]);
    C("strong wheel: no reversal or oscillation", Reversals(wheel, 1) == 0);
    C("held drag then release: no reversal or oscillation", Reversals(held, 1) == 0);
    foreach (float sign in new[] { -1f, 1f }) {
      float edge = sign < 0 ? Min : 0f;
      foreach (var ev in new[] { Flick(sign), Notches(sign, 6) }) {
        var d = Simulate(false, 500, 200, edge, ev, 150, drag: true);
        var w = Simulate(false, 500, 200, edge, ev, 150);
        C($"edge {sign}: wheel matches equal drag displacements every frame", d.Zip(w, (x, y) => Math.Abs(x - y)).All(x => x < 0.001f));
        int last = ev.FindLastIndex(x => x.Count > 0);
        C($"edge {sign}: no reversal after final input", Reversals(w, last + 1) == 0);
        for (int f = 0; f + 1 < ev.Count; f++)
          if (ev[f].Count > 0 && ev[f + 1].Count == 0 && (w[f] > 0f || w[f] < Min))
            C($"edge {sign} frame {f}: rebound has no idle hitch", Math.Abs(w[f + 1] - edge) < Math.Abs(w[f] - edge));
      }
    }

    // In range: the same distance as the original direct stepping, reached smoothly (less jerk, no reversal).
    foreach (var (name, start, ev) in new (string, float, List<List<float>>)[] {
      ("flick down mid", -50f, Flick(-1f, peak: 0.5f)), ("slow drag down mid", -50f, SlowDrag(-1f, 0.4f, 0.05f)), ("notches down mid", -50f, Notches(-1f, 5)) }) {
      var o = Simulate(true, 500, 200, start, ev, 150);
      var n = Simulate(false, 500, 200, start, ev, 150);
      Console.WriteLine($"  SIM {name}: direct stepping maxV/jerk={MaxStep(o):0.0}/{MaxJerk(o):0.0} rev={Reversals(o, 1)}  eased maxV/jerk={MaxStep(n):0.0}/{MaxJerk(n):0.0} rev={Reversals(n, 1)}");
      C($"real {name}: ends where the direct stepping ends", Math.Abs(o.Last() - n.Last()) < 0.6f, Tr(n));
      C($"real {name}: no reversal", Reversals(n, 1) == 0, Tr(n));
      C($"real {name}: no more jerk than the direct stepping", MaxJerk(n) <= MaxJerk(o) + 1e-3f, Tr(n));
    }

    // Edges: bounded by the limit, one reversal at most, settled soon after the last event.
    foreach (var (name, start, ev, lastEvent) in new (string, float, List<List<float>>, int)[] {
      ("flick up at top", 0f, Flick(+1f), 35), ("flick down at bottom", -300f, Flick(-1f), 35), ("notches down at bottom", -300f, Notches(-1f, 6), 30) }) {
      var n = Simulate(false, 500, 200, start, ev, 150);
      Console.WriteLine($"  SIM {name}: eased range {n.Min():0}..{n.Max():0} maxV/jerk={MaxStep(n):0.0}/{MaxJerk(n):0.0} rev={Reversals(n, 1)} lastOutFrame={LastOut(n, Min)}");
      C($"real {name}: never beyond the limit", n.All(x => x <= 200.01f && x >= Min - 200.01f), Tr(n));
      C($"real {name}: no reversal after input", Reversals(n, lastEvent + 1) == 0, Tr(n));
      C($"real {name}: settled within 0.8 s of the last event", LastOut(n, Min) <= lastEvent + (int)(0.8f * 60), Tr(n));
    }

    // Released outside the range (after a drag): the handler's own rebound, smooth and within ~0.6 s.
    var rel = ReleaseRebound(-340f);
    C("real release below the range: monotonic rebound", Reversals(rel, 1) == 0, Tr(rel));
    C("real release below the range: settled within 0.6 s", LastOut(rel, Min) <= 36, Tr(rel));
    var relTop = ReleaseRebound(40f);
    C("real release above the range: settled within 0.6 s", relTop.All(x => x >= -0.01f) && LastOut(relTop, Min) <= 36, Tr(relTop));
    fails += failed;
  }

  // The container pushed out of range with no input at all (what a release leaves behind): real OnUpdate + physics.
  static List<float> ReleaseRebound(float start) => Simulate(true, 500, 200, start, new List<List<float>>(), 120);
}
