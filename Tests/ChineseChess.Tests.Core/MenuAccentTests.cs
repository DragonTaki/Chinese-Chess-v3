/* ----- ----- ----- ----- */
// MenuAccentTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Drawing;

using Chinese_Chess_v3.Game.UI.Menus.MainMenu;

static class MenuAccentTests {
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }

    var ten = MenuAccent.Gradient(10);
    C("accent: ten colours", ten.Length == 10);
    C("accent: first is blue", ten[0].B > ten[0].R && ten[0].B > ten[0].G);
    C("accent: last is red", ten[9].R > ten[9].G && ten[9].R > ten[9].B);

    var three = MenuAccent.Gradient(3);
    C("accent: middle is yellow", three[1].R > 180 && three[1].G > 150 && three[1].B < 100);

    var one = MenuAccent.Gradient(1);
    C("accent: one colour is blue", one.Length == 1 && one[0] == MenuAccent.At(0f));
    var two = MenuAccent.Gradient(2);
    C("accent: two colours are blue and red", two.Length == 2 && two[0] == MenuAccent.At(0f) && two[1] == MenuAccent.At(1f));
    C("accent: none for zero", MenuAccent.Gradient(0).Length == 0);

    bool distinct = true;
    for (int i = 1; i < ten.Length; i++) if (ten[i] == ten[i - 1]) distinct = false;
    C("accent: neighbours differ", distinct);

    fails += failed;
  }
}
