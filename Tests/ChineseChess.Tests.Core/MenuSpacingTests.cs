/* ----- ----- ----- ----- */
// MenuSpacingTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;

using Chinese_Chess_v3.Game.UI.Menus.MainMenu;

static class MenuSpacingTests {
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }

    // The main menu: 760 high container, 60 high buttons, gap 8..25.
    float ten = MenuSpacing.Gap(760f, 10, 60f, 25f, 8f);
    C("spacing: ten buttons fit", 10 * 60f + 9 * ten <= 760f);
    C("spacing: ten buttons fill the viewport", 760f - (10 * 60f + 9 * ten) < 0.1f);
    C("spacing: ten buttons below the old gap", ten < 25f);

    float nine = MenuSpacing.Gap(760f, 9, 60f, 25f, 8f);
    C("spacing: nine buttons keep the old gap", Math.Abs(nine - 25f) < 0.01f);

    C("spacing: few buttons capped at max", MenuSpacing.Gap(760f, 3, 60f, 25f, 8f) == 25f);
    C("spacing: too many buttons floor at min", MenuSpacing.Gap(760f, 20, 60f, 25f, 8f) == 8f);
    C("spacing: one button uses max", MenuSpacing.Gap(760f, 1, 60f, 25f, 8f) == 25f);
    C("spacing: none uses max", MenuSpacing.Gap(760f, 0, 60f, 25f, 8f) == 25f);

    fails += failed;
  }
}
