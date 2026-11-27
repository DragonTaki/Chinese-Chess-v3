// SessionChecks.cs
// Update Date: 2026/11/27
// Version: v1.6
// Headless checks of the client's online flow (Game/Application/Online: OnlineSession and the
// login / online menu / lobby / room presenters) against the running server, without a window:
// every session posts its events to one MainThreadQueue this test drains itself (standing in for
// the frame loop), the login token lives in an in-memory credential store, and navigation and
// dialogs are recorded instead of shown. Uses its own accounts (E2E_USER3/4, default 3@test.com/3,
// 4@test.com/4) so the network checks' leftover game (accounts 1 and 2) cannot interfere.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Game.Application.GameLog;
using Chinese_Chess_v3.Game.Application.GameScreen;
using Chinese_Chess_v3.Game.Application.InfoBoards;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Network;
using Chinese_Chess_v3.Network.Protocol;

using Engine.Localization;
using Engine.Security;
using Engine.Timing;

internal static class SessionChecks
{
    private static readonly string LangFolder = TestPaths.Repository + "/Assets/Lang";

    private static readonly MainThreadQueue Queue = new();

    public static void Run(Action<string, bool, string> check, string user3, string pass3, string user4, string pass4)
    {
        Lang.Load(LangFolder);

        // ----- Login and the remembered login token (account 3) -----
        Console.WriteLine("== Online session: login");
        var storeA = new MemoryCredentialStore();
        var a1 = new Player("A1", storeA);
        a1.Session.EnterMultiplayer();
        check("logged-out multiplayer opens the combined first page with login",
            a1.Menu.Page == OnlineMenuPage.Login && a1.Menu.IsFirstPage && !a1.Menu.IsLoggedIn, "");
        a1.Login.Account = user3;
        a1.Login.Password = pass3;
        a1.Login.Remember = true;
        a1.Login.Submit();
        Pump(() => a1.Session.State == OnlineState.LoggedIn || a1.Session.LastError != null);
        storeA.TryRead(OnlineSession.LoginTokenKey, out string token1);
        check("password login with remember stores a token",
            a1.Session.State == OnlineState.LoggedIn && !string.IsNullOrEmpty(token1) && a1.Navigator.Last == ScreenId.MainMenu && a1.Menu.Page == OnlineMenuPage.GameKinds
            && a1.Session.AccountId != null && storeA.TryRead(OnlineSession.LoginAccountKey, out string acct) && acct == user3,
            $"state {a1.Session.State}, token {Short(token1)}, account id {a1.Session.AccountId}, error {a1.Session.LastError}");

        a1.Session.EnterMultiplayer();
        check("logged-in multiplayer opens selection on the combined first page",
            a1.Menu.Page == OnlineMenuPage.GameKinds && a1.Menu.IsFirstPage && a1.Menu.IsLoggedIn, "");

        // A lost connection outside a room: no automatic retry, 重新連線 offered.
        a1.Network.Disconnect();
        Pump(() => a1.Session.State == OnlineState.ConnectionLost);
        Pump(() => false, 2500);
        check("menu disconnect -> ConnectionLost, no automatic retry",
            a1.Session.State == OnlineState.ConnectionLost && a1.Session.CanReconnect && !a1.Network.IsConnected
            && a1.Session.LastError == OnlineTexts.ConnectionLost,
            $"state {a1.Session.State}, error {a1.Session.LastError}");

        // A new session (a new start of the game) with that token: automatic login, rotated token.
        var a2 = new Player("A2", storeA);
        a2.Session.EnterMultiplayer();
        bool busyAtOnce = a2.Session.State == OnlineState.LoggingIn && a2.Login.IsBusy && a2.Login.StatusSentence == OnlineTexts.Connecting
            && a2.Navigator.Last == ScreenId.MainMenu && a2.Menu.Page == OnlineMenuPage.Login;
        Pump(() => a2.Session.State == OnlineState.LoggedIn || a2.Session.LastError != null);
        storeA.TryRead(OnlineSession.LoginTokenKey, out string token2);
        check("remembered token logs in, rotated token stored",
            busyAtOnce && a2.Session.State == OnlineState.LoggedIn && a2.Navigator.Last == ScreenId.MainMenu && a2.Menu.Page == OnlineMenuPage.GameKinds
            && !string.IsNullOrEmpty(token2) && token2 != token1 && a2.Session.Username == user3,
            $"busy at once {busyAtOnce}, state {a2.Session.State}, token {Short(token2)}, error {a2.Session.LastError}");

        // A second login of the account (same place) replaces the first: it must not come back.
        var storeA3 = new MemoryCredentialStore();
        var a3 = new Player("A3", storeA3);
        a3.Session.Login(user3, pass3, remember: false);
        Pump(() => (a3.Session.State == OnlineState.LoggedIn && a2.Session.State == OnlineState.LoggedOut) || a3.Session.LastError != null, 8000);
        Pump(() => false, 3000);
        check("second login elsewhere -> first ReplacedByNewLogin, no reconnect",
            a3.Session.State == OnlineState.LoggedIn && a2.Session.State == OnlineState.LoggedOut && !a2.Network.IsConnected
            && a2.Dialogs.Messages.Contains(OnlineTexts.ReplacedByNewLogin) && a2.Navigator.Last == ScreenId.MainMenu
            && a2.Session.LastError == OnlineTexts.ReplacedByNewLogin && !storeA3.TryRead(OnlineSession.LoginTokenKey, out _),
            $"A3 {a3.Session.State}, A2 {a2.Session.State} ({a2.Session.LastError}), dialogs {a2.Dialogs.Messages.Count}");

        // The spent first token: InvalidLoginToken, forgotten; reusing it revoked the rotated one too.
        var storeOld = new MemoryCredentialStore();
        storeOld.Write(OnlineSession.LoginTokenKey, token1);
        var a4 = new Player("A4", storeOld);
        a4.Session.EnterOnline();
        Pump(() => a4.Session.State == OnlineState.LoggedOut && !a4.Session.IsBusy);
        check("old token -> InvalidLoginToken, token forgotten",
            a4.Session.LastError == OnlineTexts.LoginFailure(AuthResult.ReasonInvalidLoginToken)
            && !storeOld.TryRead(OnlineSession.LoginTokenKey, out _) && a4.Navigator.Last == ScreenId.MainMenu && a4.Menu.Page == OnlineMenuPage.Login,
            $"error {a4.Session.LastError}");

        var storeNew = new MemoryCredentialStore();
        storeNew.Write(OnlineSession.LoginTokenKey, token2);
        var a5 = new Player("A5", storeNew);
        a5.Session.EnterOnline();
        Pump(() => a5.Session.State == OnlineState.LoggedOut && !a5.Session.IsBusy);
        check("reused old token revoked the rotated one too (server)",
            a5.Session.LastError == OnlineTexts.LoginFailure(AuthResult.ReasonInvalidLoginToken),
            $"error {a5.Session.LastError}");

        a5.Login.Account = user3;
        a5.Login.Password = pass3 + "-wrong";
        a5.Login.Submit();
        Pump(() => a5.Session.LastError != null && !a5.Session.IsBusy);
        string wrong = a5.Login.ErrorSentence;
        a5.Login.Account = "";
        a5.Login.Password = "";
        a5.Login.Submit();
        check("wrong password / empty fields -> reason sentences",
            wrong == "帳號或密碼錯誤" && a5.Login.ErrorSentence == "請輸入帳號與密碼" && a5.Session.State == OnlineState.LoggedOut,
            $"\"{wrong}\" / \"{a5.Login.ErrorSentence}\"");

        // ----- Rooms through the presenters (A3: account 3, password in memory; B: account 4, remembered) -----
        Console.WriteLine("== Online session: rooms");
        var storeB = new MemoryCredentialStore();
        var b = new Player("B", storeB);
        b.Session.Login(user4, pass4, remember: true);
        Pump(() => b.Session.State == OnlineState.LoggedIn || b.Session.LastError != null);
        check("login B (remember)", b.Session.State == OnlineState.LoggedIn && storeB.TryRead(OnlineSession.LoginTokenKey, out _),
            $"state {b.Session.State}, error {b.Session.LastError}");

        // Online menu: only 傳統 / 自訂房間 are wired; the others are listed and do nothing.
        a3.Menu.ChooseKind(GameKind.Flip);
        bool flipIgnored = a3.Menu.Page == OnlineMenuPage.GameKinds;
        a3.Menu.ChooseKind(GameKind.Traditional);
        a3.Menu.ChooseMode(OnlineMode.Ranked);
        bool rankedIgnored = a3.Menu.Page == OnlineMenuPage.Modes;
        a3.Menu.ChooseMode(OnlineMode.CustomRoom);
        check("online menu: all kinds/modes listed, only 傳統 + 自訂房間 wired",
            flipIgnored && rankedIgnored && a3.Menu.Page == OnlineMenuPage.Lobby && a3.Lobby.IsActive
            && a3.Menu.GameKinds().Count == 5 && a3.Menu.Modes().Count == 4,
            $"page {a3.Menu.Page}");

        a3.Menu.Back();
        bool backToModes = a3.Menu.Page == OnlineMenuPage.Modes;
        a3.Menu.Back();
        check("deeper online pages return to the combined selection page",
            backToModes && a3.Menu.IsFirstPage && a3.Menu.IsLoggedIn && !a3.Lobby.IsActive, "");
        a3.Menu.ChooseKind(GameKind.Traditional);
        a3.Menu.ChooseMode(OnlineMode.CustomRoom);

        // Server error as a sentence; a bad room number checked locally.
        a3.Lobby.Join("999999");
        Pump(() => a3.Lobby.ErrorSentence != null);
        string notFound = a3.Lobby.ErrorSentence;
        a3.Lobby.RoomNumber = "12a";
        a3.Lobby.JoinByNumber();
        check("server error / bad room number -> sentences",
            notFound == "找不到這個房間" && a3.Lobby.ErrorSentence == OnlineTexts.InvalidRoomNumber,
            $"\"{notFound}\" / \"{a3.Lobby.ErrorSentence}\"");

        b.Menu.ChooseKind(GameKind.Traditional);
        b.Menu.ChooseMode(OnlineMode.CustomRoom);

        a3.Lobby.FirstMover = OnlineFirstMover.Host;
        a3.Lobby.RoomRules.TotalTimeMinutes = 10;
        a3.Lobby.RoomRules.StepTimerEnabled = false;
        a3.Lobby.Create();
        Pump(() => a3.Session.State == OnlineState.InRoom);
        RoomStateDto room = a3.Session.Room;
        check("create room via lobby -> InRoom, seat host + me",
            a3.Session.State == OnlineState.InRoom && room != null && a3.Navigator.Last == ScreenId.Room
            && a3.Room.Seats.Count == 2 && a3.Room.Seats[0].IsMe && a3.Room.Seats[0].IsHost && a3.Room.Seats[1].IsEmpty
            && a3.Room.SettingsSummary.Count > 0,
            room == null ? $"error {a3.Session.LastError}" : $"room {room.RoomId}: {string.Join(" / ", a3.Room.SettingsSummary)}");
        if (room == null)
            return;

        // The lobby refreshes itself every 5 s while shown.
        int listsBefore = b.RoomLists;
        Pump(() => b.RoomLists >= listsBefore + 2, 12000);
        check("lobby auto-refresh (every 5 s) lists the room",
            b.RoomLists >= listsBefore + 2 && b.Lobby.Rooms.Any(r => r.RoomId == room.RoomId && r.CanJoin),
            $"{b.RoomLists - listsBefore} lists, rows {string.Join(" | ", b.Lobby.Rooms.Select(r => r.Text))}");

        b.Lobby.RoomNumber = room.RoomId;
        b.Lobby.JoinByNumber();
        Pump(() => b.Session.State == OnlineState.InRoom && a3.Room.Seats.All(s => !s.IsEmpty));
        b.Menu.SetShown(false);
        a3.Menu.SetShown(false);
        check("join by room number -> both see 2 seats",
            b.Session.State == OnlineState.InRoom && b.Navigator.Last == ScreenId.Room && b.Room.Seats.Count(s => !s.IsEmpty) == 2
            && a3.Room.Seats.Count(s => !s.IsEmpty) == 2 && b.Room.Seats[1].IsMe,
            string.Join(" | ", a3.Room.Seats.Select(s => s.Text)));

        // Kill B's connection in the waiting room: back within the 5 s seat grace, seat away -> back.
        storeB.TryRead(OnlineSession.LoginTokenKey, out string tokenBBefore);
        var killed = Stopwatch.StartNew();
        b.Network.Disconnect();
        Pump(() => b.Session.State == OnlineState.Reconnecting);
        bool sawReconnecting = b.Session.State == OnlineState.Reconnecting && b.Room.StatusSentence == OnlineTexts.Reconnecting;
        Pump(() => b.Session.State == OnlineState.InRoom, 8000);
        double back = killed.Elapsed.TotalSeconds;
        Pump(() => a3.Session.Room?.Seats?.All(s => s != null && !s.Away) == true);
        storeB.TryRead(OnlineSession.LoginTokenKey, out string tokenBAfter);
        check("waiting-room disconnect -> reconnect < 5 s, RoomState restored",
            sawReconnecting && b.Session.State == OnlineState.InRoom && back < 5 && b.Session.Room?.RoomId == room.RoomId
            && b.Session.MySeat != null && tokenBAfter != tokenBBefore,
            $"back after {back:F1} s, token rotated {tokenBAfter != tokenBBefore}");
        check("other side saw seat away -> back",
            a3.SawAway && a3.Session.Room.Seats.All(s => s != null && !s.Away),
            string.Join(" | ", a3.Room.Seats.Select(s => s.Text)));

        // Ready through the room presenters: the game starts.
        a3.Room.ToggleReady();
        b.Room.ToggleReady();
        Pump(() => a3.Session.State == OnlineState.InGame && b.Session.State == OnlineState.InGame);
        check("ready via presenters -> both InGame",
            a3.Session.State == OnlineState.InGame && b.Session.State == OnlineState.InGame && a3.Session.Game != null
            && a3.Room.StatusSentence == OnlineTexts.GameInProgress,
            $"A3 {a3.Session.State}, B {b.Session.State}");

        check("StartGame starts remote boards with seats and names",
            a3.Board.IsRemote && b.Board.IsRemote && a3.Board.LocalSide == PlayerSide.Player1
            && b.Board.LocalSide == PlayerSide.Player2 && a3.Navigator.Last == ScreenId.Game
            && b.Navigator.Last == ScreenId.Game && a3.Board.NameOf(PlayerSide.Player1) == a3.Session.Game.Players[0].Name
            && b.Board.NameOf(PlayerSide.Player2) == b.Session.Game.Players[1].Name, "");
        a3.Board.HandleClick(0, 6);
        a3.Board.HandleClick(0, 5);
        bool lockedBeforeReply = a3.Board.IsInputLocked;
        Pump(() => a3.Board.Moves.Count == 1 && b.Board.Moves.Count == 1);
        check("board intent locks before send and authoritative update unlocks both boards",
            lockedBeforeReply && !a3.Board.IsInputLocked && !b.Board.IsInputLocked
            && b.Updates.LastOrDefault()?.Position != null
            && OnlinePosition.Matches(a3.Board, b.Updates.Last().Position), "");
        a3.Board.IsInputLocked = true;
        a3.Session.SendMove(2, 6, 2, 5);
        Pump(() => !a3.Board.IsInputLocked);
        check("rejected move unlocks and logs without changing the board",
            !a3.Board.IsInputLocked && a3.Board.Moves.Count == 1
            && a3.Log.Lines.Contains(OnlineTexts.MoveRejected), "");
        int linesBefore = a3.Log.Lines.Count;
        a3.Controls.UndoRound();
        a3.Controls.Restart();
        a3.Controls.SaveGame();
        a3.Controls.LoadGame();
        check("remote undo restart save load only log unavailable",
            a3.Log.Lines.Skip(linesBefore).Count(line => line == OnlineTexts.Unavailable) == 4
            && !a3.Controls.IsSavedGameListOpen && a3.Board.Moves.Count == 1, "");
        int syncsBefore = b.ClockSyncs;
        Pump(() => b.ClockSyncs > syncsBefore, 5000);
        check("TimerSync reaches remote clocks", b.ClockSyncs > syncsBefore && b.LastClocks?.Sides?.Count == 2
            && b.Board.CurrentTurn == (PlayerSide)(b.LastClocks.ToMove + 1)
            && Math.Abs(b.Board.Player1.Timer.CurrentTotalTime.TotalSeconds - b.LastClocks.Sides[0].UsedMs / 1000.0) < 0.1, "");

        b.Session.SendMove(0, 3, 0, 4);
        Pump(() => a3.Updates.LastOrDefault()?.Ply == 2);
        a3.Session.SendMove(2, 6, 2, 5);
        Pump(() => b.Updates.LastOrDefault()?.Ply == 3);

        // Kill A3's connection during the game: password reconnect, resumed StartGame.
        string gameId = a3.Session.Game?.GameId;
        a3.Starts.Clear();
        b.SawGameAway = false;
        killed.Restart();
        a3.Network.Disconnect();
        Pump(() => a3.Session.State == OnlineState.Reconnecting);
        Pump(() => a3.Session.State == OnlineState.InGame, 16000);
        StartGameDto resumed = a3.Starts.LastOrDefault();
        check("in-game disconnect -> reconnect, resumed StartGame",
            a3.Session.State == OnlineState.InGame && resumed != null && resumed.Resumed && resumed.GameId == gameId,
            $"back after {killed.Elapsed.TotalSeconds:F1} s, resumed {resumed?.Resumed}, ply {resumed?.Ply}");

        check("away clocks reach the info board and clear after reconnect", b.SawGameAway
            && !b.Info.IsAway(PlayerSide.Player1), "");
        b.Board.HandleClick(2, 3);
        b.Board.HandleClick(2, 4);
        Pump(() => a3.Updates.LastOrDefault()?.Ply == 4 && !a3.Bridge.History.IsSynchronizing);
        check("new move after resume uses server ply rather than rebuilt move count",
            a3.Bridge.IsActive && !a3.Board.IsGameOver && a3.Board.Moves.Count == 1
            && a3.Updates.LastOrDefault()?.Position != null
            && OnlinePosition.Matches(a3.Board, a3.Updates.Last().Position), "");

        check("resumed history contains every server move followed by the new move",
            resumed?.Moves?.Count == 3 && a3.Bridge.History.Moves.Count == 4
            && a3.Bridge.History.Moves.Keys.SequenceEqual(new[] { 1, 2, 3, 4 })
            && resumed.Moves.Select(move => move.Notation).SequenceEqual(a3.Bridge.History.Moves.Values.Take(3).Select(move => move.Notation))
            && a3.Log.RemoteMoves.Keys.SequenceEqual(new[] { 1, 2, 3, 4 })
            && a3.Log.RemoteMoves.Values.SelectMany(lines => lines)
                .SequenceEqual(a3.Log.Lines.Where(line => a3.Log.RemoteMoves.Values.Any(lines => lines.Contains(line)))), "");

        // Logout during the game: resigns it, token revoked, remembered login forgotten.
        storeB.TryRead(OnlineSession.LoginTokenKey, out string tokenBLast);
        b.Menu.Logout();
        Pump(() => a3.Session.LastGameEnd != null && a3.Session.State == OnlineState.InRoom);
        check("logout in a game -> resigned, B logged out, token forgotten",
            b.Session.State == OnlineState.LoggedOut && b.Navigator.Last == ScreenId.MainMenu && b.Menu.Page == OnlineMenuPage.Login && !b.Lobby.IsActive && !storeB.TryRead(OnlineSession.LoginTokenKey, out _)
            && a3.Session.LastGameEnd?.Reason == "Resign" && a3.Session.State == OnlineState.InRoom && a3.Dialogs.Messages.Count == 0,
            $"A3 {a3.Session.State}, result \"{a3.Session.LastGameEndSentence}\"");

        check("resign ends the remote board with the server sentence",
            a3.Board.IsGameOver && a3.Bridge.EndSentence == a3.Session.LastGameEndSentence, "");
        a3.Controls.Restart();
        check("finished remote restart returns to room", a3.Navigator.Last == ScreenId.Room, "");

        Pump(() => !b.Network.IsConnected, 4000);
        var storeRevoked = new MemoryCredentialStore();
        storeRevoked.Write(OnlineSession.LoginTokenKey, tokenBLast);
        var b2 = new Player("B2", storeRevoked);
        b2.Session.EnterOnline();
        Pump(() => b2.Session.State == OnlineState.LoggedOut && !b2.Session.IsBusy);
        check("token login after logout fails (revoked)",
            b2.Session.LastError == OnlineTexts.LoginFailure(AuthResult.ReasonInvalidLoginToken),
            $"error {b2.Session.LastError}");

        a3.Room.Leave();
        Pump(() => a3.Session.State == OnlineState.LoggedIn);
        check("leave room -> lobby", a3.Session.State == OnlineState.LoggedIn && a3.Session.Room == null && a3.Navigator.Last == ScreenId.MainMenu && a3.Menu.Page == OnlineMenuPage.Lobby && a3.Lobby.IsActive, "");
        b2.Session.Login(user4, pass4, remember: false);
        Pump(() => b2.Session.State == OnlineState.LoggedIn);
        a3.Lobby.Create();
        Pump(() => a3.Session.State == OnlineState.InRoom);
        b2.Session.JoinRoom(a3.Session.Room.RoomId);
        Pump(() => b2.Session.State == OnlineState.InRoom && a3.Room.Seats.All(seat => !seat.IsEmpty));
        a3.Session.SetReady(true);
        b2.Session.SetReady(true);
        Pump(() => a3.Session.State == OnlineState.InGame && b2.Session.State == OnlineState.InGame);
        b2.Controls.ResignSideToMove();
        Pump(() => a3.Board.IsGameOver && b2.Board.IsGameOver);
        check("bridge resigns its local seat even when opponent is to move",
            a3.Session.LastGameEnd?.Winner == 1 && a3.Session.LastGameEnd?.Reason == "Resign"
            && b2.Board.IsGameOver, "");
        a3.Controls.Restart();
        Pump(() => a3.Session.Room?.State == "Waiting" && b2.Session.Room?.State == "Waiting");
        a3.Session.SetReady(true);
        b2.Session.SetReady(true);
        Pump(() => a3.Session.State == OnlineState.InGame && b2.Session.State == OnlineState.InGame);
        a3.Bridge.History.Start(new StartGameDto
        {
            Resumed = true, Ply = 24,
            Moves = Enumerable.Range(1, 24).Select(ply => new MoveEntryDto { Notation = "leave move " + ply }).ToList(),
        });
        bool replayPendingAtLeave = a3.Bridge.History.IsSynchronizing;
        int confirmations = a3.Dialogs.Confirmations.Count;
        a3.Controls.ReturnToMain();
        Pump(() => b2.Board.IsGameOver);
        check("leave untouched online game confirms resignation and returns to mode menu",
            a3.Dialogs.Confirmations.Count == confirmations + 1
            && a3.Dialogs.Confirmations.Last() == OnlineTexts.ConfirmLeaveDuringGame
            && b2.Session.LastGameEnd?.Reason == "Resign" && !a3.Bridge.IsActive
            && a3.Navigator.Last == ScreenId.MainMenu && a3.Menu.Page == OnlineMenuPage.Modes
            && a3.Session.Room == null, "");
        check("leaving the bridge cancels its queued resume history",
            replayPendingAtLeave && !a3.Bridge.History.IsSynchronizing && a3.Bridge.History.Moves.Count == 0, "");
        a3.Bridge.History.Start(new StartGameDto
        {
            Resumed = true, Ply = 1, Moves = new List<MoveEntryDto> { new() { Notation = "disposed move" } },
        });
        a3.Bridge.Dispose();
        Queue.Drain();
        check("disposing the bridge invalidates pending history callbacks",
            !a3.Bridge.History.IsSynchronizing && a3.Bridge.History.Moves.Count == 0, "");
        b2.Session.Logout();
        a3.Session.Logout();
        Pump(() => !a3.Network.IsConnected, 4000);
    }

    internal static void CheckHistoryBatches(Action<string, bool, string> check)
    {
        Lang.Load(LangFolder);
        var queue = new MainThreadQueue();
        var history = new RemoteHistory(queue);
        var log = new RecordingLog();
        var composer = new GameLogComposer(new GameManager());
        composer.SetLog(log);
        history.MoveAdded += composer.WriteRemoteMove;
        history.MoveRebuilt += composer.WriteRemoteMove;
        var moves = Enumerable.Range(1, 24).Select(ply => new MoveEntryDto
        {
            From = new[] { 0, 6 }, To = new[] { 0, 5 }, Notation = "server move " + ply, Ms = ply * 10,
        }).ToList();
        var start = new StartGameDto { Resumed = true, Ply = moves.Count, Moves = moves };
        history.Start(start);
        queue.Drain();
        bool bounded = history.IsSynchronizing && history.Moves.Count == 8;
        history.Apply(new GameUpdateDto
        {
            Ply = 25, From = new[] { 2, 6 }, To = new[] { 2, 5 },
            Record = new MoveRecordDto { Notation = "server live" },
        }, new MoveRecord(null, 2, 6, 2, 5, null, notation: "local live"));
        bool liveAtOnce = history.Moves.ContainsKey(25) && history.IsSynchronizing;
        queue.Drain();
        queue.Drain();
        check("bounded resume batches retain a concurrent live move in server order",
            bounded && liveAtOnce && !history.IsSynchronizing && history.Moves.Count == 25
            && history.Moves.Keys.SequenceEqual(Enumerable.Range(1, 25))
            && history.Moves[25].Notation == "server live" && history.Moves[1].Ms == 10
            && log.RemoteMoves.Keys.SequenceEqual(Enumerable.Range(1, 25))
            && log.Lines.SequenceEqual(log.RemoteMoves.Values.SelectMany(lines => lines)), "");
        history.Apply(new GameUpdateDto
        {
            Ply = 25, Record = new MoveRecordDto { Notation = "duplicate" },
        }, new MoveRecord(null, 0, 0, 0, 0, null));
        history.Apply(new GameUpdateDto { Ply = 26 },
            new MoveRecord(null, 0, 0, 0, 0, null, notation: "local fallback"));
        check("remote history ignores duplicate ply and retains local notation when omitted",
            history.Moves.Count == 26 && history.Moves[25].Notation == "server live"
            && history.Moves[26].Notation == "local fallback", "");
        log.Reset();
        var opening = new[] { "h2e2", "h7e7", "e2e6", "d9e8", "h0g2", "h9g7", "b2e2", "b9c7", "e6e4" }
            .Select((iccs, index) =>
            {
                var move = IccsMove.Parse(iccs);
                return new MoveEntryDto
                {
                    From = new[] { move.FromX, move.FromY },
                    To = new[] { move.ToX, move.ToY },
                    Notation = index == 2 ? null : "server opening " + (index + 1),
                };
            }).ToList();
        var traditional = start with { Kind = RoomNames.KindTraditional, Ply = opening.Count, Moves = opening };
        history.Start(traditional);
        queue.Drain();
        check("traditional resume uses server notation and reconstructs a checking move without notation",
            log.RemoteMoves[1][0] == GameTexts.RemoteMoveLine(1, "server opening 1")
            && log.RemoteMoves[3][0] == GameTexts.RemoteMoveLine(3, "炮五進四")
            && log.RemoteMoves[3].Skip(1).FirstOrDefault()?.Contains("將軍") == true, "");

        history.Apply(new GameUpdateDto { Ply = 10 },
            new MoveRecord(null, 0, 0, 0, 0, null, notation: "live after opening"));
        queue.Drain();
        check("rebuilt tactical lines stay with their ply before a later live move",
            log.RemoteMoves.Keys.SequenceEqual(Enumerable.Range(1, 10))
            && log.Lines.SequenceEqual(log.RemoteMoves.Values.SelectMany(lines => lines)), "");

        log.Reset();
        history.Start(traditional);
        queue.Drain();
        var shadowField = typeof(RemoteHistory).GetField("_shadow",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        bool hadShadow = shadowField?.GetValue(history) is GameManager;
        int lineCount = log.Lines.Count;
        history.Cancel();
        queue.Drain();
        check("cancelled resume releases the shadow and leaves the displayed prefix unchanged",
            hadShadow && shadowField.GetValue(history) == null && !history.IsSynchronizing
            && history.Moves.Count == 8 && log.Lines.Count == lineCount, "");

        log.Reset();
        var inconsistent = opening.Take(3)
            .Concat(new[] { moves[3], opening[3] with { Notation = null }, opening[4] }).ToList();
        history.Start(traditional with { Ply = inconsistent.Count, Moves = inconsistent });
        queue.Drain();
        check("an illegal move leaves earlier tactics and disables replay for the remaining plies",
            log.RemoteMoves[3].Count > 1
            && log.RemoteMoves[4].SequenceEqual(new[] { GameTexts.RemoteMoveLine(4, moves[3].Notation) })
            && !log.RemoteMoves.ContainsKey(5)
            && log.RemoteMoves[6].SequenceEqual(new[] { GameTexts.RemoteMoveLine(6, opening[4].Notation) })
            && !history.IsSynchronizing, "");

        log.Reset();
        history.Start(traditional with { Kind = nameof(GameKind.OpenHalf) });
        queue.Drain();
        queue.Drain();
        check("non-traditional resume keeps only the supplied notation",
            !log.RemoteMoves.ContainsKey(3) && log.RemoteMoves.Count == opening.Count - 1
            && log.Lines.SequenceEqual(opening.Select((move, index) => (move, index))
                .Where(entry => entry.move.Notation != null)
                .Select(entry => GameTexts.RemoteMoveLine(entry.index + 1, entry.move.Notation))), "");
        history.Start(start);
        history.Start(new StartGameDto());
        queue.Drain();
        check("new game invalidates previously queued history batches", history.Moves.Count == 0, "");
        history.Start(new StartGameDto { Resumed = true, Ply = 0, Moves = moves });
        queue.Drain();
        check("zero-ply resumed game has no replay", !history.IsSynchronizing && history.Moves.Count == 0, "");
        history.Start(new StartGameDto { Resumed = true, Ply = 24 });
        queue.Drain();
        check("resumed game without moves has no replay", !history.IsSynchronizing && history.Moves.Count == 0, "");
    }

    /// <summary>Drains the shared queue (the "frame loop") until <paramref name="until"/> holds or <paramref name="ms"/> pass.</summary>
    private static void Pump(Func<bool> until, int ms = 6000)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            Queue.Drain();
            if (until())
                return;
            Thread.Sleep(10);
        }
        Queue.Drain();
    }

    private static string Short(string token) => string.IsNullOrEmpty(token) ? "none" : token[..Math.Min(8, token.Length)] + "…";

    /// <summary>One game instance's online stack: connection, session, presenters, recorded screens and dialogs.</summary>
    private sealed class Player
    {
        public readonly NetworkManager Network;
        public readonly OnlineChannel Channel;
        public readonly OnlineSession Session;
        public readonly RecordingNavigator Navigator = new();
        public readonly RecordingDialogs Dialogs = new();
        public readonly LoginPresenter Login;
        public readonly LobbyPresenter Lobby;
        public readonly OnlineMenuPresenter Menu;
        public readonly RoomPresenter Room;
        public readonly List<StartGameDto> Starts = new();
        public readonly GameManager Board = new();
        public readonly InfoBoardViewModel Info;
        public readonly OnlineGameBridge Bridge;
        public readonly GameScreenPresenter Controls;
        public readonly RecordingLog Log = new();
        public readonly List<GameUpdateDto> Updates = new();
        public int ClockSyncs;
        public ClocksDto LastClocks;
        public bool SawGameAway;
        public int RoomLists;
        public bool SawAway;

        public Player(string name, ICredentialStore store)
        {
            Network = new NetworkManager(ServerEndpoint.CreateTransport());
            Channel = new OnlineChannel(Network);
            Session = new OnlineSession(Channel, Queue, store, Navigator, Dialogs);
            var gameSession = new GameSession(() => Board, Navigator);
            var composer = new GameLogComposer(Board);
            composer.SetLog(Log);
            gameSession.GameReset += Log.Reset;
            Info = new InfoBoardViewModel(Board);
            Bridge = new OnlineGameBridge(Session, gameSession, composer, Navigator, Info, Queue);
            Controls = new GameScreenPresenter(gameSession, Dialogs, Navigator, new PlayerNameSettings(), composer, online: Bridge);
            Session.GameUpdated += update => Updates.Add(update);
            Session.TimerSynced += clocks =>
            {
                ClockSyncs++;
                LastClocks = clocks;
                SawGameAway |= Info.IsAway(PlayerSide.Player1) || Info.IsAway(PlayerSide.Player2);
            };
            Login = new LoginPresenter(Session);
            Lobby = new LobbyPresenter(Session, Queue);
            Menu = new OnlineMenuPresenter(Session, Lobby);
            Room = new RoomPresenter(Session, Dialogs);
            // Stand in for the main menu consuming session requests and submenu lifecycle.
            Session.PanelRequested += () =>
            {
                if (Session.TakePanelPage() is OnlineMenuPage page)
                    Menu.OpenPage(page);
                Menu.SetShown(true);
            };
            Session.PanelClosed += () => Menu.SetShown(false);
            Navigator.Shown += screen =>
            {
                if (screen != ScreenId.MainMenu)
                    Menu.SetShown(false);
            };

            bool verbose = Environment.GetEnvironmentVariable("E2E_VERBOSE") == "1";
            Session.StateChanged += () =>
            {
                if (verbose)
                    Console.WriteLine($"    [{name}] state {Session.State}");
            };
            Session.ErrorRaised += e =>
            {
                if (verbose)
                    Console.WriteLine($"    [{name}] error {e}");
            };
            Session.RoomListChanged += _ => RoomLists++;
            Session.GameStarted += s => Starts.Add(s);
            Session.RoomChanged += r =>
            {
                if (r?.Seats != null && r.Seats.Any(s => s != null && s.Away))
                    SawAway = true;
                if (verbose && r != null)
                    Console.WriteLine($"    [{name}] room {r.RoomId} {r.State}: {string.Join(", ", r.Seats.Select(s => s == null ? "-" : $"{s.Name}{(s.Ready ? " ready" : "")}{(s.Away ? " away" : "")}"))}");
            };
        }
    }

    private sealed class RecordingNavigator : INavigator
    {
        public ScreenId? Last { get; private set; }

        public event Action<ScreenId> Shown;

        public void Show(ScreenId screen)
        {
            Last = screen;
            Shown?.Invoke(screen);
        }

        public bool IsShown(ScreenId screen) => Last == screen;
    }

    private sealed class RecordingDialogs : IDialogService
    {
        public readonly List<string> Messages = new();
        public readonly List<string> Confirmations = new();

        // Answers Yes / Ok at once (the leave-during-game question).
        public void ShowConfirm(string message, ConfirmDialogType type, Action<ConfirmDialogResult> callback)
        {
            if (type == ConfirmDialogType.YesNo)
                Confirmations.Add(message);
            if (type != ConfirmDialogType.YesNo)
                Messages.Add(message);
            callback?.Invoke(type == ConfirmDialogType.YesNo ? ConfirmDialogResult.Yes : ConfirmDialogResult.Ok);
        }
    }

    private sealed class RecordingLog : IRemoteHistoryLog
    {
        public readonly List<string> Lines = new();
        public void AddMessage(string message) => Lines.Add(message);
        public readonly SortedDictionary<int, IReadOnlyList<string>> RemoteMoves = new();
        public void AddRemoteMove(int ply, string message) => AddRemoteMove(ply, new[] { message });

        public void AddRemoteMove(int ply, IReadOnlyList<string> messages)
        {
            if (messages.Count == 0 || !RemoteMoves.TryAdd(ply, messages))
                return;
            var next = RemoteMoves.FirstOrDefault(entry => entry.Key > ply).Value;
            int index = next == null ? Lines.Count : Lines.IndexOf(next[0]);
            Lines.InsertRange(index, messages);
        }
        public void Reset()
        {
            Lines.Clear();
            RemoteMoves.Clear();
        }
    }

    private sealed class MemoryCredentialStore : ICredentialStore
    {
        private readonly Dictionary<string, string> _values = new();

        public bool IsSupported => true;

        public bool TryRead(string key, out string value) => _values.TryGetValue(key, out value);

        public bool Write(string key, string value)
        {
            _values[key] = value;
            return true;
        }

        public bool Delete(string key)
        {
            _values.Remove(key);
            return true;
        }
    }
}
