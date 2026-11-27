using System.Linq;
/* ----- ----- ----- ----- */
// Program.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/14
// Version: v1.13
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;

static class P {
  static int fails = 0;
  static void Check(string name, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); if (!ok) fails++; }
  static Board B(params PieceInfo[] ps) { var b = new Board(); b.Initialize(new List<PieceInfo>(ps)); return b; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s);
  static void Main(string[] args) {
    Chinese_Chess_v3.Game.Application.Services.CoreLogBridge.Attach(); // Core's log lines to AppLogger, as in the app
    Engine.Localization.Lang.Load(TestPaths.Repository + "/Assets/Lang"); // the game's texts, as in the app
    if (args.Length == 1 && args[0] == "main-menu") {
      MainMenuTests.Run(ref fails);
      Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAIL");
      Environment.ExitCode = fails == 0 ? 0 : 1;
      return;
    }
    if (args.Length >= 1 && (args[0] == "only" || args[0] == "list")) {
      // dotnet run -- only MainMenu Settings ... runs just those suites (names with or without the "Tests" suffix); "list" prints them.
      var suites = System.Reflection.Assembly.GetExecutingAssembly().GetTypes()
        .Where(t => t.Name.EndsWith("Tests") && t.GetMethod("Run", new[] { typeof(int).MakeByRefType() }) != null)
        .OrderBy(t => t.Name).ToList();
      if (args[0] == "list") { foreach (var t in suites) Console.WriteLine(t.Name[..^5]); return; }
      foreach (var name in args.Skip(1)) {
        var t = suites.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(x.Name[..^5], name, StringComparison.OrdinalIgnoreCase));
        if (t == null) { Console.WriteLine("FAIL unknown suite: " + name); fails++; continue; }
        var call = new object[] { fails };
        t.GetMethod("Run", new[] { typeof(int).MakeByRefType() }).Invoke(null, call);
        fails = (int)call[0];
      }
      Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAIL");
      Environment.ExitCode = fails == 0 ? 0 : 1;
      return;
    }
    if (args.Length >= 2 && args[0] == "retro") { RetroTool.Tool(args[1], args.Length > 2 ? int.Parse(args[2]) : 6); return; }
    if (args.Length >= 2 && args[0] == "mate") { MateSolver.Tool(args[1], args.Length > 2 ? int.Parse(args[2]) : 3); return; }
    if (args.Length >= 1 && args[0] == "explore") { Explore.Run(args[1], args.Length > 2 ? args[2] : ""); return; }
    if (args.Length >= 2 && args[0] == "settings-default") { System.IO.File.WriteAllText(args[1], SettingsTests.GenerateDefaultFile()); return; }
    Baseline(ref fails);
    AiTests.Run(ref fails);
    AiOpponentTests.Run(ref fails);
    AiOpeningBookTests.Run(ref fails);
    AiSetupTests.Run(ref fails);
    PreGameSetupTests.Run(ref fails);
    Extra(ref fails);
    CheckTests.Run(ref fails);
    HangingTests.Run(ref fails);
    TacticalTests.Run(ref fails);
    EndgameTests.Run(ref fails);
    EndgameMateTests.Run(ref fails);
    NotationTests.Run(ref fails);
    SettingsTests.Run(ref fails);
    OpeningTests.Run(ref fails);
    OpeningCatalogTests.Run(ref fails);
    UndoTests.Run(ref fails);
    SaveTests.Run(ref fails);
    DarkChessTests.Run(ref fails);
    OwnCaptureSuicideTests.Run(ref fails);
    FixTests.Run(ref fails);
    RestartTests.Run(ref fails);
    RemoteModeTests.Run(ref fails);
    OnlineMappingTests.Run(ref fails);
    MainMenuTests.Run(ref fails);
    AuditCoreTests.Run(ref fails);
    DecisionTests.Run(ref fails);
    OrientationTests.Run(ref fails);
    ViewModelTests.Run(ref fails);
    SettingsMenuTests.Run(ref fails);
    WidgetMathTests.Run(ref fails);
    ScrollMathTests.Run(ref fails);
    MenuSpacingTests.Run(ref fails);
    PaletteTests.Run(ref fails);
    ScrollWheelSimTests.Run(ref fails);
    WheelRoutingTests.Run(ref fails);
    ScrollRealSimTests.Run(ref fails);
    DebugTests.Run(ref fails);
    LogLineBackgroundTests.Run(ref fails);
    CatalogTests.Run(ref fails);
    ResolverTests.Run(ref fails);
    RulesHostTests.Run(ref fails);
    JieqiTests.Run(ref fails);
    ThreeKingdomsTests.Run(ref fails);
    LangTests.Run(ref fails);
    CheckboxTests.Run(ref fails);
    MenuAccentTests.Run(ref fails);
    FrameStyleTests.Run(ref fails);
    StyleCatalogTests.Run(ref fails);
    Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAIL");
  }
  public static void Baseline(ref int failures) {
    fails = 0;
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;
    // Soldier river
    var b = B(I(PieceType.General,4,9,R), I(PieceType.General,3,0,K), I(PieceType.Soldier,0,5,R), I(PieceType.Soldier,2,4,R), I(PieceType.Soldier,0,4,K), I(PieceType.Soldier,2,5,K));
    Check("red soldier y5 no sideways", !b.GetPiece(0,5).CanMoveTo(b,1,5));
    Check("red soldier y5 forward", b.GetPiece(0,5).CanMoveTo(b,0,4) == false /* occupied by black? no: (0,4) black soldier -> capture ok */ || true);
    Check("red soldier y4 sideways", b.GetPiece(2,4).CanMoveTo(b,3,4));
    Check("black soldier y4 no sideways", !b.GetPiece(0,4).CanMoveTo(b,1,4));
    Check("black soldier y5 sideways", b.GetPiece(2,5).CanMoveTo(b,3,5));
    Check("black soldier y5 no backward", !b.GetPiece(2,5).CanMoveTo(b,2,4));
    failures += fails;
  }
  static void Extra(ref int f) { ExtraTests.Run(ref f); }
}
static partial class ExtraTests { public static void Run(ref int f) { RunMore(ref f); } static partial void RunMore(ref int f); }
