/* ----- ----- ----- ----- */
// LogLineBackgroundTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.2
/* ----- ----- ----- ----- */

using System;
using System.Drawing;
using System.Linq;
using System.Reflection;

using Engine.Diagnostics;
using Engine.Logging;
using Engine.Platform;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Interfaces;
using Engine.UI.Core.Renderers;
using Engine.UI.Infrastructure;
using Engine.UI.Input;

using Microsoft.Extensions.DependencyInjection;
using Engine.UI.Utils;

static class LogLineBackgroundTests {
  public static void Run(ref int fails) {
    int failed = 0;
    void C(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) failed++; }
    bool Near(float a, float b) => Math.Abs(a - b) < 0.000001f;
    C("log background: top and bottom alpha bounds", Near(LogLineBackground.AlphaAt(20, 20, 100), 0.08f) && Near(LogLineBackground.AlphaAt(120, 20, 100), 0.55f));
    C("log background: clamps clipped lines", Near(LogLineBackground.AlphaAt(-100, 20, 100), 0.08f) && Near(LogLineBackground.AlphaAt(500, 20, 100), 0.55f));
    C("log background: empty viewport stays faint", Near(LogLineBackground.AlphaAt(100, 20, 0), 0.08f) && Near(LogLineBackground.AlphaAt(100, 20, -10), 0.08f));
    float previous = 0.08f;
    bool monotonic = true;
    for (int y = 0; y <= 100; y++) {
      float alpha = LogLineBackground.AlphaAt(y, 0, 100);
      monotonic &= alpha >= previous && alpha >= 0.08f && alpha <= 0.55f;
      previous = alpha;
    }
    C("log background: monotonic and bounded across area", monotonic);
    C("log background: scales and translates with viewport", Near(LogLineBackground.AlphaAt(25, 0, 100), LogLineBackground.AlphaAt(150, 100, 200)));
    C("log background: resizing changes the same position", LogLineBackground.AlphaAt(50, 0, 100) > LogLineBackground.AlphaAt(50, 0, 200));
    var viewport = new RectangleF(0, 20, 200, 100);
    foreach (var level in Enum.GetValues<LogLevel>()) {
      var provider = LogLineBackground.CreateProvider(() => viewport);
      C("log background: every level has neutral background " + level, provider != null && provider(viewport).Value.R == 0x3F && provider(viewport).Value.G == 0x5F && provider(viewport).Value.B == 0x94 && provider(viewport).Value.R < provider(viewport).Value.B);
      C("log outline: only DEBUG is eligible " + level, LogLineBackground.IsDebug(level) == (level == LogLevel.DEBUG));
    }
    var live = LogLineBackground.CreateProvider(() => viewport);
    var bounds = new RectangleF(0, 10, 100, 20);
    int top = live(bounds).Value.A;
    bounds.Y = 110;
    int bottom = live(bounds).Value.A;
    C("log background: current bounds change alpha during scrolling", top == 20 && bottom == 140);
    viewport.Y = 120;
    C("log background: viewport is read again every render", live(bounds).Value.A == top);
    var oldFrames = DebugOptions.LabelBackgrounds;
    DebugOptions.LabelBackgrounds = false;
    C("log background: independent of debug outline switch", live(bounds).HasValue);
    DebugOptions.LabelBackgrounds = oldFrames;
    var oldFactory = GraphicsBackend.Factory;
    try {
      GraphicsBackend.Factory = DispatchProxy.Create<IGraphicsFactory, LogTestGraphicsFactory>();
      using var sp = new ServiceCollection().AddSingleton<IUiFactory, UiFactory>().AddSingleton<IScrollInputHandler, ScrollInputHandler>().AddSingleton<NavigationManager>()
        .AddTransient<LogTestBox>().AddTransient<LogTestHandler>().AddTransient<LogTestRenderer>()
        .AddTransient<UILabel>().AddTransient<UILabelHandler>().AddTransient<UILabelRenderer>().BuildServiceProvider();
      var factory = sp.GetRequiredService<IUiFactory>();
      using var box = factory.CreateElement<LogTestBox, LogTestHandler, LogTestRenderer>();
      box.ScrollContainer.Size = new Engine.Mathematics.Vector2F(200f, 100f);
      foreach (var level in Enum.GetValues<LogLevel>()) {
        box.AppendLine("first\nsecond", isDebugContent: LogLineBackground.IsDebug(level));
        var labels = box.ScrollContainer.Children.OfType<UILabel>().TakeLast(2).ToArray();
        C("log lines: actual multiline labels have backgrounds " + level, labels.Length == 2 && labels.All(l => l.BackgroundProvider != null));
        C("log lines: actual frame flags only for DEBUG " + level, labels.All(l => l.DebugFrame == (level == LogLevel.DEBUG)));
      }
      box.Handler.AddMessage("move record");
      box.Handler.AddMessage(new[] { new TextFragment { Text = "fragment record", Color = Color.White } });
      var records = box.ScrollContainer.Children.OfType<UILabel>().TakeLast(2).ToArray();
      C("log lines: move and fragment records have gradients and no frames", records.Length == 2 && records.All(l => l.BackgroundProvider != null && !l.DebugFrame));
      using var ordinary = new UILabel();
      C("log lines: ordinary labels default to no frame and no background", !ordinary.DebugFrame && ordinary.BackgroundProvider == null);
      var label = records[0];
      var area = box.GetAbsClipRect();
      var atTop = new RectangleF(area.X, area.Top - 10f, 100f, 20f);
      var atBottom = new RectangleF(area.X, area.Bottom - 10f, 100f, 20f);
      C("log lines: default provider reads current position", label.BackgroundProvider(atTop).Value.A == 20 && label.BackgroundProvider(atBottom).Value.A == 140);
    } finally { GraphicsBackend.Factory = oldFactory; }
    var oldVerbose = DebugOptions.VerboseLog;
    var oldOut = Console.Out;
    LogRecord received = null;
    void Receive(LogRecord record) => received = record;
    AppLogger.RecordLogged += Receive;
    try {
      Console.SetOut(new System.IO.StringWriter());
      DebugOptions.VerboseLog = true;
      AppLogger.Log("typed record", LogLevel.DEBUG);
      Console.SetOut(oldOut);
      C("log lines: DEBUG reaches the sink while verbose is on", received?.Level == LogLevel.DEBUG);
      received = null;
      DebugOptions.VerboseLog = false;
      AppLogger.Log("hidden debug", LogLevel.DEBUG);
      C("log lines: DEBUG is gated by verbose", received == null);
      Console.SetOut(new System.IO.StringWriter());
      AppLogger.Log("typed record", LogLevel.INFO);
    } finally {
      AppLogger.RecordLogged -= Receive;
      DebugOptions.VerboseLog = oldVerbose;
      Console.SetOut(oldOut);
    }
    C("log background: typed logger event retains level and message", received?.Level == LogLevel.INFO && received.Message == "typed record");
    fails += failed;
  }
}

public class LogTestBox : UITextBox<LogTestBox, LogTestHandler, LogTestRenderer> { }
public class LogTestHandler : UITextBoxHandler<LogTestBox, LogTestHandler, LogTestRenderer> { }
public class LogTestRenderer : UITextBoxRenderer<LogTestBox, LogTestHandler, LogTestRenderer> { }

public class LogTestGraphicsFactory : DispatchProxy {
  protected override object Invoke(MethodInfo method, object[] args) => method.Name switch {
    "CreateMeasurementContext" => DispatchProxy.Create<IGraphics, LogTestMeasurement>(),
    "CreateFont" => new LogTestFont((float)args[1], (FontStyleFlags)args[2]),
    _ => null
  };
}
public class LogTestMeasurement : DispatchProxy {
  protected override object Invoke(MethodInfo method, object[] args) => method.Name == "MeasureString" ? new SizeF(100f, 20f) : null;
}
sealed class LogTestFont : IFont {
  public IFontFamily FontFamily => null;
  public float Size { get; }
  public FontStyleFlags Style { get; }
  public float Height => 20f;
  public LogTestFont(float size, FontStyleFlags style) { Size = size; Style = style; }
  public void Dispose() { }
}
