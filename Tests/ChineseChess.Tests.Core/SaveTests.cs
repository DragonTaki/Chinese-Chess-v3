using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.Saves;
// In-game menu, Core part: dirty tracking (HasUnsavedChanges), saving (PGN export, notation
// phase 2), loading saved games, and the save file naming rules in SystemSettings.
static class SaveTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static string Fen(GameManager g) => XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn));

  public static void Run(ref int f) {
    Dirty();
    Writer();
    RoundTrip();
    ClocksAndRules();
    Naming();
    f += F;
  }

  static void Dirty() {
    var g = new GameManager(); var changes = new List<bool>(); g.UnsavedChangesChanged += v => changes.Add(v);
    C("dirty: clean at the start", !g.HasUnsavedChanges);
    g.TryMove(7, 7, 4, 7);
    C("dirty: set by a move", g.HasUnsavedChanges && changes.SequenceEqual(new[] { true }));
    g.TryMove(7, 0, 6, 2);
    C("dirty: event only on change", changes.Count == 1);
    g.ResetBoardToDefault();
    C("dirty: new game starts clean", !g.HasUnsavedChanges && changes.SequenceEqual(new[] { true, false }));
    g.TryMove(7, 7, 4, 7); g.ResetBoardToDefault(); g.TryMove(7, 7, 4, 7);
    g.LoadCustomBoard(XiangqiFen.Parse(XiangqiFen.StartPosition).Pieces);
    C("dirty: custom board starts clean", !g.HasUnsavedChanges);
    var opening = OpeningPgn.Parse("1. h2e2 h9g7 *", "0001-測.pgn", PgnOrigin.BuiltIn);
    g.StartOpening(opening);
    C("dirty: opening starts clean (preset line is not a change)", !g.HasUnsavedChanges && g.Moves.Count == 2);
    g.TryMove(7, 9, 6, 7); g.ResetBoardToDefault();
    var puzzle = EndgamePgn.Parse("[FEN \"3k5/9/9/9/9/9/9/9/9/4K3R w\"]\n[Difficulty \"1\"]", "0001-測.pgn", PgnOrigin.BuiltIn);
    g.TryMove(7, 7, 4, 7); g.StartEndgame(puzzle);
    C("dirty: endgame starts clean", !g.HasUnsavedChanges);
    g.TryMove(8, 9, 8, 8); g.ClearBoard();
    C("dirty: clear board is clean", !g.HasUnsavedChanges);
    g.StartEndgame(puzzle); g.TryMove(8, 9, 8, 8); g.TryMove(3, 0, 3, 1);
    // Simulate "saved" by starting the same position again, then undo marks it dirty.
    g.Undo();
    C("dirty: set by undo", g.HasUnsavedChanges);
    C("dirty: failed undo does not change it", g.Undo().Count == 0 && g.HasUnsavedChanges);
    g.Resign(PlayerSide.Player1);
    C("resign: both clocks stopped", g.IsGameOver && g.Player1.Timer.State == TimerState.Terminated && g.Player2.Timer.State == TimerState.Terminated);
  }

  static void Writer() {
    var tags = new List<KeyValuePair<string, string>> { new("A", "x\"y\\z"), new("Skip", null) };
    string red = PgnWriter.Write(tags, new List<PgnMoveEntry> { new("h2e2", "炮二平五"), new("h9g7", "馬8進7"), new("h0g2", null) }, PieceColor.Red, "*");
    C("writer: tags escaped, null skipped, numbered lines", red == "[A \"x\\\"y\\\\z\"]\n\n1. h2e2 {炮二平五} h9g7 {馬8進7}\n2. h0g2\n*\n");
    string black = PgnWriter.Write(new List<KeyValuePair<string, string>>(), new List<PgnMoveEntry> { new("e9e8", "將5進1"), new("i0i1", null), new("e8e9", null) }, PieceColor.Black, "0-1");
    C("writer: black first starts with 1...", black == "\n1... e9e8 {將5進1}\n2. i0i1 e8e9\n0-1\n");
    var back = PgnReader.Read(red, "x.pgn", PgnOrigin.User, numberedFileName: false);
    C("writer -> reader: tag value and moves back", back.Tags["A"] == "x\"y\\z" && back.Moves.Count == 3 && back.Id == null && back.NameFromFile == "x");
    C("reader: unnumbered name still rejected by default", Throws(() => PgnReader.Read(red, "x.pgn", PgnOrigin.User)));
  }

  static bool Throws(Action a) { try { a(); return false; } catch (FormatException) { return true; } }

  // Saves g to a temp file, loads it back through the folder loader and LoadSavedGame.
  static (SavedGame Saved, GameManager Loaded, string Text) SaveAndLoad(GameManager g, string tmp, string mode) {
    string path = Path.Combine(tmp, mode, "t_" + Guid.NewGuid().ToString("N") + ".pgn");
    string returned = g.SaveGame(path, "紅方", "黑方", new DateTime(2026, 10, 1, 15, 30, 0));
    var w = new List<string>();
    var saved = SavedGameLoader.LoadFile(path, mode, w);
    var loaded = new GameManager();
    if (saved != null) loaded.LoadSavedGame(saved);
    C($"save {mode}: returned path, file loads without warnings ({string.Join(" | ", w)})", returned == path && saved != null && w.Count == 0);
    return (saved, loaded, File.ReadAllText(path));
  }

  static bool SameGame(GameManager a, GameManager b) =>
    Fen(a) == Fen(b) && a.CurrentTurn == b.CurrentTurn &&
    a.Moves.Count == b.Moves.Count && a.Moves.Zip(b.Moves).All(p => p.First.Iccs == p.Second.Iccs && p.First.Notation == p.Second.Notation && p.First.MoveNumber == p.Second.MoveNumber && p.First.GivesCheck == p.Second.GivesCheck) &&
    a.InitialFen == b.InitialFen && a.ColorOf(PlayerSide.Player1) == b.ColorOf(PlayerSide.Player1) && a.Mode == b.Mode && a.OriginId == b.OriginId && a.OriginTitle == b.OriginTitle &&
    a.UndoFloor == b.UndoFloor && a.IsGameOver == b.IsGameOver && a.Winner == b.Winner && a.IsInCheck == b.IsInCheck;

  static void RoundTrip() {
    string tmp = Path.Combine(Path.GetTempPath(), "save-test-" + Guid.NewGuid().ToString("N"));

    // --- Normal game ---
    var g = new GameManager();
    foreach (var m in new[] { "h2e2", "h9g7", "h0g2", "i9h9", "e2e6", "g7e6" }) { IccsMove.TryParse(m, out var mv); g.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY); }
    C("normal: dirty before save", g.HasUnsavedChanges && g.CanSave && g.Mode == GameMode.Normal && g.InitialFen == XiangqiFen.StartPosition);
    var (s, l, text) = SaveAndLoad(g, tmp, "對局");
    C("normal: save clears dirty", !g.HasUnsavedChanges);
    C("normal: tags", text.Contains("[Event \"對局\"]") && text.Contains("[Date \"2026.10.01\"]") && text.Contains("[Red \"紅方\"]") && text.Contains("[Black \"黑方\"]") && text.Contains("[Result \"*\"]")
      && text.Contains($"[FEN \"{XiangqiFen.StartPosition}\"]") && text.Contains("[BoardType \"Full\"]") && !text.Contains("[Origin") && !text.Contains("[PresetPlies") && !text.Contains("[Termination"));
    C("normal: movetext ICCS with Chinese comments", text.Contains("1. h2e2 {炮二平五} h9g7 {馬８進７}\n") && text.Contains("3. e2e6 {炮五進四}"));
    C("normal: saved record fields", s.Mode == GameMode.Normal && s.RedName == "紅方" && s.BlackName == "黑方" && s.Date == "2026.10.01" && s.Result == "*" && s.Termination == null && s.Moves.Count == 6 && s.Category == "對局" && s.Id == null);
    C("normal: loaded game = original (position, moves, notation, mode)", SameGame(g, l));
    C("normal: loaded clean, clocks continue from the save, side to move running", !l.HasUnsavedChanges && l.Player1.Timer.State == TimerState.Active && l.Player2.Timer.State == TimerState.Idle
      && Math.Abs((l.Player2.Timer.CurrentTotalTime - g.Player2.Timer.CurrentTotalTime).TotalMilliseconds) <= 1);
    C("normal: default time control and rules tags", text.Contains("[TimeControl \"1800+0\"]") && text.Contains("[StepTime \"300\"]") && text.Contains("[StepTimer \"true\"]") && text.Contains("[TimerMode \"CountDown\"]") && text.Contains("[LoseOnTimeUp \"true\"]")
      && text.Contains("[P1TimeUsed \"") && text.Contains("[P2StepUsed \"0\"]") && text.Contains("[GeneralCanSeeGeneral \"false\"]") && text.Contains("[GeneralCanLeavePalace \"false\"]") && text.Contains("[AdvisorCanLeavePalace \"false\"]") && text.Contains("[ElephantEyeBlocks \"true\"]") && text.Contains("[HorseLegBlocks \"true\"]"));
    C("normal: loaded game can undo to the start", l.UndoFloor == 0 && l.CanUndo);
    l.Undo();
    C("normal: undo after load marks dirty", l.HasUnsavedChanges && l.Moves.Count == 4);

    // --- Checkmate: stays ended ---
    var mate = new GameManager();
    mate.LoadCustomBoard(XiangqiFen.Parse("3k5/R8/9/9/9/9/9/9/9/4K3R w").Pieces);
    mate.TryMove(8, 9, 8, 0);
    C("mate game over before save", mate.IsGameOver);
    (s, l, text) = SaveAndLoad(mate, tmp, "對局");
    C("mate: result 1-0, Termination Checkmate", text.Contains("[Result \"1-0\"]") && text.Contains("[Termination \"Checkmate\"]") && text.TrimEnd().EndsWith("1-0"));
    C("mate: loaded game still ended by checkmate", l.IsGameOver && l.Winner == PlayerSide.Player1 && l.Result?.Reason == GameOverReason.Checkmate && SameGame(mate, l));

    // --- Resignation: stays ended without a move ending it ---
    var res = new GameManager(); res.TryMove(7, 7, 4, 7); res.Resign(PlayerSide.Player2);
    (s, l, text) = SaveAndLoad(res, tmp, "對局");
    C("resign: loaded game ended by resignation, clocks stopped", l.IsGameOver && l.Winner == PlayerSide.Player1 && l.Result?.Reason == GameOverReason.Resign && l.Player1.Timer.State == TimerState.Terminated && l.Player2.Timer.State == TimerState.Terminated && l.Moves.Count == 1);

    // --- Endgame (black to move first) ---
    var puzzle = EndgamePgn.Parse("[FEN \"4k4/9/9/9/9/9/9/9/4A4/3K4R b\"]\n[Difficulty \"1\"]\n[Title \"黑先: 測/試?\"]", "0007-黑先.pgn", PgnOrigin.BuiltIn);
    var e = new GameManager(); e.StartEndgame(puzzle);
    e.TryMove(4, 0, 5, 0); e.TryMove(8, 9, 8, 0); e.TryMove(5, 0, 5, 1); e.TryMove(3, 9, 3, 8);
    C("endgame: four moves played", e.Moves.Count == 4 && !e.IsGameOver);
    (s, l, text) = SaveAndLoad(e, tmp, "殘局");
    C("endgame: Event/Origin/FEN, black-first numbering", text.Contains("[Event \"殘局\"]") && text.Contains("[Origin \"0007-黑先: 測/試?\"]") && text.Contains("[FEN \"4k4/9/9/9/9/9/9/9/4A4/3K4R b\"]") && text.Contains("\n1... e9f9 {將５平６}\n2. i0i9"));
    C("endgame: saved record origin", s.Mode == GameMode.Endgame && s.OriginId == "0007" && s.OriginTitle == "黑先: 測/試?" && s.FirstColor == PieceColor.Black && l.ColorOf(PlayerSide.Player1) == PieceColor.Black);
    C("endgame: loaded game = original (mode, origin, floor 0)", SameGame(e, l) && l.Mode == GameMode.Endgame && l.CurrentEndgame == null && l.UndoFloor == 0);
    while (l.CanUndo) l.Undo();
    C("endgame: loaded game undoes back to the puzzle position", Fen(l) == puzzle.Fen && l.Moves.Count == 0);

    // --- Black-first game won by black (Player1): [Result] stays colour-based (0-1), clocks by colour ---
    var bw = new GameManager(); bw.StartEndgame(puzzle);
    bw.TryMove(4, 0, 5, 0);
    bw.Player1.Timer.RestoreClockState(new ClockState(TimeSpan.Zero, TimeSpan.FromSeconds(11)), active: false, paused: false);
    bw.Player2.Timer.RestoreClockState(new ClockState(TimeSpan.Zero, TimeSpan.FromSeconds(22)), active: true, paused: false);
    bw.Resign(PlayerSide.Player2);
    C("black first: red (Player2) resigns, black (Player1) wins", bw.IsGameOver && bw.Winner == PlayerSide.Player1 && bw.ColorOf(bw.Winner) == PieceColor.Black);
    (s, l, text) = SaveAndLoad(bw, tmp, "殘局");
    C("black first: black win written 0-1, clocks by player (P1 = black)", text.Contains("[Result \"0-1\"]") && text.Contains("[P1TimeUsed \"11\"]") && text.Contains("[P2TimeUsed \"22\"]") && !text.Contains("RedTimeUsed") && text.Contains("[PlayerSide \"1\"]")
      && s.Player1Clock == new ClockState(TimeSpan.Zero, TimeSpan.FromSeconds(11)) && s.Player2Clock == new ClockState(TimeSpan.Zero, TimeSpan.FromSeconds(22)));
    C("black first: saved Winner == Player1, loaded game the same", s.Winner == PlayerSide.Player1 && l.IsGameOver && l.Winner == PlayerSide.Player1 && l.ColorOf(PlayerSide.Player1) == PieceColor.Black);
    C("black first: loaded clocks back to their players", l.Player1.Timer.CurrentTotalTime == TimeSpan.FromSeconds(11) && l.Player2.Timer.CurrentTotalTime == TimeSpan.FromSeconds(22));

    // --- Opening: preset line is the floor, survives reload ---
    var opening = OpeningPgn.Parse("[Title \"中炮\"]\n1. h2e2 h9g7 2. h0g2 *", "0003-中炮.pgn", PgnOrigin.BuiltIn);
    var o = new GameManager(); o.StartOpening(opening);
    o.TryMove(8, 0, 8, 1); o.TryMove(8, 9, 8, 8);
    (s, l, text) = SaveAndLoad(o, tmp, "開局");
    C("opening: Event/Origin/PresetPlies, FEN before the line", text.Contains("[Event \"開局\"]") && text.Contains("[Origin \"0003-中炮\"]") && text.Contains("[PresetPlies \"3\"]") && text.Contains($"[FEN \"{XiangqiFen.StartPosition}\"]") && s.Moves.Count == 5 && s.PresetPlies == 3);
    C("opening: loaded game = original (mode, origin, floor)", SameGame(o, l) && l.Mode == GameMode.Opening && l.UndoFloor == 3 && l.CurrentOpening == null);
    l.Undo();
    C("opening: loaded game cannot undo the preset line", !l.CanUndo && l.Moves.Count == 3 && l.Undo().Count == 0);
    // Re-saving the loaded game keeps the floor and origin.
    var (s2, l2, _) = SaveAndLoad(l, tmp, "開局");
    C("opening: re-save of a loaded game keeps floor and origin", s2.PresetPlies == 3 && l2.UndoFloor == 3 && l2.OriginTitle == "中炮" && l2.OriginId == "0003");

    // --- Folder listing: categories = mode folders ---
    var w = new List<string>();
    File.WriteAllText(Path.Combine(tmp, "對局", "壞.pgn"), "[Event \"對局\"]\n1. h2e2");  // no FEN
    var all = SavedGameLoader.LoadFolder(tmp, warnings: w);
    C("listing: categories are mode folders, bad file skipped", all.Select(x => x.Category).Distinct().OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "對局", "殘局", "開局" }.OrderBy(x => x, StringComparer.Ordinal)) && all.Count == 7 && w.Count == 1);

    // --- Not saveable ---
    var empty = new GameManager(); empty.ClearBoard();
    C("cleared board cannot be saved", !empty.CanSave && ThrowsInvalid(() => empty.ExportPgn("a", "b")));
    Directory.Delete(tmp, true);
  }

  static readonly string[] ClockRuleTags = { "TimeControl", "StepTime", "StepTimer", "TimerMode", "LoseOnTimeUp", "P1TimeUsed", "P1StepUsed", "P2TimeUsed", "P2StepUsed",
    "GeneralCanSeeGeneral", "GeneralCanLeavePalace", "AdvisorCanLeavePalace", "ElephantEyeBlocks", "HorseLegBlocks" };

  // The text without the time-control / clock / rule tags: a save from before they existed.
  static string WithoutClockRuleTags(string text) =>
    string.Join("\n", text.Split('\n').Where(line => !ClockRuleTags.Any(t => line.StartsWith("[" + t + " ", StringComparison.Ordinal))));

  static void ClocksAndRules() {
    string tmp = Path.Combine(Path.GetTempPath(), "save-test-" + Guid.NewGuid().ToString("N"));
    Func<double, TimeSpan> S = TimeSpan.FromSeconds;

    // --- Non-default time control and rules, clocks mid-game ---
    var rules = new Rules { TotalTimeLimit = S(600), StepTimeLimit = S(60), IncrementPerMove = S(5), EnableStepTimer = false, TimerMode = TimerMode.CountDown, EndGameWhenTimesUp = false,
      CanGeneralSeeGeneral = true, CanGeneralLeavePalace = true, CanAdvisorLeavePalace = true, CanElephantEyeBlocked = false, CanHorseLegHobbled = false };
    var g = new GameManager(rules);
    foreach (var m in new[] { "h2e2", "h9g7", "h0g2", "i9h9" }) { IccsMove.TryParse(m, out var mv); g.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY); }
    g.Player1.Timer.RestoreClockState(new ClockState(S(12.5), S(83.25)), active: true, paused: false);
    g.Player2.Timer.RestoreClockState(new ClockState(TimeSpan.Zero, S(-4.5)), active: false, paused: false);
    var (s, l, text) = SaveAndLoad(g, tmp, "對局");
    C("clocks/rules: tags written", text.Contains("[TimeControl \"600+5\"]") && text.Contains("[StepTime \"60\"]") && text.Contains("[StepTimer \"false\"]") && text.Contains("[TimerMode \"CountDown\"]") && text.Contains("[LoseOnTimeUp \"false\"]")
      && text.Contains("[P1TimeUsed \"83.25\"]") && text.Contains("[P1StepUsed \"12.5\"]") && text.Contains("[P2TimeUsed \"-4.5\"]") && text.Contains("[P2StepUsed \"0\"]")
      && text.Contains("[GeneralCanSeeGeneral \"true\"]") && text.Contains("[GeneralCanLeavePalace \"true\"]") && text.Contains("[AdvisorCanLeavePalace \"true\"]") && text.Contains("[ElephantEyeBlocks \"false\"]") && text.Contains("[HorseLegBlocks \"false\"]"));
    C("clocks/rules: saved record fields", s.TotalTimeLimit == S(600) && s.IncrementPerMove == S(5) && s.StepTimeLimit == S(60) && s.EnableStepTimer == false && s.TimerMode == TimerMode.CountDown && s.EndGameWhenTimesUp == false
      && s.Player1Clock == new ClockState(S(12.5), S(83.25)) && s.Player2Clock == new ClockState(TimeSpan.Zero, S(-4.5)) && s.CanGeneralSeeGeneral == true && s.CanElephantEyeBlocked == false && s.CanHorseLegHobbled == false);
    var lr = l.Rules;
    C("clocks/rules: loaded game plays by the file's rules (defaults untouched)", lr != l.DefaultRulesFor(GameKind.Traditional) && lr.TotalTimeLimit == S(600) && lr.StepTimeLimit == S(60) && lr.IncrementPerMove == S(5) && !lr.EnableStepTimer && lr.TimerMode == TimerMode.CountDown && !lr.EndGameWhenTimesUp
      && lr.CanGeneralSeeGeneral && lr.CanGeneralLeavePalace && lr.CanAdvisorLeavePalace && !lr.CanElephantEyeBlocked && !lr.CanHorseLegHobbled && l.Board.GameRules == lr
      && !l.DefaultRulesFor(GameKind.Traditional).CanGeneralSeeGeneral && l.DefaultRulesFor(GameKind.Traditional).TotalTimeLimit == TimeSpan.FromMinutes(30));
    var t1 = l.Player1.Timer;
    C("clocks/rules: clocks take the file's limits", t1.TotalTimeLimit == S(600) && t1.StepTimeLimit == S(60) && t1.IncrementPerMove == S(5) && !t1.EnableStepTimer && t1.Mode == TimerMode.CountDown && l.Player2.Timer.Mode == TimerMode.CountDown);
    C("clocks/rules: clocks continue from the saved state", t1.CurrentTotalTime == S(83.25) && t1.CurrentStepTime == S(12.5) && t1.State == TimerState.Active
      && l.Player2.Timer.CurrentTotalTime == S(-4.5) && l.Player2.Timer.CurrentStepTime == TimeSpan.Zero && l.Player2.Timer.State == TimerState.Idle);
    l.Undo();
    C("clocks/rules: undoing replayed moves keeps both totals, restarts the step", l.Moves.Count == 2 && t1.CurrentTotalTime == S(83.25) && t1.CurrentStepTime == TimeSpan.Zero && t1.State == TimerState.Active && l.Player2.Timer.CurrentTotalTime == S(-4.5));
    l.ResetBoardToDefault();
    C("clocks/rules: the next new game is back to the default rules", l.Rules != l.DefaultRulesFor(GameKind.Traditional) && !l.Rules.CanGeneralSeeGeneral && l.Player1.Timer.TotalTimeLimit == TimeSpan.FromMinutes(30) && l.Player1.Timer.Mode == TimerMode.CountDown);

    // --- A rule decides whether the saved moves play through ---
    var see = new GameManager(new Rules { CanGeneralSeeGeneral = true });
    see.LoadCustomBoard(XiangqiFen.Parse("r3k4/9/9/9/4C4/9/9/9/9/4K4 w").Pieces);
    bool opened = see.TryMove(4, 4, 0, 4);  // the cannon leaves the file: the generals face (only legal with 王見王)
    see.TryMove(0, 0, 1, 0);
    C("rules: facing generals move played with the rule on", opened && see.Moves.Count == 2 && !new GameManager().Board.GameRules.CanGeneralSeeGeneral);
    (s, l, text) = SaveAndLoad(see, tmp, "對局");
    C("rules: the save loads and replays with its own rule", s != null && l.Moves.Count == 2 && l.Rules.CanGeneralSeeGeneral && SameGame(see, l));
    string oldPath = Path.Combine(tmp, "舊", "old_see.pgn"); Directory.CreateDirectory(Path.GetDirectoryName(oldPath)); File.WriteAllText(oldPath, WithoutClockRuleTags(text));
    var w = new List<string>();
    C("rules: without the rule tag the same moves are not legal (skipped)", SavedGameLoader.LoadFile(oldPath, "舊", w) == null && w.Count == 1);

    // --- Old save without the new tags: current defaults, fresh clocks ---
    var plain = new GameManager();
    foreach (var m in new[] { "h2e2", "h9g7" }) { IccsMove.TryParse(m, out var mv); plain.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY); }
    string oldText = WithoutClockRuleTags(plain.ExportPgn("a", "b"));
    C("old save: no clock/rule tags left", !ClockRuleTags.Any(t => oldText.Contains("[" + t + " ")));
    var old = SavedGamePgn.Parse(oldText, "old.pgn", PgnOrigin.User, "對局");
    C("old save: all new fields missing", old.TotalTimeLimit == null && old.StepTimeLimit == null && old.EnableStepTimer == null && old.TimerMode == null && old.EndGameWhenTimesUp == null && old.Player1Clock == null && old.Player2Clock == null && old.CanGeneralSeeGeneral == null && old.CanHorseLegHobbled == null);
    var current = new Rules { TotalTimeLimit = S(900), CanHorseLegHobbled = false };
    var ol = new GameManager(current); ol.LoadSavedGame(old);
    C("old save: loads with the current defaults and fresh clocks", ol.Moves.Count == 2 && ol.Rules.TotalTimeLimit == S(900) && !ol.Rules.CanHorseLegHobbled && ol.Player1.Timer.TotalTimeLimit == S(900)
      && ol.Player1.Timer.State == TimerState.Active && ol.Player2.Timer.CurrentTotalTime == TimeSpan.Zero && ol.Player1.Timer.CurrentTotalTime == TimeSpan.Zero);

    // --- Ended game: clocks restored but stopped ---
    var res = new GameManager(); res.TryMove(7, 7, 4, 7); res.Player2.Timer.RestoreClockState(new ClockState(S(3), S(40)), active: true, paused: false); res.Resign(PlayerSide.Player2);
    (s, l, text) = SaveAndLoad(res, tmp, "對局");
    C("ended: clocks restored and stopped", l.IsGameOver && l.Player2.Timer.CurrentTotalTime == S(40) && l.Player1.Timer.State == TimerState.Terminated && l.Player2.Timer.State == TimerState.Terminated);

    // --- Malformed values are rejected; a bare total is a time control without increment ---
    string baseText = WithoutClockRuleTags(plain.ExportPgn("a", "b"));
    string With(string tag) => tag + "\n" + baseText;
    C("malformed: TimeControl / StepTime / StepTimer / TimerMode / clock", Throws(() => SavedGamePgn.Parse(With("[TimeControl \"abc\"]"), "x.pgn", PgnOrigin.User))
      && Throws(() => SavedGamePgn.Parse(With("[TimeControl \"0+5\"]"), "x.pgn", PgnOrigin.User)) && Throws(() => SavedGamePgn.Parse(With("[TimeControl \"60+-1\"]"), "x.pgn", PgnOrigin.User))
      && Throws(() => SavedGamePgn.Parse(With("[StepTime \"-3\"]"), "x.pgn", PgnOrigin.User)) && Throws(() => SavedGamePgn.Parse(With("[StepTimer \"maybe\"]"), "x.pgn", PgnOrigin.User))
      && Throws(() => SavedGamePgn.Parse(With("[TimerMode \"1\"]"), "x.pgn", PgnOrigin.User)) && Throws(() => SavedGamePgn.Parse(With("[P1TimeUsed \"x\"]"), "x.pgn", PgnOrigin.User))
      && Throws(() => SavedGamePgn.Parse(With("[HorseLegBlocks \"1\"]"), "x.pgn", PgnOrigin.User)));
    var bare = SavedGamePgn.Parse(With("[TimeControl \"1200\"]\n[TimerMode \"countup\"]\n[P1StepUsed \"2\"]"), "x.pgn", PgnOrigin.User);
    C("lenient: bare total, case-insensitive mode, one clock tag of two", bare.TotalTimeLimit == S(1200) && bare.IncrementPerMove == TimeSpan.Zero && bare.TimerMode == TimerMode.CountUp && bare.Player1Clock == new ClockState(S(2), TimeSpan.Zero) && bare.Player2Clock == null);

    Directory.Delete(tmp, true);
  }

  static bool ThrowsInvalid(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } }

  static void Naming() {
    var t = new DateTime(2026, 10, 1, 9, 5, 7);
    C("naming: normal game", SystemSettings.SaveFileName(GameMode.Normal, SystemSettings.BoardTypeSaveName(BoardType.Full), t) == "對局_大盤_20261001-090507.pgn");
    C("naming: board type names", SystemSettings.BoardTypeSaveName(BoardType.HalfCenter) == "半盤" && SystemSettings.BoardTypeSaveName(BoardType.HalfCross) == "三國" && SystemSettings.JieqiSaveName == "揭棋");
    C("naming: endgame / opening titles", SystemSettings.SaveFileName(GameMode.Endgame, "七星聚會", t) == "殘局_七星聚會_20261001-090507.pgn" && SystemSettings.SaveFileName(GameMode.Opening, "中炮對屏風馬", t) == "開局_中炮對屏風馬_20261001-090507.pgn");
    C("naming: sanitize", SystemSettings.SanitizeFileNamePart(" a/b\\c:d*e?f\"g<h>i|j\tk. ") == "a_b_c_d_e_f_g_h_i_j_k" && SystemSettings.SanitizeFileNamePart("  ") == "未命名" && SystemSettings.SanitizeFileNamePart(null) == "未命名" && SystemSettings.SanitizeFileNamePart("...") == "未命名");
    C("naming: parse a save file name back (with .pgn, with _2, name with _)", SystemSettings.TryParseSaveFileName("對局_大盤_20261001-090507", out var pn, out var pt) && pn == "大盤" && pt == t
      && SystemSettings.TryParseSaveFileName("殘局_殺_局__20261001-090507_2.pgn", out pn, out pt) && pn == "殺_局_" && pt == t
      && !SystemSettings.TryParseSaveFileName("我的棋局", out _, out _) && !SystemSettings.TryParseSaveFileName("對局_大盤_20261399-090507", out _, out _) && !SystemSettings.TryParseSaveFileName(null, out _, out _));
    var g = new GameManager();
    C("naming: path of a normal game", SystemSettings.SaveFilePath(g, t) == Path.Combine(SystemSettings.UserDataFolder, "Saves", "對局", "對局_大盤_20261001-090507.pgn"));
    g.StartEndgame(EndgamePgn.Parse("[FEN \"3k5/9/9/9/9/9/9/9/9/4K3R w\"]\n[Difficulty \"1\"]\n[Title \"殺:局?\"]", "0001-x.pgn", PgnOrigin.BuiltIn));
    C("naming: path of an endgame uses the sanitized title", SystemSettings.SaveFilePath(g, t) == Path.Combine(SystemSettings.SavesFolder, "殘局", "殘局_殺_局__20261001-090507.pgn"));
    g.StartOpening(OpeningPgn.Parse("1. h2e2 *", "0001-飛刀.pgn", PgnOrigin.BuiltIn));
    C("naming: path of an opening uses its title", SystemSettings.SaveFilePath(g, t) == Path.Combine(SystemSettings.SavesFolder, "開局", "開局_飛刀_20261001-090507.pgn"));
    g.ResetBoardToDefault();
    C("naming: back to a normal game", SystemSettings.SaveNameOf(g) == "大盤" && g.Mode == GameMode.Normal && g.OriginTitle == null);
  }
}
