// GameLayoutChecks.cs
// Update Date: 2026/10/14
// Version: v1.1

using System;
using System.Linq;

using Chinese_Chess_v3.Game.Application.InfoBoards;
using Chinese_Chess_v3.Game.Application.GameScreen;
using Chinese_Chess_v3.Game.UI.Menus.GameMenu;
using Chinese_Chess_v3.Game.UI.Constants;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.Saves;
using Chinese_Chess_v3.Game.UI.Sidebars;
using Chinese_Chess_v3.Game.UI.Sidebars.InfoBoards;
using Chinese_Chess_v3.Game.UI.Sidebars.GameControls;
using Chinese_Chess_v3.Game.UI.Sidebars.LoggerBoxes;

using Engine.UI.Core.Elements;
using Engine.UI.Core.Interfaces;
using Engine.UI.Constants.Core;
using Microsoft.Extensions.DependencyInjection;

internal static class GameLayoutChecks
{
    public static void Run(ServiceProvider services, Action<string, bool, string> check)
    {
        var game = services.GetRequiredService<GameManager>();
        var model = services.GetRequiredService<InfoBoardViewModel>();
        var factory = services.GetRequiredService<IUiFactory>();
        using var menu = factory.CreateDIElement<UIGameMenu, UIGameMenuHandler, UIGameMenuRenderer>();
        var sidebar = menu.Children.OfType<UISidebar>().Single();
        var controls = menu.Children.OfType<UIGameControls>().Single();
        check("four function buttons in left column", controls.Children.OfType<UIButton>().Count() == 4
            && controls.LocalPosition.Current.X + controls.Size.X <= UILayoutSheet.GameScreen.MenuPanelWidth, null);
        check("function style differs from menu gradient", controls.Children.OfType<UIButton>().All(b =>
            ReferenceEquals(b.Style, UILayoutStyles.GameControls.Button.Style)), null);
        check("function buttons above navigation", controls.LocalPosition.Current.Y + controls.Size.Y
            <= menu.ScrollContainer.LocalPosition.Current.Y, null);
        void Verify(string mode, PlayerSide? own, params PlayerSide[] top)
        {
            check(mode + " player order", model.OwnSide == own && model.TopSides.SequenceEqual(top), null);
            sidebar.ResetGameUI();
            var blocks = sidebar.Children.OfType<UIInfoBoard>()
                .Where(b => b.LayoutRules.Display != DisplayMode.None).OrderBy(b => b.LayoutRules.Order).ToArray();
            var expected = own.HasValue ? top.Concat(new[] { own.Value }).ToArray() : top;
            check(mode + " visible blocks", blocks.Select(b => b.Side).SequenceEqual(expected), null);
            check(mode + " live block data", blocks.All(b => b.ViewModel == model
                && !string.IsNullOrEmpty(model.NameWithCheck(b.Side))
                && !string.IsNullOrEmpty(model.TotalTimeText(b.Side))
                && !string.IsNullOrEmpty(model.StepTimeText(b.Side))), null);
            check(mode + " no controls in right column", !sidebar.Children.OfType<UIGameControls>().Any(), null);
            var log = sidebar.Children.OfType<UILoggerBox>().Single();
            check(mode + " log between player groups", blocks.Take(top.Length).All(b =>
                b.LocalPosition.Current.Y + b.Size.Y <= log.LocalPosition.Current.Y)
                && (!own.HasValue || log.LocalPosition.Current.Y + log.Size.Y <= blocks.Last().LocalPosition.Current.Y), null);
            check(mode + " blocks fit sidebar", blocks.All(b => b.LocalPosition.Current.Y >= 0
                && b.LocalPosition.Current.Y + b.Size.Y <= sidebar.Size.Y), null);
        }
        game.ResetBoardToDefault();
        Verify("hot-seat", null, PlayerSide.Player1, PlayerSide.Player2);
        var presenter = services.GetRequiredService<GameScreenPresenter>();
        presenter.TogglePause();
        var timers = new[] { game.Player1.Timer, game.Player2.Timer };
        var total = timers.Select(t => t.CurrentTotalTime).ToArray();
        var step = timers.Select(t => t.CurrentStepTime).ToArray();
        System.Threading.Thread.Sleep(30);
        foreach (var timer in timers) timer.Update();
        check("local pause freezes both clocks", game.IsPaused && timers.Select(t => t.CurrentTotalTime).SequenceEqual(total)
            && timers.Select(t => t.CurrentStepTime).SequenceEqual(step), null);
        int ply = game.Moves.Count;
        game.HandleClick(1, 7);
        check("pause blocks click and move", game.SelectedPiece == null && game.Moves.Count == ply && !game.TryMove(1, 7, 1, 0), null);
        check("pause state and resume label visible", model.IsPaused && presenter.PauseLabel == "繼續"
            && model.NameWithCheck(PlayerSide.Player1).Contains("已暫停"), null);
        presenter.TogglePause();
        System.Threading.Thread.Sleep(30);
        foreach (var timer in timers) timer.Update();
        check("resume restores active clock", !game.IsPaused && presenter.PauseLabel == "暫停"
            && game.Player1.Timer.CurrentTotalTime > total[0] && game.Player2.Timer.CurrentTotalTime == total[1], null);
        check("resume restores board input", game.TryMove(1, 7, 1, 0), null);
        game.StartVsComputer(PlayerSide.Player1, "Computer");
        Verify("computer first", PlayerSide.Player2, PlayerSide.Player1);
        var ai = services.GetRequiredService<AiOpponent>();
        ai.Tick();
        check("computer search starts before pause", ai.IsThinking, null);
        presenter.TogglePause();
        check("pause cancels active computer search", !ai.IsThinking, null);
        ai.Tick();
        check("computer does not search or move while paused", game.IsPaused && !ai.IsThinking && game.Moves.Count == 0, null);
        presenter.TogglePause();
        game.StartVsComputer(PlayerSide.Player2, "Computer");
        Verify("computer second", PlayerSide.Player1, PlayerSide.Player2);
        game.StartRemote(BoardConfigLoader.Load(), game.Rules, PlayerSide.Player2,
            PlayerSide.Player1, new[] { "Opponent", "Human" });
        model.SetAway(new[] { true, false });
        Verify("online", PlayerSide.Player2, PlayerSide.Player1);
        presenter.TogglePause();
        check("online pause is a no-op", !game.IsPaused && presenter.PauseLabel == "暫停", null);
        check("online away suffix retained", model.NameWithCheck(PlayerSide.Player1) != model.GetPlayerName(PlayerSide.Player1), null);
        game.StartThreeKingdoms(ThreeKingdomsDealer.Create());
        Verify("three-player hot-seat", null, PlayerSide.Player1, PlayerSide.Player2, PlayerSide.Player3);
        check("three-player status retained", model.TopSides.All(s => !string.IsNullOrEmpty(model.ThreeKingdomsStatus(s))), null);
        // The current remote entry point only accepts two players; exercise the view model's three-player remote ordering.
        typeof(GameManager).GetProperty(nameof(GameManager.IsRemote)).SetValue(game, true);
        typeof(GameManager).GetField("_remoteNames", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(game, new[] { "A", "B", "C" });
        typeof(GameManager).GetProperty(nameof(GameManager.LocalSide)).SetValue(game, PlayerSide.Player3);
        Verify("three-player remote", PlayerSide.Player3, PlayerSide.Player1, PlayerSide.Player2);
        game.StartEndgame(new EndgamePuzzle { Fen = XiangqiFen.StartPosition, Title = "Test" });
        Verify("endgame", game.LocalSide, model.RightSide);
        presenter.TogglePause();
        check("endgame can pause", game.IsPaused, null);
        presenter.TogglePause();
        game.StartOpening(new OpeningLine { Fen = XiangqiFen.StartPosition, Title = "Test", PlayerSide = PlayerSide.Player2 });
        Verify("opening", PlayerSide.Player2, PlayerSide.Player1);
        presenter.TogglePause();
        check("opening can pause", game.IsPaused, null);
        presenter.TogglePause();
        game.LoadSavedGame(new SavedGame { Fen = XiangqiFen.StartPosition, Title = "Test", PlayerSide = PlayerSide.Player2 });
        Verify("loaded hot-seat", null, PlayerSide.Player1, PlayerSide.Player2);
        game.LoadSavedGame(new SavedGame { Fen = XiangqiFen.StartPosition, Title = "Test", Mode = GameMode.Opening,
            PlayerSide = PlayerSide.Player2 });
        Verify("loaded opening", PlayerSide.Player2, PlayerSide.Player1);
        game.ResetBoardToDefault();
        typeof(GameManager).GetProperty(nameof(GameManager.IsReplaying)).SetValue(game, true);
        presenter.TogglePause();
        check("replay pause is a no-op", !game.IsPaused, null);
        typeof(GameManager).GetProperty(nameof(GameManager.IsReplaying)).SetValue(game, false);
        game.Resign(game.CurrentTurn);
        presenter.TogglePause();
        check("finished game pause is a no-op", !game.IsPaused, null);
        game.ResetBoardToDefault();
    }
}
