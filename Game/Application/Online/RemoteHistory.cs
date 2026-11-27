/* ----- ----- ----- ----- */
// RemoteHistory.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/13
// Update Date: 2026/11/27
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

using Chinese_Chess_v3.Game.Application.GameLog;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Network.Protocol;

using Engine.Timing;

namespace Chinese_Chess_v3.Game.Application.Online
{
    /// <summary>Server-ordered records independent of the current board and its undo history.</summary>
    public sealed class RemoteHistory
    {
        private const int BatchSize = 8;
        private readonly IMainThreadQueue _queue;
        private readonly SortedDictionary<int, MoveEntryDto> _moves = new();
        private readonly IReadOnlyDictionary<int, MoveEntryDto> _movesView;
        private int _generation;
        private GameManager _shadow;

        public RemoteHistory(IMainThreadQueue queue)
        {
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _movesView = new ReadOnlyDictionary<int, MoveEntryDto>(_moves);
        }

        /// <summary>Records keyed by server ply, including live moves received during synchronization.</summary>
        public IReadOnlyDictionary<int, MoveEntryDto> Moves => _movesView;

        /// <summary>Whether another history batch is pending.</summary>
        public bool IsSynchronizing { get; private set; }

        /// <summary>A newly inserted record's server ply and finished log sentence.</summary>
        public event Action<int, string> MoveAdded;

        /// <summary>A rebuilt ply's move sentence followed by its tactical lines.</summary>
        public event Action<int, IReadOnlyList<string>> MoveRebuilt;

        /// <summary>Invalidates queued batches without changing the history already displayed.</summary>
        public void Cancel()
        {
            _generation++;
            _shadow = null;
            IsSynchronizing = false;
        }

        /// <summary>Clears the previous game's records and starts bounded batches for a resumed game.</summary>
        public void Start(StartGameDto start)
        {
            ArgumentNullException.ThrowIfNull(start);
            Cancel();
            _moves.Clear();
            int count = Math.Min(start.Ply ?? start.Moves?.Count ?? 0, start.Moves?.Count ?? 0);
            if (!start.Resumed || count <= 0)
                return;
            IsSynchronizing = true;
            int generation = _generation;
            int index = 0;
            void Batch()
            {
                if (generation != _generation)
                    return;
                // Only Traditional games can be reconstructed from the standard opening.
                if (index == 0 && start.Kind == RoomNames.KindTraditional)
                    _shadow = CreateShadow(start);
                int end = Math.Min(index + BatchSize, count);
                while (index < end)
                {
                    int ply = ++index;
                    var move = start.Moves[ply - 1];
                    var lines = _shadow == null ? null : RebuildMove(ply, move);
                    Add(ply, move, lines);
                    if (generation != _generation)
                        return;
                }
                IsSynchronizing = index < count;
                if (IsSynchronizing)
                    _queue.Post(Batch);
                else
                    _shadow = null;
            }

            _queue.Post(Batch);
        }

        /// <summary>Inserts an authoritative live move immediately, using local notation only when omitted.</summary>
        public void Apply(GameUpdateDto update, MoveRecord local)
        {
            ArgumentNullException.ThrowIfNull(update);
            ArgumentNullException.ThrowIfNull(local);
            Add(update.Ply, new MoveEntryDto
            {
                From = update.From,
                To = update.To,
                Notation = string.IsNullOrEmpty(update.Record?.Notation) ? local.Notation : update.Record.Notation,
            });
        }

        private static GameManager CreateShadow(StartGameDto start)
        {
            return CoreLogBridge.WithoutForwarding(() =>
            {
                var rules = OnlineRoomSettings.RulesFrom(start);
                var shadow = new GameManager(rules);
                shadow.StartRemote(XiangqiFen.Parse(XiangqiFen.StartPosition).Pieces, rules,
                    PlayerSide.Player1, PlayerSide.Player1, Array.Empty<string>());
                return shadow;
            });
        }

        private IReadOnlyList<string> RebuildMove(int ply, MoveEntryDto move)
        {
            var shadow = _shadow;
            var lines = new List<string>();
            void OnLogged(GameLogEvent entry)
            {
                string line = entry switch
                {
                    GameLogEvent.MovePlayed when !string.IsNullOrEmpty(move.Notation) =>
                        GameTexts.RemoteMoveLine(ply, move.Notation),
                    GameLogEvent.MovePlayed or GameLogEvent.TacticDetected => GameLogComposer.Compose(entry),
                    _ => null,
                };
                if (line != null)
                    lines.Add(line);
            }

            shadow.Logged += OnLogged;
            try
            {
                if (move?.From is { Length: 2 } from && move.To is { Length: 2 } to &&
                    CoreLogBridge.WithoutForwarding(() => shadow.ApplyRemoteMove(from[0], from[1], to[0], to[1])))
                    return lines;
            }
            catch (Exception)
            {
                // Discard any partial output from a failed move.
            }
            finally
            {
                shadow.Logged -= OnLogged;
            }

            _shadow = null;
            return null;
        }

        private void Add(int ply, MoveEntryDto move, IReadOnlyList<string> lines = null)
        {
            if (move == null || !_moves.TryAdd(ply, move))
                return;
            if (lines != null)
                MoveRebuilt?.Invoke(ply, lines);
            else
                MoveAdded?.Invoke(ply, string.IsNullOrEmpty(move.Notation) ? null : GameTexts.RemoteMoveLine(ply, move.Notation));
        }
    }
}
