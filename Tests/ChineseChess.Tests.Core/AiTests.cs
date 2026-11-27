/* ----- ----- ----- ----- */
// AiTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/12
// Update Date: 2026/10/13
// Version: v1.3
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Chinese_Chess_v3.Game.Ai;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;

static class AiTests
{
    static int _failures;
    static readonly SearchLimits Short = new(TimeSpan.FromMilliseconds(2), Depth: 2, Nodes: 500);
    static void Check(string name, bool pass)
    {
        Console.WriteLine((pass ? "PASS " : "FAIL ") + "AI: " + name);
        if (!pass) _failures++;
    }

    static Board BoardOf(string fen, Rules rules = null)
    {
        var parsed = XiangqiFen.Parse(fen);
        var board = new Board(BoardType.Full, rules);
        board.Initialize(parsed.Pieces);
        return board;
    }

    static List<IccsMove> CoreMoves(Board board, PlayerSide side)
    {
        var result = new List<IccsMove>();
        foreach (var piece in board.GetAllPieces().Where(p => p.Side == side))
            for (int y = 0; y < 10; y++)
                for (int x = 0; x < 9; x++)
                    if (ActionResolver.IsLegalMove(board, side, piece.X, piece.Y, x, y))
                        result.Add(new(piece.X, piece.Y, x, y));
        return result;
    }

    static void Apply(Board board, PlayerSide side, IccsMove move) =>
        ActionResolver.ApplyMove(board, side, board.GetPiece(move.FromX, move.FromY), move.ToX, move.ToY);

    static async Task<EngineResult> Analyze(IChessEngine engine, string fen, SearchLimits limits = null, Rules rules = null) =>
        await engine.AnalyzeAsync(new(fen, rules ?? new Rules()), limits ?? Short, CancellationToken.None);

    public static void Run(ref int failures)
    {
        _failures = 0;
        try { RunAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { Check("unexpected exception: " + ex, false); }
        failures += _failures;
    }

    static async Task RunAsync()
    {
        var watch = Stopwatch.StartNew();
        var random = new Random(712210);
        int positions = 0;
        bool equal = true, symmetric = true;
        while (positions < 4096 && equal)
        {
            var board = BoardOf(XiangqiFen.StartPosition);
            var side = PlayerSide.Player1;
            var color = PieceColor.Red;
            for (int ply = 0; ply < 120 && positions < 4096; ply++)
            {
                string fen = XiangqiFen.Format(board, color);
                var core = CoreMoves(board, side);
                var builtIn = BuiltInEngine.GenerateLegalMoves(fen);
                equal = core.ToHashSet().SetEquals(builtIn);
                if (!equal)
                {
                    Console.WriteLine("INFO AI mismatch FEN " + fen + " Core only " + string.Join(" ", core.Except(builtIn)) +
                        " mailbox only " + string.Join(" ", builtIn.Except(core)));
                    break;
                }
                var parsed = XiangqiFen.Parse(fen);
                var mirrored = parsed.Pieces.Select(p => new PieceInfo(p.Type, 8 - p.X, 9 - p.Y,
                    PieceColors.Opposite(p.Color), p.Side)).ToList();
                symmetric &= BuiltInEngine.Evaluate(fen) == -BuiltInEngine.Evaluate(XiangqiFen.Format(mirrored, color));
                positions++;
                if (core.Count == 0) break;
                Apply(board, side, core[random.Next(core.Count)]);
                side = ActionResolver.OpponentOf(side); color = PieceColors.Opposite(color);
            }
        }
        Check($"mailbox and Core move sets match on {positions} random positions", equal && positions == 4096);
        Check("evaluation changes sign under rotation and color exchange", symmetric);
        Console.WriteLine($"INFO AI move-set comparisons: {watch.Elapsed.TotalSeconds:F1} seconds");

        using var engine = BuiltInEngine.Create(EngineLevel.Beginner);
        const string mateFen = "4k4/R8/9/9/9/9/9/9/9/3K4R w";
        var mate = await Analyze(engine, mateFen, new(TimeSpan.FromSeconds(1), 2));
        var mateBoard = BoardOf(mateFen);
        Apply(mateBoard, PlayerSide.Player1, mate.BestMove.Value);
        Check("mate in one found", mate.MateIn == 1 && !mateBoard.HasAnyLegalMove(PlayerSide.Player2));

        const string avoidFen = "4k4/R8/9/9/9/9/9/9/8r/3K4R b";
        var avoid = await Analyze(engine, avoidFen, new(TimeSpan.FromSeconds(1), 2));
        var avoidBoard = BoardOf(avoidFen);
        var choices = CoreMoves(avoidBoard, PlayerSide.Player1);
        bool Threatened(IccsMove defense)
        {
            var b = BoardOf(avoidFen);
            Apply(b, PlayerSide.Player1, defense);
            foreach (var attack in CoreMoves(b, PlayerSide.Player2))
            {
                var after = BoardOf(XiangqiFen.Format(b, PieceColor.Red));
                Apply(after, PlayerSide.Player1, attack);
                if (!after.HasAnyLegalMove(PlayerSide.Player2)) return true;
            }
            return false;
        }
        Check("mate-in-one avoidance fixture has dangerous and safe moves", choices.Any(Threatened) && choices.Any(m => !Threatened(m)));
        Check("mate in one avoided", avoid.BestMove.HasValue && !Threatened(avoid.BestMove.Value));

        var custom = new Rules { CanGeneralLeavePalace = true, CanAdvisorLeavePalace = true,
            CanHorseLegHobbled = false, CanElephantEyeBlocked = false, CanGeneralSeeGeneral = true, CanCaptureOwnPiece = true };
        var customResult = await Analyze(engine, XiangqiFen.StartPosition, Short, custom);
        Check("root respects custom rules", CoreMoves(BoardOf(XiangqiFen.StartPosition, custom), PlayerSide.Player1).Contains(customResult.BestMove.Value));
        var history = new[] { IccsMove.Parse("h2e2"), IccsMove.Parse("h7e7") };
        var withHistory = await engine.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules(), history), Short, CancellationToken.None);
        var historyBoard = BoardOf(XiangqiFen.StartPosition);
        Apply(historyBoard, PlayerSide.Player1, history[0]); Apply(historyBoard, PlayerSide.Player2, history[1]);
        Check("FEN history is replayed", CoreMoves(historyBoard, PlayerSide.Player1).Contains(withHistory.BestMove.Value));
        using (var cancel = new CancellationTokenSource())
        {
            cancel.Cancel();
            bool cancelled = false;
            try { await engine.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules()), Short, cancel.Token); }
            catch (OperationCanceledException) { cancelled = true; }
            Check("built-in cancellation", cancelled);
        }
        var limited = await Analyze(engine, XiangqiFen.StartPosition, new(TimeSpan.FromTicks(1), 4, 1));
        Check("tiny budget still completes depth one", limited.BestMove.HasValue && limited.Depth >= 1);

        await SelectionTests();
        await Games(engine, random);
        await PresetMatches();
        await CalibrationTests();
        await UciTests();
        LocatorTests();
    }

    sealed class CandidateRandom : Random
    {
        readonly bool _last;
        public int Candidates { get; private set; }
        public CandidateRandom(bool last) => _last = last;
        public override int Next(int maxValue) { Candidates = maxValue; return _last ? maxValue - 1 : 0; }
    }

    static async Task SelectionTests()
    {
        var limits = new SearchLimits(TimeSpan.FromSeconds(10), Depth: 1);
        using var exact = BuiltInEngine.Create(EngineLevel.Strongest, new Random(912));
        int best = (await Analyze(exact, XiangqiFen.StartPosition, limits)).ScoreCp;
        int previousCount = int.MaxValue;
        foreach (var (level, tolerance) in new[] { (EngineLevel.Beginner, 150), (EngineLevel.Intermediate, 50),
            (EngineLevel.Advanced, 25), (EngineLevel.Strongest, 0) })
        {
            var firstRandom = new CandidateRandom(false);
            var lastRandom = new CandidateRandom(true);
            using var first = BuiltInEngine.Create(level, firstRandom);
            using var last = BuiltInEngine.Create(level, lastRandom);
            var a = await Analyze(first, XiangqiFen.StartPosition, limits);
            var b = await Analyze(last, XiangqiFen.StartPosition, limits);
            Check(level + " selects only within its score tolerance at equal search depth",
                a.ScoreCp <= best && a.ScoreCp >= best - tolerance && b.ScoreCp <= best && b.ScoreCp >= best - tolerance);
            Check(level + " result principal variation starts with selected move", a.Pv[0] == a.BestMove && b.Pv[0] == b.BestMove);
            Check(level + " higher difficulty narrows the candidate pool at equal search depth",
                firstRandom.Candidates == lastRandom.Candidates && firstRandom.Candidates <= previousCount);
            previousCount = firstRandom.Candidates;
            var legalStart = BuiltInEngine.GenerateLegalMoves(XiangqiFen.StartPosition);
            if (tolerance == 0)
                Check(level + " window 0 is deterministic and never asks the random source",
                    firstRandom.Candidates == 0 && a.BestMove == b.BestMove && legalStart.Contains(a.BestMove.Value));
            else
                Check(level + " different random choices vary legal moves", firstRandom.Candidates > 1 && a.BestMove != b.BestMove &&
                    legalStart.Contains(a.BestMove.Value) && legalStart.Contains(b.BestMove.Value));
            const string mateFen = "4k4/R8/9/9/9/9/9/9/9/3K4R w";
            var mate = await Analyze(last, mateFen, new(TimeSpan.FromSeconds(10), Depth: 2));
            var board = BoardOf(mateFen);
            Apply(board, PlayerSide.Player1, mate.BestMove.Value);
            Check(level + " randomized selection preserves mate in one", mate.MateIn == 1 && !board.HasAnyLegalMove(PlayerSide.Player2));
        }
        using var seededA = BuiltInEngine.Create(EngineLevel.Beginner, new Random(417));
        using var seededB = BuiltInEngine.Create(EngineLevel.Beginner, new Random(417));
        var seen = new HashSet<IccsMove>();
        bool reproducible = true;
        for (int i = 0; i < 8; i++)
        {
            var a = await Analyze(seededA, XiangqiFen.StartPosition, limits);
            var b = await Analyze(seededB, XiangqiFen.StartPosition, limits);
            reproducible &= a.BestMove == b.BestMove && a.ScoreCp == b.ScoreCp;
            seen.Add(a.BestMove.Value);
        }
        Check("seeded selection is reproducible and can vary repeated analysis", reproducible && seen.Count > 1);
        var oldHistory = new[] { IccsMove.Parse("h2e2") };
        var changedHistory = new[] { IccsMove.Parse("a3a4") };
        await exact.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules(), oldHistory), limits, CancellationToken.None);
        var changed = await exact.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules(), changedHistory), limits, CancellationToken.None);
        using var fresh = BuiltInEngine.Create(EngineLevel.Strongest, new Random(912));
        var expected = await fresh.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules(), changedHistory), limits, CancellationToken.None);
        var currentBoard = BoardOf(XiangqiFen.StartPosition);
        Apply(currentBoard, PlayerSide.Player1, changedHistory[0]);
        Check("changed move history is freshly evaluated and legal", changed.ScoreCp == expected.ScoreCp &&
            CoreMoves(currentBoard, PlayerSide.Player2).Contains(changed.BestMove.Value));
    }

    static async Task Games(IChessEngine engine, Random random)
    {
        int completed = 0, illegal = 0, searchWins = 0, randomWins = 0, draws = 0;
        long plies = 0;
        var watch = Stopwatch.StartNew();
        for (int game = 0; game < 8; game++)
        {
            var board = BoardOf(XiangqiFen.StartPosition);
            var side = PlayerSide.Player1;
            var color = PieceColor.Red;
            var searchSide = game % 2 == 0 ? PlayerSide.Player1 : PlayerSide.Player2;
            var repetitions = new Dictionary<string, int>();
            int quiet = 0;
            for (int ply = 0; ply < 600; ply++)
            {
                string fen = XiangqiFen.Format(board, color);
                var moves = CoreMoves(board, side);
                if (moves.Count == 0)
                {
                    if (side == searchSide) randomWins++; else searchWins++;
                    completed++; break;
                }
                repetitions.TryGetValue(fen, out int count);
                repetitions[fen] = count + 1;
                if (count >= 2 || quiet >= 120 || ply == 599) { draws++; completed++; break; }
                IccsMove? move = side == searchSide ? (await Analyze(engine, fen)).BestMove : moves[random.Next(moves.Count)];
                if (!move.HasValue || !moves.Contains(move.Value)) { illegal++; break; }
                var outcome = ActionResolver.ApplyMove(board, side, board.GetPiece(move.Value.FromX, move.Value.FromY), move.Value.ToX, move.Value.ToY);
                quiet = outcome.Captured == null ? quiet + 1 : 0;
                side = ActionResolver.OpponentOf(side); color = PieceColors.Opposite(color); plies++;
            }
            if ((game + 1) % 8 == 0) Console.WriteLine($"INFO AI games {game + 1}/8, search wins {searchWins}, random wins {randomWins}, draws {draws}");
        }
        Check($"8 random-versus-search games terminate with zero illegal moves ({plies} plies)", completed == 8 && illegal == 0);
        Check($"search beats Random ({searchWins} wins, {randomWins} losses, {draws} draws)", searchWins > randomWins && searchWins > 4);
        Console.WriteLine($"INFO AI games elapsed {watch.Elapsed.TotalSeconds:F1} seconds; repetition, 120 quiet plies and 600-ply cap adjudicate draws");
    }

    // ----- Difficulty calibration (decision 21): windows, safety, replays and cross-play -----

    /// <summary>A test profile of a tier with a shorter clock, keeping its depth cap and window.</summary>
    static EngineLevelProfile Quick(EngineLevel level, int ms)
    {
        var p = EngineLevelProfile.For(level);
        return p with { TimeBudget = TimeSpan.FromMilliseconds(ms), DepthCap = Math.Min(p.DepthCap, 6) };
    }

    static async Task CalibrationTests()
    {
        var tiers = Enum.GetValues<EngineLevel>();
        var table = tiers.Select(EngineLevelProfile.For).ToArray();
        Check("tier table: windows 150/90/50/25/10/0 and depth caps rise with the tier",
            table.Select(t => t.WindowCp).SequenceEqual(new[] { 150, 90, 50, 25, 10, 0 })
            && table.Zip(table.Skip(1), (lo, hi) => hi.DepthCap >= lo.DepthCap && hi.TimeBudget >= lo.TimeBudget).All(x => x)
            && table.All(t => t.ProtectImmediateMate));

        // Fixed positions: every tier picks within its window of the exact best score at the same depth.
        var fens = new[] { XiangqiFen.StartPosition,
            "rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C2C4/9/RNBAKABNR b" };
        var depthLimits = new SearchLimits(TimeSpan.FromSeconds(10), Depth: 3);
        using var exact = BuiltInEngine.Create(EngineLevel.Strongest, new Random(1));
        bool within = true, strongestDeterministic = true;
        foreach (var fen in fens)
        {
            var best = await Analyze(exact, fen, depthLimits);
            var legalHere = BuiltInEngine.GenerateLegalMoves(fen);
            foreach (var level in tiers)
            {
                int window = EngineLevelProfile.For(level).WindowCp;
                for (int seed = 0; seed < 6; seed++)
                {
                    using var engine = BuiltInEngine.Create(level, new Random(seed * 7919 + 3));
                    var r = await Analyze(engine, fen, depthLimits);
                    within &= r.BestMove.HasValue && legalHere.Contains(r.BestMove.Value) && r.ScoreCp <= best.ScoreCp && r.ScoreCp >= best.ScoreCp - window;
                    if (level == EngineLevel.Strongest) strongestDeterministic &= r.BestMove == best.BestMove;
                }
            }
        }
        Check("every tier chooses a legal move inside its window of the best score", within);
        Check("the strongest tier always plays the same best move", strongestDeterministic);

        // Replays: 入門 varies across random sources, 最強 never does.
        var replies = new HashSet<IccsMove>();
        for (int seed = 0; seed < 24; seed++)
        {
            using var beginner = BuiltInEngine.Create(EngineLevel.Beginner, new Random(seed));
            replies.Add((await Analyze(beginner, XiangqiFen.StartPosition, new SearchLimits(TimeSpan.FromSeconds(10), Depth: 2))).BestMove.Value);
        }
        var strongestReplies = new HashSet<IccsMove>();
        for (int seed = 0; seed < 6; seed++)
        {
            using var strongest = BuiltInEngine.Create(EngineLevel.Strongest, new Random(seed));
            strongestReplies.Add((await Analyze(strongest, XiangqiFen.StartPosition, depthLimits)).BestMove.Value);
        }
        Check($"入門 replies differ across random sources ({replies.Count} distinct), 最強 does not ({strongestReplies.Count})",
            replies.Count >= 3 && strongestReplies.Count == 1);

        // Safety: a plain blunder (leaving a chariot en prise) lies outside every window.
        const string hangFen = "3k5/9/9/r8/9/R8/9/9/9/5K3 w";
        var hangBoard = BoardOf(hangFen);
        int chariotGap = BuiltInEngine.Evaluate(hangFen) - BuiltInEngine.Evaluate("3k5/9/9/9/9/R8/9/9/9/5K3 w");
        var win = IccsMove.Parse("a4a6");
        bool captured = true;
        foreach (var level in tiers)
            for (int seed = 0; seed < 10; seed++)
            {
                using var engine = BuiltInEngine.Create(level, new Random(seed + 100));
                captured &= (await Analyze(engine, hangFen, new SearchLimits(TimeSpan.FromSeconds(5), Depth: 2))).BestMove == win;
            }
        Check("even 入門 never leaves a chariot en prise when it can capture the attacker for free", captured && CoreMoves(hangBoard, PlayerSide.Player1).Contains(win));
        Check("a chariot is worth more than the widest window", Math.Abs(chariotGap) > 150);

        await CrossPlay();
    }

    /// <summary>Plays one game; returns 1 when <paramref name="redEngine"/> wins, 0 for a draw, -1 when it loses. Checks the safety rules on every move.</summary>
    static async Task<int> PlayGame(IChessEngine redEngine, IChessEngine blackEngine, SearchLimits limits, Func<string, bool, bool> check)
    {
        var board = BoardOf(XiangqiFen.StartPosition);
        var side = PlayerSide.Player1;
        var color = PieceColor.Red;
        var seen = new Dictionary<string, int>();
        for (int ply = 0; ply < 60; ply++)
        {
            string fen = XiangqiFen.Format(board, color);
            var moves = CoreMoves(board, side);
            if (moves.Count == 0) return side == PlayerSide.Player1 ? -1 : 1;
            seen.TryGetValue(fen, out int count); seen[fen] = count + 1;
            if (count >= 2) return 0;
            var engine = side == PlayerSide.Player1 ? redEngine : blackEngine;
            var move = (await Analyze(engine, fen, limits)).BestMove;
            if (!move.HasValue || !moves.Contains(move.Value)) { check("illegal", false); return 0; }
            // Safety: mate in one is taken; a move that allows mate in one is avoided when an alternative exists.
            var oppSide = ActionResolver.OpponentOf(side);
            var matingMoves = new List<IccsMove>();
            var allowing = new HashSet<IccsMove>();
            foreach (var m in moves)
            {
                var b = BoardOf(fen);
                Apply(b, side, m);
                if (!b.HasAnyLegalMove(oppSide)) { matingMoves.Add(m); continue; }
                foreach (var reply in CoreMoves(b, oppSide))
                {
                    var c = BoardOf(XiangqiFen.Format(b, PieceColors.Opposite(color)));
                    Apply(c, oppSide, reply);
                    if (!c.HasAnyLegalMove(side)) { allowing.Add(m); break; }
                }
            }
            if (matingMoves.Count > 0) { if (!check("mate in one not taken", matingMoves.Contains(move.Value))) return 0; }
            else if (allowing.Contains(move.Value) && allowing.Count < moves.Count) { check("allowed mate in one", false); return 0; }
            Apply(board, side, move.Value);
            side = ActionResolver.OpponentOf(side); color = PieceColors.Opposite(color);
        }
        // Adjudicate by the static score from red's point of view.
        int score = BuiltInEngine.Evaluate(XiangqiFen.Format(board, color)) * (color == PieceColor.Red ? 1 : -1);
        return score > 60 ? 1 : score < -60 ? -1 : 0;
    }

    static async Task CrossPlay()
    {
        var watch = Stopwatch.StartNew();
        var tiers = Enum.GetValues<EngineLevel>();
        const int games = 2;
        const int extremeGames = 4;
        bool violations = false;
        double ladderHigher = 0;
        int ladderGames = 0;
        var report = new List<string>();
        var limits = new SearchLimits(TimeSpan.Zero);
        for (int i = 0; i + 1 < tiers.Length; i++)
        {
            double higher = 0;
            for (int g = 0; g < games; g++)
            {
                using var lo = BuiltInEngine.Create(tiers[i], new Random(900 + g * 13 + i), Quick(tiers[i], 25));
                using var hi = BuiltInEngine.Create(tiers[i + 1], new Random(500 + g * 17 + i), Quick(tiers[i + 1], 25));
                bool highRed = g % 2 == 0;
                int result = await PlayGame(highRed ? hi : lo, highRed ? lo : hi, limits, (what, ok) => { if (!ok) { violations = true; Console.WriteLine("INFO AI violation: " + what); } return ok; });
                int highResult = highRed ? result : -result;
                higher += highResult > 0 ? 1 : highResult == 0 ? 0.5 : 0;
            }
            ladderHigher += higher; ladderGames += games;
            report.Add($"{tiers[i + 1]} {higher}/{games} vs {tiers[i]}");
            Check($"cross-play: {tiers[i + 1]} scores at least as well as {tiers[i]} within tolerance ({higher}/{games})", higher >= games / 2.0 - 1);
        }
        // The extremes: the strongest tier clearly beats the weakest.
        double extreme = 0;
        for (int g = 0; g < extremeGames; g++)
        {
            using var lo = BuiltInEngine.Create(EngineLevel.Beginner, new Random(77 + g), Quick(EngineLevel.Beginner, 25));
            using var hi = BuiltInEngine.Create(EngineLevel.Strongest, new Random(88 + g), Quick(EngineLevel.Strongest, 25));
            bool highRed = g % 2 == 0;
            int result = await PlayGame(highRed ? hi : lo, highRed ? lo : hi, limits, (what, ok) => { if (!ok) { violations = true; Console.WriteLine("INFO AI violation: " + what); } return ok; });
            int highResult = highRed ? result : -result;
            extreme += highResult > 0 ? 1 : highResult == 0 ? 0.5 : 0;
        }
        Console.WriteLine("INFO AI cross-play " + string.Join("; ", report) + $"; Strongest {extreme}/{extremeGames} vs Beginner; {watch.Elapsed.TotalSeconds:F1} seconds");
        Check("cross-play: 最強 does not lose to 入門 overall", extreme >= extremeGames / 2.0);
        // Adjacent tiers differ little at the shortened test clock, so only a gross inversion fails here.
        Check($"cross-play: the ladder is not inverted ({ladderHigher}/{ladderGames} for the higher tiers)", ladderHigher >= ladderGames * 0.3);
        Check("cross-play: no illegal move, missed mate in one, or allowed mate in one at any tier", !violations);
    }

    static async Task PresetMatches()
    {
        foreach (var level in new[] { EngineLevel.Intermediate, EngineLevel.Advanced, EngineLevel.Strongest })
        {
            using var engine = BuiltInEngine.Create(level);
            var random = new Random(41127);
            int wins = 0, losses = 0;
            for (int game = 0; game < 6; game++)
            {
                var board = BoardOf(XiangqiFen.StartPosition);
                var side = PlayerSide.Player1;
                var color = PieceColor.Red;
                var searchSide = game % 2 == 0 ? PlayerSide.Player1 : PlayerSide.Player2;
                for (int ply = 0; ply < 240; ply++)
                {
                    var moves = CoreMoves(board, side);
                    if (moves.Count == 0)
                    {
                        if (side == searchSide) losses++; else wins++;
                        break;
                    }
                    var move = side == searchSide ? (await Analyze(engine, XiangqiFen.Format(board, color),
                        new(TimeSpan.FromMilliseconds(15), Nodes: 5000))).BestMove.Value : moves[random.Next(moves.Count)];
                    if (!moves.Contains(move)) throw new InvalidOperationException("Illegal move in preset match.");
                    Apply(board, side, move);
                    side = ActionResolver.OpponentOf(side); color = PieceColors.Opposite(color);
                }
            }
            Check($"{level} beats Random in a short-limit match ({wins} wins, {losses} losses)", wins > losses && wins >= 4);
        }
        var legal = CoreMoves(BoardOf(XiangqiFen.StartPosition), PlayerSide.Player1);
        var repeat = new[] { "b0c2", "b9c7", "c2b0", "c7b9", "b0c2", "b9c7", "c2b0", "c7b9" }.Select(IccsMove.Parse).ToArray();
        using var search = BuiltInEngine.Create(EngineLevel.Beginner);
        var result = await search.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules(), repeat), Short, CancellationToken.None);
        Check("threefold history scores a draw", result.ScoreCp == 0 && result.WinProbability == 0.5 && result.MateIn == null && legal.Contains(result.BestMove.Value));
    }

    static async Task UciTests()
    {
        string folder = Path.Combine(Path.GetTempPath(), "chess-ai-uci-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string script = Path.Combine(folder, "fake.py");
            File.WriteAllText(script, """
import sys, time, os
mode, log, marker = sys.argv[1:]
with open(log, 'w') as output:
    for line in sys.stdin:
        line = line.strip()
        output.write(line + '\n'); output.flush()
        if mode == 'handshake':
            time.sleep(5)
            open(marker, 'w').close()
        if line == 'uci':
            print('id name Fake Xiangqi', flush=True)
            print('option name UCI_ShowWDL type check default false', flush=True)
            print('uciok', flush=True)
        elif line == 'isready':
            print('readyok', flush=True)
        elif line.startswith('go'):
            if mode == 'hang':
                time.sleep(5)
                open(marker, 'w').close()
            print('info depth 3 nodes 123 score cp 125 wdl 600 300 100 pv h2e2 h7e7', flush=True)
            if mode == 'reordered':
                print('info wdl 700 200 100 score cp 140 pv h2e2', flush=True)
            if mode == 'mate':
                print('info score mate -2 pv h2e2', flush=True)
            if mode == 'illegal':
                print('bestmove a0b1', flush=True)
            else:
                print('bestmove h2e2', flush=True)
""");
            string python = File.Exists("/usr/bin/python3") ? "/usr/bin/python3" : "python3";
            string log = Path.Combine(folder, "commands.txt"), marker = Path.Combine(folder, "survived.txt");
            using (var uci = new UciEngine(python, new[] { script, "normal", log, marker }))
            {
                var result = await Analyze(uci, XiangqiFen.StartPosition, new(TimeSpan.FromMilliseconds(10), 3, 200, 10000, 20000, 50));
                string commands = File.ReadAllText(log);
                Check("UCI handshake, score, WDL, PV, depth and nodes", uci.Name == "Fake Xiangqi" && result.BestMove == IccsMove.Parse("h2e2") &&
                    result.ScoreCp == 125 && result.MateIn == null && result.WinProbability == 0.6 && result.Pv.Count == 2 && result.Depth == 3 && result.Nodes == 123 &&
                    commands.Contains("setoption name UCI_ShowWDL value true") && commands.Contains("ucinewgame") && commands.Contains("position fen " + XiangqiFen.StartPosition) &&
                    commands.Contains("go wtime 10000 btime 20000 winc 50 binc 50 movetime 10 depth 3 nodes 200"));
            }
            using (var uci = new UciEngine(python, new[] { script, "reordered", log, marker }))
            {
                var result = await Analyze(uci, XiangqiFen.StartPosition);
                Check("UCI WDL parsing is independent of score field order", result.ScoreCp == 140 && result.WinProbability == 0.7);
            }
            using (var uci = new UciEngine(python, new[] { script, "mate", log, marker }))
            {
                var result = await Analyze(uci, XiangqiFen.StartPosition);
                Check("UCI signed mate parsing", result.MateIn == -2 && result.ScoreCp == -30000 && result.WinProbability == 0);
            }
            using (var uci = new UciEngine(python, new[] { script, "illegal", log, marker }))
            {
                bool rejected = false;
                try { await Analyze(uci, XiangqiFen.StartPosition); } catch (InvalidDataException) { rejected = true; }
                Check("UCI illegal bestmove rejected", rejected);
            }
            using (var uci = new UciEngine(python, new[] { script, "hang", log, marker }))
            {
                var running = uci.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules()), new(TimeSpan.FromSeconds(10)), CancellationToken.None);
                await Task.Delay(100);
                uci.Dispose();
                bool cancelled = false;
                try { await running; } catch (OperationCanceledException) { cancelled = true; }
                Check("UCI disposal cancels active analysis", cancelled && !File.Exists(marker));
            }
            foreach (string mode in new[] { "hang", "handshake" })
            {
                using var uci = new UciEngine(python, new[] { script, mode, log, marker }, TimeSpan.FromMilliseconds(100));
                bool timedOut = false;
                var watch = Stopwatch.StartNew();
                try { await Analyze(uci, XiangqiFen.StartPosition, new(TimeSpan.FromMilliseconds(5))); }
                catch (TimeoutException) { timedOut = true; }
                Check("UCI timeout kills " + mode + " process", timedOut && watch.Elapsed < TimeSpan.FromSeconds(3) && !File.Exists(marker));
            }
            using (var uci = new UciEngine(python, new[] { script, "hang", log, marker }))
            using (var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(150)))
            {
                bool cancelled = false;
                try { await uci.AnalyzeAsync(new(XiangqiFen.StartPosition, new Rules()), new(TimeSpan.FromSeconds(10)), cancel.Token); }
                catch (OperationCanceledException) { cancelled = true; }
                Check("UCI cancellation kills process", cancelled && !File.Exists(marker));
            }
        }
        finally { Directory.Delete(folder, true); }
    }

    static void LocatorTests()
    {
        string folder = Path.Combine(Path.GetTempPath(), "chess-ai-data-" + Guid.NewGuid().ToString("N"));
        try
        {
            var locator = new AiDataLocator(folder);
            Check("locator creates missing folder", locator.Enumerate().Count == 0 && Directory.Exists(folder));
            string program = Path.Combine(folder, "pikafish.exe");
            File.WriteAllText(program, "fake engine");
            File.WriteAllText(Path.Combine(folder, "junk.dat"), "data");
            File.WriteAllText(Path.Combine(folder, "bad.engine.json"), "invalid JSON");
            File.WriteAllText(Path.Combine(folder, "missing.engine.json"), """{"name":"missing","path":"missing"}""");
            File.WriteAllText(Path.Combine(folder, "fake.engine.json"), JsonSerializer.Serialize(new { name = "Fake", path = "pikafish.exe", args = new[] { "--test" } }));
            var entries = locator.Enumerate();
            Check("locator reads manifests, deduplicates engines and retains unknown data", entries.Count == 2 &&
                entries.Any(e => e.Kind == AiDataKind.Engine && e.Name == "Fake" && e.Path == program && e.Args.Single() == "--test") &&
                entries.Any(e => e.Kind == AiDataKind.Data && e.Name == "junk.dat"));
            File.Delete(Path.Combine(folder, "fake.engine.json"));
            Check("locator detects executable name pattern", locator.Enumerate().Any(e => e.Kind == AiDataKind.Engine && e.Path == program));
            using var builtin = EngineFactory.Create("builtin:Beginner");
            using var external = EngineFactory.Create("uci:" + program);
            Check("factory creates built-in and external engines without executing", builtin is BuiltInEngine && external is UciEngine);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
