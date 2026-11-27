using System;
using Engine.UI.Utils;
// Pure scroll arithmetic: Engine/UI/Utils/ScrollMath.cs (wheel sign and notch mapping, offset clamp).
static class ScrollMathTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static bool Near(float a, float b) => Math.Abs(a - b) < 1e-3f;

  public static void Run(ref int f) {
    F = 0;
    // WinForms: one notch up is +120; GLFW/Silk: +1 (natural-scroll already applied by the OS).
    C("sign: WinForms wheel up moves content down", ScrollMath.OffsetChange(120, 30) > 0 && Near(ScrollMath.OffsetChange(120, 30), 30));
    C("sign: WinForms wheel down moves content up", Near(ScrollMath.OffsetChange(-120, 30), -30));
    C("sign: Silk +1 maps to WinForms +120", ScrollMath.ToWheelDelta(1f) == 120 && ScrollMath.ToWheelDelta(-1f) == -120);
    C("sign: Silk and WinForms agree on the offset", Near(ScrollMath.OffsetChange(ScrollMath.ToWheelDelta(1f), 30), ScrollMath.OffsetChange(120, 30)));
    C("sign: trackpad fraction scrolls a fraction", Near(ScrollMath.OffsetChange(ScrollMath.ToWheelDelta(0.25f), 30), 7.5f));
    C("wheel: a fast spin is at most one notch", Near(ScrollMath.OffsetChange(1200, 30), 30) && Near(ScrollMath.OffsetChange(-9999, 30), -30));
    // Content 500 in a viewport 200: offset range -300..0.
    C("clamp: large negative delta stops at the bottom", Near(ScrollMath.ClampOffset(-5000, 500, 200), -300));
    C("clamp: large positive delta stops at the top", Near(ScrollMath.ClampOffset(5000, 500, 200), 0));
    C("clamp: in range is kept", Near(ScrollMath.ClampOffset(-120, 500, 200), -120));
    C("clamp: content that fits never scrolls", Near(ScrollMath.ClampOffset(-40, 150, 200), 0) && Near(ScrollMath.ClampOffset(40, 150, 200), 0));
    // Many events in one frame: accumulate with a clamp after each.
    float off = 0;
    for (int i = 0; i < 100; i++) off = ScrollMath.ClampOffset(off + ScrollMath.OffsetChange(-120, 30), 500, 200);
    C("clamp: 100 events in one frame stay in bounds", Near(off, -300));
    // Content shrinks 500 -> 250 while scrolled to -300: re-clamped to -50.
    C("clamp: shrinking content re-clamps", Near(ScrollMath.ClampOffset(-300, 250, 200), -50));
    C("clamp: NaN becomes the top", Near(ScrollMath.ClampOffset(float.NaN, 500, 200), 0));
    // Overscroll-aware clamp: 500 content, 200 viewport (range -300..0), limit 40.
    C("overscroll: past the top stops at the limit", Near(ScrollMath.ClampOffsetWithOverscroll(500, 500, 200, 40), 40));
    C("overscroll: past the bottom stops at the limit", Near(ScrollMath.ClampOffsetWithOverscroll(-900, 500, 200, 40), -340));
    C("overscroll: inside the range is kept", Near(ScrollMath.ClampOffsetWithOverscroll(-120, 500, 200, 40), -120));
    C("overscroll: a little past the top is allowed", Near(ScrollMath.ClampOffsetWithOverscroll(25, 500, 200, 40), 25));
    C("overscroll: content that fits overscrolls both ways by the limit", Near(ScrollMath.ClampOffsetWithOverscroll(-90, 150, 200, 40), -40) && Near(ScrollMath.ClampOffsetWithOverscroll(90, 150, 200, 40), 40));
    C("overscroll: zero limit equals the hard clamp", Near(ScrollMath.ClampOffsetWithOverscroll(-900, 500, 200, 0), -300));
    C("overscroll: NaN becomes the top", Near(ScrollMath.ClampOffsetWithOverscroll(float.NaN, 500, 200, 40), 0));
    float spin = 0;
    for (int i = 0; i < 100; i++) spin = ScrollMath.ClampOffsetWithOverscroll(spin + ScrollMath.OffsetChange(-120, 30), 500, 200, 40);
    C("overscroll: a fast spin never passes the limit", Near(spin, -340));
    // Rubber band: 500 content, 200 viewport (range -300..0), limit 40.
    float W(float o, float d) => ScrollMath.ApplyWheelChange(o, d, 500, 200, 40);
    C("band: identity inside the range", Near(W(-100, 30), -70) && Near(W(-100, -30), -130));
    C("band: no resistance at the edge going inward", Near(W(0, -30), -30));
    C("band: resists past the top", W(10, 30) > 10f && W(10, 30) < 40f);
    C("band: resists more the further out", (W(20, 30) - 20) < (W(0, 30) - 0));
    C("band: nothing moves at the limit", Near(W(40, 30), 40) && Near(W(-340, -30), -340));
    C("band: moving back from overscroll is in full", Near(W(30, -20), 10) && Near(W(-330, 20), -310));
    C("band: crossing the edge moves in full up to it, then resists", Near(W(-10, 30), 20) && W(-10, 80) < 70f);
    C("band: NaN offset becomes the top", Near(W(float.NaN, 10), 0));
    bool monotonic = true, bounded = true;
    for (float o = -400; o <= 100; o += 5)
      for (float d = -60; d < 60; d += 5) {
        float r = W(o, d), r2 = W(o, d + 5);
        if (r2 < r - 0.0001f) monotonic = false;
        if (r < -340.0001f || r > 40.0001f) bounded = false;
      }
    C("band: monotonic in the change", monotonic);
    C("band: always within the overscroll limit", bounded);
    float up = 0, down = 0;
    for (int i = 0; i < 200; i++) { up = W(up, 30); down = W(down, -30); }
    C("band: a long spin up converges below the limit, never past it", up > 0f && up <= 40.0001f);
    C("band: a long spin down converges within the limit", down < -300f && down >= -340.0001f);
    f += F;
  }
}
