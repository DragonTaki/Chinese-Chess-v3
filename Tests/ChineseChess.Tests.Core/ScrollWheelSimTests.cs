/* ----- ----- ----- ----- */
// ScrollWheelSimTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.1
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;

using Engine.UI.Utils;

// Wheel scenarios run through the real scroll container, handler and shared physics spring.
static class ScrollWheelSimTests {
  const float Dt = 1f / 60f, Step = 30f, Limit = 200f;
  static int F;
  static void C(string n, bool ok, string trace = null) {
    Console.WriteLine((ok ? "PASS " : "FAIL ") + n);
    if (!ok) { F++; if (trace != null) Console.WriteLine("  trace: " + trace); }
  }

  // events[frame] = wheel amounts (in notches, GLFW style) arriving before that frame's update.
  sealed class Result { public List<float> Offsets = new(); public int LastEventFrame; public float Min; }

  static Result Simulate(float content, float viewport, float start, List<List<float>> events, int extraFrames) {
    float min = Math.Min(0f, viewport - content);
    var r = new Result { Min = min, Offsets = ScrollRealSimTests.Simulate(false, content, viewport, start, events, extraFrames) };
    for (int f = 0; f < events.Count; f++)
      if (events[f].Count > 0) r.LastEventFrame = f;
    return r;
  }

  static List<List<float>> Frames(int count) => Enumerable.Range(0, count).Select(_ => new List<float>()).ToList();

  // ~40 events over 0.6 s with decaying (momentum) magnitude.
  static List<List<float>> Flick(float sign, int n = 40, float seconds = 0.6f, float peak = 1.0f) {
    var ev = Frames((int)(seconds * 60));
    for (int i = 0; i < n; i++)
      ev[Math.Min(ev.Count - 1, i * ev.Count / n)].Add(sign * peak * MathF.Exp(-3f * i / n));
    return ev;
  }

  // Events every 8 ms (a slow two-finger drag) of a constant small amount.
  static List<List<float>> SlowDrag(float sign, float seconds = 0.5f, float amount = 0.1f) {
    var ev = Frames((int)(seconds * 60));
    for (float t = 0; t < seconds; t += 0.008f) ev[Math.Min(ev.Count - 1, (int)(t * 60))].Add(sign * amount);
    return ev;
  }

  // One event every 100 ms of a fixed amount (mouse notches: +/-1.0; accelerated: 4.0).
  static List<List<float>> Notches(float amount, int count) {
    var ev = Frames(count * 6 + 1);
    for (int i = 0; i < count; i++) ev[i * 6].Add(amount);
    return ev;
  }

  static int Reversals(IReadOnlyList<float> trace, int from) {
    int reversals = 0, last = 0;
    for (int i = Math.Max(1, from); i < trace.Count; i++) {
      float d = trace[i] - trace[i - 1];
      if (Math.Abs(d) < 1e-4f) continue;
      int s = Math.Sign(d);
      if (last != 0 && s != last) reversals++;
      last = s;
    }
    return reversals;
  }

  static string Trace(Result r) => string.Join(" ", r.Offsets.Where((_, i) => i % 3 == 0).Select(o => o.ToString("0.#")));

  static void Check(string name, Result r, float content, float viewport, bool outOfRangeExpected) {
    var o = r.Offsets;
    float min = r.Min;
    C($"{name}: never beyond the overscroll limit", o.All(x => x <= Limit + 1e-3f && x >= min - Limit - 1e-3f), Trace(r));
    int after = r.LastEventFrame + 10;  // the content still eases toward the target for a few frames
    C($"{name}: no reversal once the input has stopped", Reversals(o, after) == 0, Trace(r));
    C($"{name}: no oscillation after the last event", Reversals(o, r.LastEventFrame + 1) == 0, Trace(r));
    int settle = r.LastEventFrame + (int)(1.3f * 60);
    C($"{name}: back in range within 1.3 s", settle < o.Count && o.Skip(settle).All(x => x >= min - 1e-3f && x <= 1e-3f), Trace(r));
    if (!outOfRangeExpected)
      C($"{name}: stays in range", o.All(x => x >= min - 1e-3f && x <= 1e-3f), Trace(r));
  }

  public static void Run(ref int f) {
    F = 0;
    const float Content = 500f, Viewport = 200f;   // range -300..0

    // (1) direction: wheel up (positive) moves the content down, offset toward 0.
    var up = Simulate(Content, Viewport, -150f, new List<List<float>> { new() { 1f } }, 40);
    C("direction: wheel up raises the offset toward 0", up.Offsets[0] > -150f && Math.Abs(up.Offsets.Last() - (-120f)) < 1e-3f, Trace(up));
    var down = Simulate(Content, Viewport, -150f, new List<List<float>> { new() { -1f } }, 40);
    C("direction: wheel down lowers the offset", down.Offsets[0] < -150f && Math.Abs(down.Offsets.Last() - (-180f)) < 1e-3f, Trace(down));

    // Flicks toward and away from the edge, from the top and from the bottom.
    Check("flick up at the top (overscroll)", Simulate(Content, Viewport, 0f, Flick(+1f), 120), Content, Viewport, true);
    Check("flick down at the bottom (overscroll)", Simulate(Content, Viewport, -300f, Flick(-1f), 120), Content, Viewport, true);
    Check("flick down from the top (away from the edge)", Simulate(Content, Viewport, 0f, Flick(-1f, peak: 0.5f), 120), Content, Viewport, false);
    Check("flick up from the bottom (away from the edge)", Simulate(Content, Viewport, -300f, Flick(+1f, peak: 0.5f), 120), Content, Viewport, false);
    Check("long flick through the whole content", Simulate(Content, Viewport, 0f, Flick(-1f, n: 120, seconds: 1.5f), 120), Content, Viewport, true);

    // Slow two-finger drag, events every 8 ms.
    Check("slow drag up at the top", Simulate(Content, Viewport, 0f, SlowDrag(+1f), 120), Content, Viewport, true);
    Check("slow drag down in the middle", Simulate(Content, Viewport, -150f, SlowDrag(-1f, 0.4f, 0.05f), 120), Content, Viewport, false);

    // Mouse wheel notches: +/-1.0 every 100 ms; and the accelerated event of 4 notches.
    Check("mouse notches down at the bottom", Simulate(Content, Viewport, -300f, Notches(-1f, 6), 120), Content, Viewport, true);
    Check("mouse notches up at the top", Simulate(Content, Viewport, 0f, Notches(+1f, 6), 120), Content, Viewport, true);
    Check("accelerated 4-notch events at the top", Simulate(Content, Viewport, 0f, Notches(+4f, 6), 120), Content, Viewport, true);
    Check("accelerated 4-notch events in the middle", Simulate(Content, Viewport, -150f, Notches(-4f, 3), 120), Content, Viewport, false);

    // (5) in range: the offset is exactly the sum of the changes, and does not drift afterwards.
    var inRange = Simulate(Content, Viewport, -150f, Notches(-1f, 4), 120);
    C("in range: offset is exactly the sum of the notches", Math.Abs(inRange.Offsets.Last() - (-150f - 4 * Step)) < 1e-3f, Trace(inRange));

    // Content that fits the viewport: any scroll is overscroll and comes back to 0.
    Check("short content pushed down", Simulate(150f, 200f, 0f, Flick(-1f), 120), 150f, 200f, true);

    var hold = Simulate(Content, Viewport, 0f, Notches(+1f, 3), 120);
    C("rebound starts on the next frame between notches", hold.Offsets[1] < hold.Offsets[0], Trace(hold));

    f += F;
  }
}
