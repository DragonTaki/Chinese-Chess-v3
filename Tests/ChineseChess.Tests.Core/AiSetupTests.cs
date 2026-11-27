// AiSetupTests.cs
// Update Date: 2026/10/14
// Version: v1.5
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Chinese_Chess_v3.Game.Ai;
using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
using Engine.Timing;

static class AiSetupTests {
  sealed class Navigator : INavigator {
    public readonly List<ScreenId> Screens = new();
    public void Show(ScreenId screen) => Screens.Add(screen);
    public bool IsShown(ScreenId screen) => Screens.Count > 0 && Screens[^1] == screen;
  }
  sealed class Engine : IChessEngine {
    public string Name => "Setup fake";
    public int Calls;
    public string Reply = "b9c7";
    public Task<EngineResult> AnalyzeAsync(EnginePosition position, SearchLimits limits, CancellationToken token) {
      Interlocked.Increment(ref Calls);
      var move = IccsMove.Parse(Reply);
      return Task.FromResult(new EngineResult(move, 0, null, 0.5, new[] { move }, 1, 1));
    }
    public void Dispose() { }
  }
  sealed class NoDialogs : IDialogService {
    public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback) { }
  }
  static OpeningLine Line(string category, PlayerSide side, params string[] moves) => new() {
    Fen = XiangqiFen.StartPosition, Title = category, PlayerSide = side, Moves = moves.Select(IccsMove.Parse).ToArray()
  };
  static bool Play(GameManager game, string text) {
    var move = IccsMove.Parse(text);
    return game.TryMove(move.FromX, move.FromY, move.ToX, move.ToY);
  }

  public static void Run(ref int failures) {
    int failed = 0;
    void Check(string name, bool valid) {
      Console.WriteLine((valid ? "PASS " : "FAIL ") + "AI setup: " + name);
      if (!valid) failed++;
    }
    var game = new GameManager();
    var defaults = new AiSettings();
    var nav = new Navigator();
    var queue = new MainThreadQueue();
    var engine = new Engine();
    var levels = new List<EngineLevel>();
    using var opponent = new AiOpponent(() => game, queue, nav, defaults, null,
      level => { levels.Add(level); return engine; }, TimeSpan.Zero, new Random(4));
    var session = new GameSession(() => game, nav, opponent);
    var lines = new[] {
      Line("Central", PlayerSide.Player1, "h2e2", "h9g7"),
      Line("Defense", PlayerSide.Player2, "h2e2", "h9g7"),
      Line("Shared", PlayerSide.Player1, "h2e2", "h9g7"),
      Line("Shared", PlayerSide.Player2, "h2e2", "h9g7")
    };
    var setup = new AiSetupPresenter(session, defaults, new OpeningCatalog(new FolderSettings()), () => lines);
    int resets = 0;
    session.GameReset += () => resets++;
    Check("cannot start before preparation", !setup.Start());
    Check("local kind opens setup but unsupported AI does not start", setup.Prepare(GameKind.Flip) && !setup.Start() && nav.Screens.Count == 0 && resets == 0);
    Check("preparation only loads choices", setup.Prepare(GameKind.Traditional) && nav.Screens.Count == 0 && resets == 0
      && game.ComputerSide == null && !setup.AssignOpening && setup.Level == defaults.Level);
    Check("human first shows computer's second-mover openings", setup.OpeningStyles.SequenceEqual(new[] { "Defense", "Shared" }));
    setup.SetPlayerSide(AiPlayerSide.Second);
    Check("computer first shows first-mover openings", setup.OpeningStyles.SequenceEqual(new[] { "Central", "Shared" }));
    setup.SetPlayerSide(AiPlayerSide.Random);
    Check("random side lists every opening (a mismatch after the draw falls back to the engine)", setup.OpeningStyles.SequenceEqual(new[] { "Central", "Defense", "Shared" }));
    Check("the computer clock mode defaults to count-up", setup.TimerMode == TimerMode.CountUp && defaults.TimerMode == TimerMode.CountUp);
    setup.SetAssignOpening(true); setup.SelectOpening("Central"); setup.SelectOpening("Missing");
    Check("selecting an opening keeps only listed names and persists empty when unchecked", setup.OpeningStyle == "Central" && setup.PersistedOpening == "Central");
    setup.SetAssignOpening(false);
    Check("unchecked persists no opening", setup.PersistedOpening == "");
    var saved = new AiSettings { OpeningName = "Defense", PlayerSide = AiPlayerSide.First, Level = EngineLevel.Expert, TimerMode = TimerMode.CountDown };
    setup.Load(saved);
    Check("loading saved settings restores strength, opening, side and clock", setup.Level == EngineLevel.Expert && setup.AssignOpening
      && setup.OpeningStyle == "Defense" && setup.TimerMode == TimerMode.CountDown && setup.PlayerSide == AiPlayerSide.First);
    setup.Load(defaults);
    Check("default settings load with no opening assigned and a count-up clock", !setup.AssignOpening && setup.TimerMode == TimerMode.CountUp);
    setup.SetAssignOpening(false);
    setup.SetPlayerSide(AiPlayerSide.First);
    setup.Level = EngineLevel.Beginner;
    setup.SetAssignOpening(true);
    setup.OpeningStyle = "Central";
    Check("wrong participant's category cannot start", !setup.Start() && nav.Screens.Count == 0);
    setup.OpeningStyle = "Defense";
    game.DefaultRulesFor(GameKind.Traditional).CanElephantEyeBlocked = false;
    game.DefaultRulesFor(GameKind.Traditional).TotalTimeLimit = TimeSpan.FromMinutes(7);
    var localTimer = game.DefaultRulesFor(GameKind.Traditional).TimerMode;
    Check("start commits options and uses the configured timer", setup.Start() && nav.IsShown(ScreenId.Game) && resets == 1
      && game.ComputerSide == PlayerSide.Player2 && game.Rules.TimerMode == TimerMode.CountUp
      && game.DefaultRulesFor(GameKind.Traditional).TimerMode == localTimer);
    Check("mode rule and clock choices reach an independent game snapshot", !game.Rules.CanElephantEyeBlocked
      && game.Rules.TotalTimeLimit == TimeSpan.FromMinutes(7)
      && !ReferenceEquals(game.Rules, game.DefaultRulesFor(GameKind.Traditional)));
    defaults.Level = EngineLevel.Elementary;
    setup.Level = EngineLevel.Strongest;
    Check("human opening move accepted", Play(game, "h2e2"));
    void Pump(Func<bool> finished) {
      var until = DateTime.UtcNow.AddSeconds(3);
      while (DateTime.UtcNow < until) {
        opponent.Tick(); queue.Drain();
        if (finished()) return;
        Thread.Sleep(2);
      }
    }
    Pump(() => game.Moves.Count == 2);
    Check("assigned book replies without engine search", game.Moves.Count == 2 && game.Moves[1].Iccs == "h9g7" && engine.Calls == 0);
    Check("human continues after book ends", Play(game, "h0g2"));
    Pump(() => game.Moves.Count == 4);
    Check("exhausted book falls back to frozen difficulty", game.Moves.Count == 4 && engine.Calls == 1
      && levels.SequenceEqual(new[] { EngineLevel.Beginner }));
    session.Restart();
    Check("restart retains the computer clock mode and opponent", game.Rules.TimerMode == TimerMode.CountUp && game.ComputerSide == PlayerSide.Player2);
    Check("off-book human move accepted", Play(game, "c3c4"));
    engine.Reply = "h9g7";
    Pump(() => game.Moves.Count == 2);
    Check("human deviation falls back instead of forcing a line", game.Moves.Count == 2 && engine.Calls == 2);
    session.StartNew(GameKind.Traditional);
    Check("ordinary game keeps its own timer defaults", game.ComputerSide == null && game.Rules.TimerMode == localTimer);
    setup.Prepare(GameKind.Traditional);
    setup.SetPlayerSide(AiPlayerSide.Second);
    setup.SetAssignOpening(true);
    setup.OpeningStyle = "Central";
    setup.Start();
    Pump(() => game.Moves.Count == 1);
    Check("computer first uses selected first-mover opening", game.ComputerSide == PlayerSide.Player1
      && game.Moves.Count == 1 && game.Moves[0].Iccs == "h2e2" && engine.Calls == 2);
    {
      // 重置 on the computer page set: the form follows the restored defaults and the file keeps them.
      string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cc3-aisetup-reset-" + Guid.NewGuid().ToString("N"));
      System.IO.Directory.CreateDirectory(dir);
      try {
        var path = System.IO.Path.Combine(dir, "settings.ini");
        var live = PlayerSettings.Defaults; var file = PlayerSettingsFile.Open(live, path);
        var model = Chinese_Chess_v3.Game.Application.Settings.SettingsScreenModel.ForComputerGame(live, file, new NoDialogs());
        setup.Prepare(GameKind.Traditional);
        live.Ai.Level = EngineLevel.Strongest; live.Ai.PlayerSide = AiPlayerSide.Second; live.Ai.TimerMode = TimerMode.CountDown; live.Ai.OpeningName = "Central";
        setup.Load(live.Ai);
        Check("before reset the form shows the changed choices", setup.Level == EngineLevel.Strongest && setup.AssignOpening && setup.TimerMode == TimerMode.CountDown);
        setup.ResetToDefaults(model);
        var restored = PlayerSettingsFile.Load(path);
        var fresh = new AiSettings();
        Check("reset restores the form's strength, side, clock and unchecks 指定電腦開局", setup.Level == fresh.Level && setup.PlayerSide == fresh.PlayerSide
          && setup.TimerMode == fresh.TimerMode && !setup.AssignOpening && setup.PersistedOpening == "");
        Check("reset persists the AI defaults", restored.Ai.Level == fresh.Level && restored.Ai.PlayerSide == fresh.PlayerSide && restored.Ai.TimerMode == fresh.TimerMode && restored.Ai.OpeningName == "");
      } finally { try { System.IO.Directory.Delete(dir, true); } catch { } }
    }
    failures += failed;
  }
}
