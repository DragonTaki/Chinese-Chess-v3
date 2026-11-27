// MainMenuTests.cs
// Update Date: 2026/10/14
// Version: v1.8
// MainMenuTests.cs
// Update Date: 2026/10/13
// Version: v1.6
using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Network;
using Engine.Security;
using Engine.Timing;
// MainMenuPresenter: submenu toggle, settings screens, exit confirm, new-game decisions.
static class MainMenuTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }

  sealed class FakeDialogs : IDialogService {
    public List<(string msg, ConfirmDialogType type)> Shown = new();
    public ConfirmDialogResult Answer = ConfirmDialogResult.No;
    public void ShowConfirm(string m, ConfirmDialogType t, Action<ConfirmDialogResult> cb) { Shown.Add((m, t)); cb(Answer); }
  }
  sealed class FakeLifetime : IAppLifetime { public int Exits; public void Exit() => Exits++; }
  sealed class EmptyStore : ICredentialStore {
    public bool IsSupported => true;
    public bool TryRead(string key, out string value) { value = null; return false; }
    public bool Write(string key, string value) => true;
    public bool Delete(string key) => true;
  }
  sealed class FakeNavigator : INavigator { public List<ScreenId> Shows = new(); public Action<ScreenId> OnShow; public void Show(ScreenId s) { Shows.Add(s); OnShow?.Invoke(s); } public bool IsShown(ScreenId s) => Shows.Count > 0 && Shows[^1] == s; }

  public static void Run(ref int f) {
    var dialogs = new FakeDialogs(); var life = new FakeLifetime(); var nav = new FakeNavigator();
    var game = new GameManager();
    var queue = new MainThreadQueue();
    using var ai = new AiOpponent(() => game, queue, nav, new Chinese_Chess_v3.Game.Configs.AiSettings());
    var session = new GameSession(() => game, nav, ai);
    var network = new NetworkManager();
    using var channel = new OnlineChannel(network);
    using var online = new OnlineSession(channel, queue, new EmptyStore(), nav, dialogs);
    var lobby = new LobbyPresenter(online, queue);
    var panel = new OnlineMenuPresenter(online, lobby);
    var login = new LoginPresenter(online);
    var setup = new AiSetupPresenter(session, new AiSettings(), new OpeningCatalog(new FolderSettings()), () => Array.Empty<OpeningLine>());
    var p = new MainMenuPresenter(session, dialogs, life, online, panel, setup);
    p.SubmenuOpened += o => { if (o == MainMenuOption.Multiplayer) panel.SetShown(true); };
    p.SubmenuClosed += o => { if (o == MainMenuOption.Multiplayer) panel.SetShown(false); };
    var log = new List<string>();
    p.SubmenuOpened += o => log.Add("+" + o);
    p.SubmenuClosed += o => log.Add("-" + o);

    p.Select(MainMenuOption.SinglePlayer);
    C("open: SinglePlayer shown", p.CurrentSubmenu == MainMenuOption.SinglePlayer && string.Join(",", log) == "+SinglePlayer");
    log.Clear(); p.Select(MainMenuOption.Settings);
    C("switch: old closed then new opened", p.CurrentSubmenu == MainMenuOption.Settings && string.Join(",", log) == "-SinglePlayer,+Settings");
    log.Clear(); p.Select(MainMenuOption.Settings);
    C("same again: collapsed", p.CurrentSubmenu == null && string.Join(",", log) == "-Settings");
    log.Clear(); p.Select(MainMenuOption.Help); p.CloseSubmenu();
    C("leave: closed and forgotten", p.CurrentSubmenu == null && string.Join(",", log) == "+Help,-Help");
    log.Clear(); p.Select(MainMenuOption.Help);
    C("back on the menu: first click opens", p.CurrentSubmenu == MainMenuOption.Help && string.Join(",", log) == "+Help");
    log.Clear(); p.CloseSubmenu(); p.CloseSubmenu();
    C("close twice: one event", string.Join(",", log) == "-Help");

    var help = new HelpMenuPresenter();
    p.CloseSubmenu(); p.Select(MainMenuOption.Help); help.Open();
    C("help opens lesson tab without back", p.CurrentSubmenu == MainMenuOption.Help
      && help.Tab == HelpMenuTab.Lessons
      && help.Model.Tabs.SequenceEqual(new[] { "基礎課程", "各玩法簡介" })
      && help.Model.Entries.Select(e => e.Label).SequenceEqual(new[] { "棋盤與棋子", "將帥與士相", "車馬炮", "兵與卒", "將軍與解殺", "勝負與和局", "絕殺入門" }));
    int helpChanges = 0; help.Changed += () => helpChanges++;
    var helpNav = nav.Shows.Count; var helpDialogs = dialogs.Shown.Count;
    foreach (var entry in help.Model.Entries) entry.Action();
    C("unwired lessons change nothing", helpChanges == 0 && help.Tab == HelpMenuTab.Lessons
      && nav.Shows.Count == helpNav && dialogs.Shown.Count == helpDialogs);
    help.SelectTab(1);
    C("help introduction tab swaps list without back", helpChanges == 1 && help.Tab == HelpMenuTab.ModeIntroductions
      && help.Model.Entries.Select(e => e.Label).SequenceEqual(new[] { "傳統象棋", "揭棋", "暗棋與明棋半盤", "三國暗棋" }));
    foreach (var entry in help.Model.Entries) entry.Action();
    C("unwired introductions change nothing", helpChanges == 1 && help.Tab == HelpMenuTab.ModeIntroductions
      && nav.Shows.Count == helpNav && dialogs.Shown.Count == helpDialogs);
    help.SelectTab(-1); help.SelectTab(2); help.SelectTab(1);
    C("invalid and current tabs change nothing", helpChanges == 1);
    help.SelectTab(0);
    C("switching tabs keeps submenu open", p.CurrentSubmenu == MainMenuOption.Help && help.Model.Entries.Count == 7);
    help.SelectTab(1); help.Open();
    C("reopening help resets to lessons", help.Tab == HelpMenuTab.Lessons);
    C("stable help content ids", HelpCatalog.Lessons.Select(e => e.ContentId).SequenceEqual(new[] {
      "board", "general-advisor-elephant", "rook-horse-cannon", "soldier", "check-escape", "result", "mate-intro" })
      && HelpCatalog.ModeIntroductions.Select(e => e.ContentId).SequenceEqual(new[] { "traditional", "jieqi", "dark-half", "three-kingdoms" }));

    C("settings screens", MainMenuPresenter.SettingsScreenOf(MainMenuOption.Settings) == SettingsScreen.Game && MainMenuPresenter.SettingsScreenOf(MainMenuOption.SinglePlayer) == null);
    // The game flows open inline submenus; Multiplayer first chooses the connection type.
    nav.Shows.Clear();
    int untouchedDialogs = dialogs.Shown.Count;
    foreach (var option in new[] { MainMenuOption.SinglePlayer }) {
      p.CloseSubmenu(); p.Select(option);
      C("kind submenu opens: " + option, MainMenuPresenter.IsSubmenu(option) && p.CurrentSubmenu == option && nav.Shows.Count == 0 && dialogs.Shown.Count == untouchedDialogs);
      p.Select(option);
      C("kind submenu collapses: " + option, p.CurrentSubmenu == null);
    }
    C("submenu options: 7, not Exit/Default", MainMenuPresenter.SubmenuOptions.Count == 7 && !MainMenuPresenter.IsSubmenu(MainMenuOption.Exit) && !MainMenuPresenter.IsSubmenu(MainMenuOption.Default));
    var entries = MainMenuOptions.Create(_ => { });
    C("option order", entries.Select(e => e.Id).SequenceEqual(new[] {
      MainMenuOption.SinglePlayer, MainMenuOption.Multiplayer,
      MainMenuOption.LoadGame, MainMenuOption.EndgameChallenge, MainMenuOption.OpeningPractice,
      MainMenuOption.Help, MainMenuOption.Settings, MainMenuOption.Exit }));
    C("label order", entries.Select(e => e.Label).SequenceEqual(new[] {
      "單機遊戲", "多人連線", "讀取存檔", "殘局闖關", "開局練習", "教學／幫助", "遊戲設定", "離開遊戲" }));
    C("every entry but exit is a submenu", entries.Count(e => MainMenuPresenter.IsSubmenu(e.Id)) == 7);
    p.CloseSubmenu(); p.Select(MainMenuOption.SinglePlayer);
    foreach (var kind in Enum.GetValues<GameKind>().Where(k => k != GameKind.Traditional)) {
      p.StartVsComputer(kind);
      C("computer kind not built yet does nothing: " + kind, nav.Shows.Count == 0 && game.ComputerSide == null && dialogs.Shown.Count == untouchedDialogs && p.CurrentSubmenu == MainMenuOption.SinglePlayer && online.State == OnlineState.LoggedOut && life.Exits == 0);
    }
    p.StartVsComputer(GameKind.Traditional);
    C("computer Traditional opens setup without starting", nav.Shows.Count == 0 && game.ComputerSide == null && p.CurrentSubmenu == MainMenuOption.SinglePlayer);
    C("computer setup final start succeeds", p.AiSetup.Start());
    C("computer Traditional starts only after final start", nav.Shows.SequenceEqual(new[] { ScreenId.Game }) && game.ComputerSide == PlayerSide.Player2 && game.LocalSide == PlayerSide.Player1
      && game.Moves.Count == 0 && dialogs.Shown.Count == untouchedDialogs && online.State == OnlineState.LoggedOut && life.Exits == 0);
    nav.Shows.Clear(); game.ResetBoardToDefault();
    p.Select(MainMenuOption.Multiplayer);
    C("multiplayer opens the merged first page inside a submenu", MainMenuPresenter.IsSubmenu(MainMenuOption.Multiplayer)
      && p.CurrentSubmenu == MainMenuOption.Multiplayer && panel.Page == OnlineMenuPage.Login && panel.IsFirstPage
      && nav.Shows.SequenceEqual(new[] { ScreenId.MainMenu }) && dialogs.Shown.Count == untouchedDialogs);
    p.Select(MainMenuOption.Multiplayer);
    C("multiplayer button again collapses", p.CurrentSubmenu == null);

    // A session request (the login-success return path) opens kinds without a second login check.
    online.ShowPanel(OnlineMenuPage.GameKinds);
    C("session request opens kinds", p.CurrentSubmenu == MainMenuOption.Multiplayer
      && panel.Page == OnlineMenuPage.GameKinds && online.PendingPanelPage == null);
    C("online kind and mode order", panel.GameKinds().Select(e => e.Id).SequenceEqual(new[] {
      GameKind.Traditional, GameKind.Flip, GameKind.DarkHalf, GameKind.OpenHalf, GameKind.ThreeKingdoms })
      && panel.Modes().Select(e => e.Id).SequenceEqual(new[] {
      OnlineMode.Ranked, OnlineMode.Evaluation, OnlineMode.Arena, OnlineMode.CustomRoom }));
    // Board groups: 大盤 (傳統, 揭棋), 小盤 (暗棋半盤, 明棋半盤), 其他 (三國半盤, blank); shared by all three submenus.
    var chosen = new List<GameKind>();
    var groups = NewGameOptions.Create(chosen.Add);
    C("board group headings", groups.Select(g => g.Title).SequenceEqual(new[] { "大盤", "小盤", "其他" }));
    C("board group left kinds", groups.Select(g => g.Left.Id).SequenceEqual(new[] { GameKind.Traditional, GameKind.DarkHalf, GameKind.ThreeKingdoms }));
    C("board group right kinds and blank slot", groups[0].Right?.Id == GameKind.Flip && groups[1].Right?.Id == GameKind.OpenHalf && groups[2].Right == null);
    C("board group labels", groups.SelectMany(g => g.Entries).Select(e => e.Label).SequenceEqual(new[] { "傳統大盤", "揭棋大盤", "暗棋半盤", "明棋半盤", "三國半盤" }));
    C("every game kind appears exactly once", groups.SelectMany(g => g.Entries).Select(e => e.Id).OrderBy(k => k).SequenceEqual(Enum.GetValues<GameKind>().OrderBy(k => k)));
    foreach (var entry in groups.SelectMany(g => g.Entries)) entry.Action();
    C("board group buttons call back with their kind", chosen.SequenceEqual(new[] { GameKind.Traditional, GameKind.Flip, GameKind.DarkHalf, GameKind.OpenHalf, GameKind.ThreeKingdoms }));
    var onlineGroups = panel.GroupedKinds();
    C("online groups match the shared groups", onlineGroups.Select(g => (g.Title, g.Left.Id, g.Right?.Id)).SequenceEqual(groups.Select(g => (g.Title, g.Left.Id, g.Right?.Id))));
    int beforeOnlineNavigation = nav.Shows.Count;
    foreach (var entry in panel.GameKinds().Where(e => e.Id != GameKind.Traditional)) {
      entry.Action();
      C("unwired online kind does nothing: " + entry.Id, panel.Page == OnlineMenuPage.GameKinds
        && nav.Shows.Count == beforeOnlineNavigation && dialogs.Shown.Count == untouchedDialogs);
    }
    panel.GameKinds().Single(e => e.Id == GameKind.Traditional).Action();
    C("traditional opens modes in the panel", panel.Page == OnlineMenuPage.Modes
      && p.CurrentSubmenu == MainMenuOption.Multiplayer && nav.Shows.Count == beforeOnlineNavigation);
    foreach (var entry in panel.Modes().Where(e => e.Id != OnlineMode.CustomRoom)) {
      entry.Action();
      C("unwired online mode does nothing: " + entry.Id, panel.Page == OnlineMenuPage.Modes
        && nav.Shows.Count == beforeOnlineNavigation && dialogs.Shown.Count == untouchedDialogs);
    }
    panel.Modes().Single(e => e.Id == OnlineMode.CustomRoom).Action();
    C("custom room opens lobby and refreshes", panel.Page == OnlineMenuPage.Lobby && lobby.IsActive);
    panel.Back();
    C("lobby back returns to modes and stops refresh", panel.Page == OnlineMenuPage.Modes && !lobby.IsActive);
    panel.Back();
    C("modes back returns to kinds", panel.Page == OnlineMenuPage.GameKinds);
    panel.Back();
    C("kinds is the first page and keeps the submenu open", panel.IsFirstPage && p.CurrentSubmenu == MainMenuOption.Multiplayer);

    p.CloseSubmenu();
    panel.OpenPage(OnlineMenuPage.Lobby);
    C("hidden lobby does not refresh", !lobby.IsActive);
    online.ShowPanel(OnlineMenuPage.Lobby);
    p.CloseSubmenu();
    C("leaving main menu stops lobby refresh", !lobby.IsActive && p.CurrentSubmenu == null);
    // A return request must survive CloseSubmenu during navigation before OnEnter consumes it.
    var detachedNav = new FakeNavigator();
    using var detachedOnline = new OnlineSession(channel, queue, new EmptyStore(), detachedNav, dialogs);
    detachedOnline.ShowPanel(OnlineMenuPage.Lobby);
    C("return page is pending until main menu consumes it", detachedOnline.PendingPanelPage == OnlineMenuPage.Lobby
      && detachedOnline.TakePanelPage() == OnlineMenuPage.Lobby && detachedOnline.TakePanelPage() == null);
    nav.OnShow = screen => {
      p.CloseSubmenu();
      C("navigation keeps pending panel page while closing submenu", online.PendingPanelPage == OnlineMenuPage.Lobby);
      p.Shown();
    };
    online.ShowPanel(OnlineMenuPage.Lobby);
    C("main menu enter consumes lobby request once", panel.Page == OnlineMenuPage.Lobby
      && p.CurrentSubmenu == MainMenuOption.Multiplayer && online.PendingPanelPage == null && lobby.IsActive);
    nav.OnShow = null;
    panel.Logout();
    C("logout returns to login and stops refresh", online.State == OnlineState.LoggedOut
      && panel.Page == OnlineMenuPage.Login && p.CurrentSubmenu == MainMenuOption.Multiplayer && !lobby.IsActive);
    nav.Shows.Clear();

    log.Clear(); p.Select(MainMenuOption.LoadGame); dialogs.Answer = ConfirmDialogResult.No; p.Select(MainMenuOption.Exit);
    C("exit no: asked, not exited, submenu kept", dialogs.Shown.Last() == (MenuTexts.ConfirmExit, ConfirmDialogType.YesNo) && life.Exits == 0 && p.CurrentSubmenu == MainMenuOption.LoadGame);
    dialogs.Answer = ConfirmDialogResult.Yes; p.Select(MainMenuOption.Exit);
    C("exit yes: exited", life.Exits == 1);

    int setupRequests = 0;
    p.SinglePlayerSetupRequested += _ => setupRequests++;
    foreach (var kind in Enum.GetValues<GameKind>()) {
      p.PrepareSinglePlayer(kind);
      C("local kind opens settings without starting: " + kind, p.SinglePlayerKind == kind && nav.Shows.Count == 0);
      p.BackToKinds();
      p.StartPreparedSinglePlayer();
      C("back cancels prepared local start: " + kind, p.SinglePlayerKind == null && nav.Shows.Count == 0);
    }
    C("every local kind requests a settings page", setupRequests == 5);
    C("pre-game bottom row: 返回 / 重置 / 開始遊戲", PreGameSetup.BottomRow.Select(b => b.Text).SequenceEqual(new[] { "返回", "重置", "開始遊戲" }));
    int before = dialogs.Shown.Count;
    var goodSplit = game.DefaultRulesFor(GameKind.ThreeKingdoms).HalfCrossTeams;
    var emptySplit = goodSplit;
    foreach (var col in Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms.ThreeKingdomsTeamSplit.Colors)
      foreach (var ty in Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms.ThreeKingdomsTeamSplit.Types)
        if (emptySplit.TeamOf(col, ty) == 3) emptySplit = emptySplit.With(col, ty, 2);
    game.DefaultRulesFor(GameKind.ThreeKingdoms).HalfCrossTeams = emptySplit;
    p.PrepareSinglePlayer(GameKind.ThreeKingdoms);
    p.StartPreparedSinglePlayer();
    C("new game 三國 with a team left empty: message, no navigation", dialogs.Shown.Count == before + 1 && dialogs.Shown.Last().msg == MenuTexts.TeamSplitInvalid && nav.Shows.Count == 0);
    game.DefaultRulesFor(GameKind.ThreeKingdoms).HalfCrossTeams = goodSplit;
    p.PrepareSinglePlayer(GameKind.ThreeKingdoms);
    p.StartPreparedSinglePlayer();
    C("new game 三國: game screen shown, HalfCross board", nav.Shows.SequenceEqual(new[] { ScreenId.Game }) && game.Board.Type == Chinese_Chess_v3.Game.Core.Boards.BoardType.HalfCross);
    p.PrepareSinglePlayer(GameKind.Traditional);
    p.StartPreparedSinglePlayer();
    C("new game traditional: game screen shown", nav.Shows.SequenceEqual(new[] { ScreenId.Game, ScreenId.Game }) && game.Board.Type == Chinese_Chess_v3.Game.Core.Boards.BoardType.Full);
    var leftMenu = Chinese_Chess_v3.Game.Application.GameScreen.GameMenuOptions.Create(_ => { }).Select(e => e.Label);
    var controls = Chinese_Chess_v3.Game.Application.GameScreen.GameControlOptions.Create(_ => { }).Select(e => e.Label);
    C("game screen: left menu = navigation and files, function buttons apart (top-left, author 2026-10-14)",
      leftMenu.SequenceEqual(new[] { "儲存遊戲", "載入佈局", "回到主畫面" }) && controls.SequenceEqual(new[] { "悔棋", "重新開始", "放棄對局", "暫停" }));
    C("labels", NewGameOptions.LabelOf(GameKind.ThreeKingdoms) == "三國半盤" && MainMenuOptions.Create(_ => { })[6].Label == "遊戲設定");
    f += F;
  }
}
