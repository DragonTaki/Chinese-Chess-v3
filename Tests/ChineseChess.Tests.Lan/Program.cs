/* ----- ----- ----- ----- */
// Program.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/14
// Version: v1.4
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Game.Application.GameLog;
using Chinese_Chess_v3.Game.Application.GameScreen;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Network.Lan;
using Chinese_Chess_v3.Network;
using Chinese_Chess_v3.Network.Protocol;

using Engine.Localization;
using Engine.Timing;
using Engine.Security;

internal static class Program
{
    private static int _checks;
    private static readonly List<string> Failures = new();

    public static async Task<int> Run()
    {
        Failures.Clear();
        _checks = 0;
        Lang.Load(TestPaths.Repository + "/Assets/Lang");
        var queue = new MainThreadQueue();
        using var host = new LanSession(queue);
        using var guest = new LanSession(queue);
        var hostBoard = new GameManager();
        var guestBoard = new GameManager();
        var hostNavigation = new Navigation();
        var guestNavigation = new Navigation();
        var hostGame = new GameSession(() => hostBoard, hostNavigation);
        var guestGame = new GameSession(() => guestBoard, guestNavigation);
        var hostLog = new GameLogComposer(hostBoard);
        var guestLog = new GameLogComposer(guestBoard);
        using var hostBridge = new LanGameBridge(host, hostGame, hostLog);
        using var guestBridge = new LanGameBridge(guest, guestGame, guestLog);
        var dialogs = new Dialogs();
        var hostControls = new GameScreenPresenter(hostGame, dialogs, hostNavigation, new PlayerNameSettings(), hostLog, hostBridge);
        var guestControls = new GameScreenPresenter(guestGame, dialogs, guestNavigation, new PlayerNameSettings(), guestLog, guestBridge);
        using var channel = new OnlineChannel(new NetworkManager());
        var credentials = new Credentials();
        using var online = new OnlineSession(channel, queue, credentials, guestNavigation, dialogs);
        using var lanMenu = new LanMenuPresenter(guest, guestBridge, online, queue, new PlayerNameSettings());
        using var hostMenu = new LanMenuPresenter(host, hostBridge, online, queue, new PlayerNameSettings());
        var menu = new OnlineMenuPresenter(online, new LobbyPresenter(online, queue), lanMenu);
        online.EnterMultiplayer();
        menu.OpenPage(online.TakePanelPage().Value);
        Check(menu.Page == OnlineMenuPage.Login && menu.IsFirstPage && !menu.IsLoggedIn,
            "Multiplayer opens the logged-out online form on the combined first page");
        int readsBeforeLan = credentials.Reads;
        menu.ChooseLan();
        Check(menu.Page == OnlineMenuPage.Lan && menu.IsLan && credentials.Reads == readsBeforeLan,
            "LAN join opens directly without reading account credentials or choosing a mode");
        bool editedBeforeRoom = false;
        lanMenu.Edit(_ => editedBeforeRoom = true);
        Check(!editedBeforeRoom && !lanMenu.CanEditSettings, "LAN settings cannot be edited before creating a room");
        menu.Back();
        Check(menu.IsFirstPage && !menu.IsLan, "Back from LAN search returns to the combined page");
        menu.ChooseLan();
        var errors = new List<string>();
        host.Failed += errors.Add;
        guest.Failed += errors.Add;
        var rules = new RuleSettings { TimerMode = TimerMode.CountUp };
        RoomSettingsDto settings = OnlineRoomSettings.Create(GameKind.Traditional, rules, OnlineFirstMover.Guest, false);
        host.Create("Host", settings);

        Check(host.Room.RoomId.Length == 6 && host.Room.RoomId.All(char.IsAsciiDigit), "Host chooses a six-digit room number");

        IReadOnlyList<LanHost> nearby = await guest.DiscoverAsync();
        Check(nearby.Count == 1 && nearby[0].RoomId == host.Room.RoomId, "Broadcast discovery finds the host without an account");
        Check(nearby[0].Endpoint.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork, "Discovery uses the UDP sender's IPv4 address");
        lanMenu.Nickname = "Guest";
        lanMenu.RoomAddress = host.Room.RoomId;
        lanMenu.JoinByNumber();
        await Until(queue, () => guest.Room != null && host.IsConnected);
        Check(host.Room.Seats[1].Name == "Guest" && guest.Room.Seats[0].Name == "Host", "Nickname handshake fills both seats");
        Check(guest.Game == null, "Joining by room number does not start an unready game");
        bool guestEdit = guest.UpdateSettings(settings with { FirstMover = RoomNames.FirstMoverHost });
        Check(!guestEdit && !lanMenu.CanEditSettings, "A guest sees settings read-only and cannot change the room");
        host.SetReady(true);
        Check(hostMenu.CanEditSettings, "Host can edit settings only after creating its room");
        hostMenu.Edit(values => values.Rules.RulesFor(GameKind.Traditional).TotalTimeMinutes = 23);
        Check(host.Room.Settings.Timer.TotalMinutes == 23, "Host editor applies settings inside the waiting room");
        hostMenu.ChooseKind(GameKind.Flip);
        hostMenu.ChooseMode(OnlineMode.Ranked);
        Check(host.Room.Settings.Kind == RoomNames.KindTraditional && host.Room.Settings.Mode == RoomNames.ModeCustom,
            "Unbuilt LAN room kinds and modes leave the chosen settings unchanged");
        await Until(queue, () => guest.Room.Settings.Timer.TotalMinutes == 23);
        Check(!host.Room.Seats[0].Ready && !guest.Room.Seats[0].Ready,
            "A settings change reaches the guest and clears ready marks");

        host.SetReady(true);
        Check(host.Game == null, "One ready player does not start the game");
        guest.SetReady(true);
        await Until(queue, () => host.Game != null && guest.Game != null);
        Check(host.Game.YourSide == 2 && guest.Game.YourSide == 1, "Guest-first assigns Player1 to the guest");
        Check(host.Game.Timer.Mode == RoomNames.TimerCountUp, "Count-up settings reach both players");
        Check(hostBoard.IsRemote && guestBoard.IsRemote && hostBoard.LocalSide == PlayerSide.Player2 && guestBoard.LocalSide == PlayerSide.Player1,
            "Both bridges start real remote boards with the chosen local seats");
        Check(hostNavigation.IsShown(ScreenId.Game) && guestNavigation.IsShown(ScreenId.Game), "Both sessions navigate to their game screen");

        GameUpdateDto hostUpdate = null;
        GameUpdateDto guestUpdate = null;
        host.GameUpdated += update => hostUpdate = update;
        guest.GameUpdated += update => guestUpdate = update;
        host.SendMove(0, 3, 0, 4);
        Check(hostUpdate?.Rejected == "NotYourTurn", "Host cannot move during the guest's turn");
        guest.SendMove(0, 6, 1, 6);
        await Until(queue, () => guestUpdate != null);
        Check(guestUpdate.Rejected == "IllegalMove", "Host rejects an illegal guest move");

        hostUpdate = guestUpdate = null;
        guestBoard.HandleClick(0, 6);
        guestBoard.HandleClick(0, 5);
        Check(guestBoard.IsInputLocked && guestBoard.Moves.Count == 0, "A guest board click sends an intent without moving locally");
        await Until(queue, () => guestUpdate?.Ply == 1 && hostUpdate?.Ply == 1);
        Check(!hostUpdate.IsRejected && guestUpdate.Position.ToMove == 2, "Legal guest move is validated and broadcast");
        Check(guestUpdate.Position.Pieces.Exists(piece => piece.X == 0 && piece.Y == 5 && piece.Side == 1), "Broadcast includes the authoritative moved piece");
        Check(OnlinePosition.Matches(hostBoard, guestUpdate.Position) && OnlinePosition.Matches(guestBoard, guestUpdate.Position)
            && !guestBoard.IsInputLocked, "Both board bridges apply the confirmed move and unlock input");
        hostBoard.HandleClick(0, 3);
        hostBoard.HandleClick(0, 4);
        Check(!hostBoard.IsInputLocked && hostBoard.Moves.Count == 2, "Synchronous host authority updates do not leave the board locked");
        await Until(queue, () => guestUpdate?.Ply == 2);
        Check(guestUpdate.Position.ToMove == 1, "Host's legal reply advances the turn");
        hostControls.Restart();
        hostBoard.PauseGame();
        Check(hostBoard.Moves.Count == 2 && !hostBoard.CanUndo && !hostBoard.IsPaused, "An active LAN game cannot restart, undo or pause locally");

        ClocksDto clocks = null;
        guest.TimerSynced += value => clocks = value;
        await Until(queue, () => clocks != null);
        Check(clocks.Sides.Count == 2 && clocks.ToMove == 0, "Host synchronizes both clocks");
        guestBoard.HandleClick(2, 6);
        guestBoard.HandleClick(2, 5);
        await Until(queue, () => guestUpdate?.Ply == 3);
        Check(guestBoard.CurrentTurn == PlayerSide.Player2, "Resign control is tested while the other player is to move");

        EndGameDto hostEnd = null;
        EndGameDto guestEnd = null;
        host.GameEnded += value => hostEnd = value;
        guest.GameEnded += value => guestEnd = value;
        guestControls.ResignSideToMove();
        await Until(queue, () => hostEnd != null && guestEnd != null && guest.Room.State == RoomNames.StateWaiting);
        Check(hostEnd.Winner == 2 && guestEnd.Reason == "Resign", "Resignation reaches both players with the correct winner");
        Check(!host.Room.Seats[0].Ready && !guest.Room.Seats[1].Ready, "A finished game clears ready marks");
        Check(hostBoard.IsGameOver && guestBoard.IsGameOver && guestBoard.Winner == PlayerSide.Player2,
            "Game controls resign the local seat and both displayed boards receive the result");
        guestControls.Restart();
        Check(online.PendingPanelPage == OnlineMenuPage.Lan && guestBoard.IsGameOver, "Restart from a final board returns to its waiting room");

        host.SetReady(true);
        guest.SetReady(true);
        await Until(queue, () => host.Game != null && guest.Game != null);
        guest.Stop();
        await Until(queue, () => host.Room.Seats[1] == null);
        Check(host.Game == null && hostEnd.Reason == "Disconnect", "Disconnect ends the game and returns the host to a waiting room");
        Check(errors.Count == 0, "Normal room, move and leave flow reports no transport failures");
        lanMenu.RoomAddress = nearby[0].Endpoint.ToString();
        lanMenu.JoinByNumber();
        await Until(queue, () => guest.Room != null && host.IsConnected);
        host.SetReady(true);
        guest.SetReady(true);
        await Until(queue, () => host.Game != null && guest.Game != null);
        Check(!host.UpdateSettings(settings), "Room settings cannot change during a game");
        guestEnd = null;
        hostBridge.Leave();
        await Until(queue, () => host.Room == null && guestEnd != null);
        Check(!hostBridge.IsActive, "Leaving clears LAN command routing and closes the room");
        Check(guestEnd.Reason == "Resign" && guestEnd.Winner == 1 && guestBoard.Winner == PlayerSide.Player1,
            "A host's explicit leave flushes the authoritative resignation before closing TCP");

        guest.Stop();
        host.Create("Host", settings);
        lanMenu.SetShown(true);
        await Until(queue, () => !lanMenu.IsSearching && lanMenu.Rooms.Count == 1);
        Check(lanMenu.Rooms[0].Text.Contains(host.Room.RoomId), "Search results visibly include the room number");
        lanMenu.Rooms[0].Join();
        await Until(queue, () => guest.Room != null && host.IsConnected);
        Check(guest.Room.RoomId == host.Room.RoomId, "Joining a discovered room uses its search row");
        guest.Stop();
        host.Stop();
        lanMenu.SetShown(false);
        menu.Back();
        menu.CreateLanRoom();
        Check(menu.Page == OnlineMenuPage.Lan && lanMenu.HasRoom && lanMenu.CanEditSettings,
            "First-page create goes straight into a host room with settings inside it");
        Check(guest.Room.Settings.FirstMover == RoomNames.FirstMoverRandom,
            "New LAN rooms start with default settings rather than pre-room edits");
        lanMenu.ChooseMode(OnlineMode.CustomRoom);
        guest.Stop();

        bool invalidNickname = false;
        try { LanProtocol.ValidateNickname(" \n "); }
        catch (ArgumentException) { invalidNickname = true; }
        Check(invalidNickname, "Invalid nicknames are rejected at the public boundary");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        bool cancelledSearch = false;
        try { await guest.DiscoverAsync(cancelled.Token); }
        catch (OperationCanceledException) { cancelledSearch = true; }
        Check(cancelledSearch, "Discovery cancellation is observed");
        Console.WriteLine($"{_checks - Failures.Count}/{_checks} LAN checks passed.");
        return Failures.Count;
    }

    private static async Task Until(MainThreadQueue queue, Func<bool> ready)
    {
        var timeout = Stopwatch.StartNew();
        while (!ready())
        {
            queue.Drain();
            if (timeout.Elapsed > TimeSpan.FromSeconds(6))
                throw new TimeoutException("LAN check did not reach its expected state.");
            await Task.Delay(10);
        }
    }

    private static void Check(bool passed, string description)
    {
        if (!passed)
            Failures.Add(description);
        _checks++;
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {description}");
    }

    private sealed class Navigation : INavigator
    {
        private ScreenId _shown = ScreenId.MainMenu;
        public void Show(ScreenId screen) => _shown = screen;
        public bool IsShown(ScreenId screen) => _shown == screen;
    }

    private sealed class Dialogs : IDialogService
    {
        public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback) => callback(ConfirmDialogResult.Yes);
    }

    private sealed class Credentials : ICredentialStore
    {
        public int Reads { get; private set; }
        public bool IsSupported => true;
        public bool TryRead(string key, out string value) { Reads++; value = null; return false; }
        public bool Write(string key, string value) => true;
        public bool Delete(string key) => true;
    }
}
