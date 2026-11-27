// LocalGameChecks.cs
// Update Date: 2026/10/14
// Version: v1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.UI.Constants;
using Chinese_Chess_v3.Game.UI.Menus.KindMenu;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;

using Engine.Platform;
using Engine.Timing;
using Engine.UI.Core.Bases;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Interfaces;

using Microsoft.Extensions.DependencyInjection;

internal static class LocalGameChecks
{
    private sealed class Navigator : INavigator
    {
        public ScreenId? Screen;
        public void Show(ScreenId screen) => Screen = screen;
        public bool IsShown(ScreenId screen) => Screen == screen;
    }

    private sealed class Dialogs : IDialogService
    {
        public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback) { }
    }

    public static void Run(ServiceProvider services, string repo, Action<string, bool, string> check)
    {
        var entries = MainMenuOptions.Create(_ => { });
        check("merged menu has eight entries in the required order", entries.Select(e => e.Id).SequenceEqual(new[] {
            MainMenuOption.SinglePlayer, MainMenuOption.Multiplayer, MainMenuOption.LoadGame,
            MainMenuOption.EndgameChallenge, MainMenuOption.OpeningPractice, MainMenuOption.Help,
            MainMenuOption.Settings, MainMenuOption.Exit }), null);
        var colors = MenuAccent.Gradient(entries.Count);
        check("eight-button gradient retains blue and red endpoints", colors.First() == MenuAccent.At(0)
            && colors.Last() == MenuAccent.At(1), null);
        float gap = MenuSpacing.Gap(800, entries.Count, 60, 40, 8);
        check("eight-button spacing fits the viewport", entries.Count * 60 + (entries.Count - 1) * gap <= 800, null);

        var live = services.GetRequiredService<PlayerSettings>();
        check("AI computer defaults on", live.Ai.Enabled, null);
        var repertoire = new[] { new OpeningLine { Fen = XiangqiFen.StartPosition, Title = "Test opening",
            PlayerSide = PlayerSide.Player2, Moves = new[] { IccsMove.Parse("h2e2"), IccsMove.Parse("h9g7") } } };
        var form = new AiSetupPresenter(services.GetRequiredService<GameSession>(), live.Ai, new OpeningCatalog(new FolderSettings()), () => repertoire);
        typeof(MainMenuPresenter).GetField("_aiSetup", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(services.GetRequiredService<MainMenuPresenter>(), form);
        var factory = services.GetRequiredService<IUiFactory>();
        using var panel = factory.CreateDIElement<UIKindMenu, UIKindMenuHandler, UIKindMenuRenderer>();
        panel.Purpose = KindMenuPurpose.SinglePlayer;
        panel.ShowSinglePlayerSetup(GameKind.Traditional);
        check("single-player setup has three tabs for every board kind", Enum.GetValues<GameKind>().All(kind =>
            SettingsMenuContent.LocalPages(kind).Select(p => p.Title).SequenceEqual(new[] { "規則", "計時", "電腦" })), null);
        typeof(UIKindMenu).GetMethod("ShowSetupPage", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, new object[] { 2 });
        var controls = Descendants(panel).ToArray();
        var enabled = controls.OfType<UICheckbox>().Single(c => c.Text == "AI 電腦");
        var assign = controls.OfType<UICheckbox>().Single(c => c.Text != "AI 電腦");
        var options = controls.OfType<UIDropdown>().ToArray();
        check("computer tab uses a checked checkbox and visible computer options", enabled.IsChecked && enabled.IsEnabled
            && options.Length == 3 && options.Take(2).All(c => c.IsEnabled), null);
        check("unassigned opening dropdown stays locked", !options.Last().IsEnabled, null);
        assign.IsChecked = true;
        typeof(UICheckbox).GetMethod("NotifyChanged", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(assign, null);
        enabled.IsChecked = false;
        typeof(UICheckbox).GetMethod("NotifyChanged", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(enabled, null);
        check("AI off greys and locks every computer option while keeping the checkbox usable", enabled.IsEnabled
            && !assign.IsEnabled && options.All(c => !c.IsEnabled)
            && controls.OfType<UILabeledRow>().All(r => ReferenceEquals(r.TextBrush, UILayoutStyles.SettingsMenu.DisabledItemTextBrush)), null);
        check("AI checkbox saves immediately", !PlayerSettingsFile.Load(services.GetRequiredService<Engine.Configs.SettingsFile>().FilePath).Ai.Enabled, null);
        enabled.IsChecked = true;
        typeof(UICheckbox).GetMethod("NotifyChanged", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(enabled, null);
        check("AI on restores all choices and preserves assigned opening", options.All(c => c.IsEnabled)
            && assign.IsEnabled && assign.IsChecked, null);

        string path = Path.Combine(Path.GetTempPath(), "local-game-check-" + Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            var settings = new PlayerSettings();
            var model = SettingsScreenModel.ForLocalGame(GameKind.Traditional, settings, PlayerSettingsFile.Open(settings, path), new Dialogs());
            var clock = (SettingsChoiceItem)model.Pages[1].Sections[0].Items[0];
            settings.Ai.Enabled = false;
            check("AI off shows original countdown timer", settings.Rules.RulesFor(GameKind.Traditional).TimerMode == TimerMode.CountDown, null);
            settings.Ai.TimerMode = TimerMode.CountDown;
            clock.SetIndex(settings, 1);
            check("local clock edit leaves computer clock independent", settings.Rules.RulesFor(GameKind.Traditional).TimerMode == TimerMode.CountUp
                && settings.Ai.TimerMode == TimerMode.CountDown, null);
            settings.Ai.TimerMode = TimerMode.CountDown;
            model.ResetToDefaults();
            check("reset restores AI on and both timer defaults and persists them", settings.Ai.Enabled
                && settings.Ai.TimerMode == TimerMode.CountUp && settings.Rules.RulesFor(GameKind.Traditional).TimerMode == TimerMode.CountDown
                && PlayerSettingsFile.Load(path).Ai.Enabled, null);
        }
        finally { if (File.Exists(path)) File.Delete(path); }

        var game = new GameManager();
        var nav = new Navigator();
        var defaults = new AiSettings { Enabled = false };
        int loads = 0;
        using var opponent = new AiOpponent(() => game, new MainThreadQueue(), nav, defaults, null);
        var session = new GameSession(() => game, nav, opponent);
        var setup = new AiSetupPresenter(session, defaults, new OpeningCatalog(new FolderSettings()), () => { loads++; return Array.Empty<OpeningLine>(); });
        setup.Prepare(GameKind.Traditional);
        check("AI off starts original local game with no computer or opening book", setup.Start()
            && game.ComputerSide == null && !opponent.IsThinking && loads == 0 && game.Rules.TimerMode == TimerMode.CountDown, null);
        defaults.Enabled = true;
        setup.Load(defaults);
        check("AI on still starts computer game with count-up timer", setup.Start()
            && game.ComputerSide == PlayerSide.Player2 && game.Rules.TimerMode == TimerMode.CountUp && loads == 1, null);
        defaults.Enabled = false;
        setup.Load(defaults);
        check("AI off after computer game stops the opponent", setup.Start() && game.ComputerSide == null && !opponent.IsThinking, null);
    }

    private static IEnumerable<UIElementBase> Descendants(UIElementBase element)
    {
        yield return element;
        foreach (var child in element.Children)
            foreach (var descendant in Descendants(child)) yield return descendant;
    }
}
