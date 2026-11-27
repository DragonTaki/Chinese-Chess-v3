/* ----- ----- ----- ----- */
// PaletteTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/12
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Drawing;

using Chinese_Chess_v3.Game.UI.Constants;

static class PaletteTests {
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    double R(Color a, Color b) => ColorContrast.Ratio(a, b);
    double min = ColorContrast.BodyTextMinimum;

    // The helper
    C("contrast: black on white is 21", Math.Abs(R(Color.Black, Color.White) - 21.0) < 0.001);
    C("contrast: a colour on itself is 1", Math.Abs(R(Color.Red, Color.Red) - 1.0) < 1e-9);
    C("contrast: the order does not matter", R(Color.Navy, Color.Gold) == R(Color.Gold, Color.Navy));
    C("contrast: luminance of black is 0 and of white is 1", ColorContrast.Luminance(Color.Black) == 0.0 && Math.Abs(ColorContrast.Luminance(Color.White) - 1.0) < 1e-9);

    // Text on the fill it is drawn on
    C("palette: button text on the fill", R(UIPalette.ButtonText, UIPalette.ButtonFill) >= min);
    C("palette: button text on the hover fill", R(UIPalette.ButtonHoverText, UIPalette.ButtonHoverFill) >= min);
    C("palette: button text on the pressed fill", R(UIPalette.ButtonText, UIPalette.ButtonPressedFill) >= min);
    C("palette: disabled text on the disabled fill", R(UIPalette.ButtonDisabledText, UIPalette.ButtonDisabledFill) >= min);
    C("palette: header text on the header fill", R(UIPalette.HeaderText, UIPalette.HeaderFill) >= min);
    C("palette: tab text on the tab fill", R(UIPalette.TabText, UIPalette.TabFill) >= min);

    // Labels on the panel
    C("palette: section heading on the panel", R(UIPalette.SectionHeadingText, UIPalette.PanelBase) >= min);
    C("palette: label text on the panel", R(UIPalette.LabelText, UIPalette.PanelBase) >= min);
    C("palette: muted text on the panel", R(UIPalette.MutedText, UIPalette.PanelBase) >= min);
    C("palette: error text on the panel", R(UIPalette.ErrorText, UIPalette.PanelBase) >= min);
    C("palette: success text on the panel", R(UIPalette.SuccessText, UIPalette.PanelBase) >= min);

    // Characters of the colours
    var e = UIPalette.ErrorText;
    C("palette: error text is red-ish", e.R > 200 && e.R > e.G + 60 && e.R > e.B + 60);
    var ok = UIPalette.SuccessText;
    C("palette: success text is green-ish", ok.G > ok.R + 40 && ok.G > ok.B + 40);
    C("palette: muted text is dimmer than label text", ColorContrast.Luminance(UIPalette.MutedText) < ColorContrast.Luminance(UIPalette.LabelText));
    C("palette: hover is lighter and pressed darker than the normal fill",
      ColorContrast.Luminance(UIPalette.ButtonHoverFill) > ColorContrast.Luminance(UIPalette.ButtonFill)
      && ColorContrast.Luminance(UIPalette.ButtonPressedFill) < ColorContrast.Luminance(UIPalette.ButtonFill));
    C("palette: every colour is opaque (no background that lets red show through)",
      UIPalette.ButtonFill.A == 255 && UIPalette.HeaderFill.A == 255 && UIPalette.TabFill.A == 255 && UIPalette.ButtonDisabledFill.A == 255 && UIPalette.ErrorText.A == 255);

    // The frames' margin from the panel's edge
    C("frames: every style's inset starts with the shared edge margin", System.Linq.Enumerable.All(Engine.Styles.FrameStyles.All, s => s.Inset >= Engine.Styles.FrameStyle.EdgeMargin) && Engine.Styles.FrameStyle.EdgeMargin > 3f);

    fails += failed;
  }
}
