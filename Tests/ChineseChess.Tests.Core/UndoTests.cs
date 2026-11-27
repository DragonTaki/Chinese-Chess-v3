using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Endgames;
using Chinese_Chess_v3.Game.Core.Openings;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
// GameManager.Undo (in-game menu, docs/PLAN.md notation phase 3): one round (both sides' last
// move) per undo; quiet / capture / check / mate
// moves, events for the piece binder, clocks, and the undo floors of endgames and openings.
static class UndoTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static PieceInfo I(PieceType t, int x, int y, PlayerSide s) => new PieceInfo(t, x, y, s == PlayerSide.Player1 ? PieceColor.Red : PieceColor.Black, s);
  static string Fen(GameManager g) => XiangqiFen.Format(g.Board, g.ColorOf(g.CurrentTurn));
  static string Hanging(GameManager g) => string.Join(",", g.HangingPieces.Select(p => $"{p.Type}{p.X}{p.Y}").OrderBy(x => x));

  static void Play(GameManager g, params string[] iccs) { foreach (var m in iccs) { IccsMove.TryParse(m, out var mv); if (!g.TryMove(mv.FromX, mv.FromY, mv.ToX, mv.ToY)) throw new Exception("illegal " + m); } }

  public static void Run(ref int f) {
    var R = PlayerSide.Player1; var K = PlayerSide.Player2;

    // --- Normal game: a round is both sides' last move; floor is the start ---
    var g = new GameManager();
    C("undo: nothing to undo at the start", !g.CanUndo && g.Undo().Count == 0 && g.UndoFloor == 0 && g.UndoRoundPlies == 2);
    string start = Fen(g); string startHanging = Hanging(g);
    var cannon = g.Board.GetPiece(7, 7);
    Play(g, "h2e2");
    C("undo: one move (black to move) is not a round", !g.CanUndo && g.Undo().Count == 0 && g.Moves.Count == 1 && g.CurrentTurn == K);
    Play(g, "h9g7");
    g.Player1.Timer.Update();
    var moved = new List<(Piece p, int x, int y)>(); var added = new List<Piece>(); var undone = new List<MoveRecord>(); var turns = new List<PlayerSide>();
    g.PieceMoved += (p, x, y) => moved.Add((p, x, y)); g.PieceAdded += p => added.Add(p); g.MoveUndone += r => undone.Add(r); g.TurnChanged += t => turns.Add(t);
    var recs = g.Undo();
    C("undo round: both moves back, newest first", recs.Count == 2 && recs[0].Iccs == "h9g7" && recs[1].Iccs == "h2e2");
    C("undo round: position, red to move again, move list, last move, board turn", Fen(g) == start && g.CurrentTurn == R && g.Moves.Count == 0 && g.LastMove == null && g.Board.Turn == 0);
    C("undo round: same piece object back with its first history state", g.Board.GetPiece(7, 7) == cannon && cannon.History.Count == 1 && cannon.X == 7 && cannon.Y == 7);
    C("undo round: events per move (PieceMoved back x2, MoveUndone x2, turn K then R); nothing added", moved.Count == 2 && moved[1].p == cannon && moved[1].x == 7 && moved[1].y == 7 && added.Count == 0 && undone.Select(r => r.Iccs).SequenceEqual(new[] { "h9g7", "h2e2" }) && turns.SequenceEqual(new[] { K, R }));
    C("undo round: hanging pieces recomputed, nothing more to undo", Hanging(g) == startHanging && !g.CanUndo);
    C("undo round: red's clock running again, black's idle at zero", g.Player1.Timer.State == TimerState.Active && g.Player2.Timer.State == TimerState.Idle && g.Player2.Timer.CurrentTotalTime == TimeSpan.Zero);
    C("undo round: the moves can be played again", g.TryMove(7, 7, 4, 7) && g.Moves.Count == 1 && g.Moves[0].Ply == 1);

    // --- Capture: the captured piece object returns ---
    g = new GameManager(); moved.Clear(); added.Clear();
    g.PieceMoved += (p, x, y) => moved.Add((p, x, y)); g.PieceAdded += p => added.Add(p);
    var horse = g.Board.GetPiece(7, 0);
    Play(g, "h2h9", "i9i8");  // 炮二進七 takes the horse, 車9進1
    C("capture played", g.Board.GetPiece(7, 0)?.Type == PieceType.Cannon && !g.Board.GetAllPieces().Contains(horse) && g.Moves[0].Captured != null);
    string afterCapture = Fen(g);
    moved.Clear(); added.Clear();
    g.Undo();
    C("undo capture: horse back alive on its square, cannon back", g.Board.GetPiece(7, 0) == horse && !horse.CurrentInfo.IsDead && horse.History.Count == 1 && g.Board.GetPiece(7, 7)?.Type == PieceType.Cannon && g.Board.GetAllPieces().Count == 32);
    C("undo capture: PieceMoved back x2 + PieceAdded(horse)", moved.Count == 2 && moved[1].x == 7 && moved[1].y == 7 && added.Count == 1 && added[0] == horse);
    C("undo capture: start position again", Fen(g) == start && g.CurrentTurn == R);
    Play(g, "h2h9", "i9i8");
    C("undo capture: replay gives the same position", Fen(g) == afterCapture);

    // --- Check: undoing a round back into a check sets it again ---
    var checkPos = new List<PieceInfo> { I(PieceType.General, 4, 9, R), I(PieceType.General, 3, 0, K), I(PieceType.Chariot, 8, 5, R), I(PieceType.Advisor, 4, 1, K) };
    g = new GameManager(); g.LoadCustomBoard(checkPos);
    string checkStart = Fen(g);
    g.TryMove(8, 5, 8, 0);  // chariot to the back rank: check
    C("check played", g.IsInCheck && g.CurrentTurn == K && g.Moves[0].GivesCheck && !g.CanUndo);
    g.TryMove(3, 0, 3, 1);  // king steps up out of check
    g.Undo();
    C("undo check round: not in check, red to move at the start", !g.IsInCheck && g.CurrentTurn == R && g.Moves.Count == 0 && Fen(g) == checkStart);
    g.TryMove(8, 5, 8, 0); g.TryMove(3, 0, 3, 1);
    g.TryMove(4, 9, 4, 8);  // red general up: black to move
    C("check answered, red moved again", !g.IsInCheck && g.CurrentTurn == K && g.Moves.Count == 3);
    g.Undo();
    C("undo round: black to move again, in check again", g.IsInCheck && g.CurrentTurn == K && g.Moves.Count == 1);

    // --- Mate: the game is reopened; the loser (to move) is to move again ---
    var matePos = new List<PieceInfo> { I(PieceType.General, 4, 9, R), I(PieceType.General, 3, 0, K), I(PieceType.Chariot, 0, 1, R), I(PieceType.Chariot, 8, 5, R), I(PieceType.Soldier, 0, 5, K) };
    g = new GameManager(); g.LoadCustomBoard(matePos, PieceColor.Black);  // black first: black is Player1, red Player2
    string matePosFen = Fen(g);
    g.TryMove(0, 5, 0, 6);
    g.TryMove(8, 5, 8, 0);
    C("mate played (red = Player2 wins)", g.IsGameOver && g.Winner == K && g.ColorOf(K) == PieceColor.Red && g.Result?.Reason == GameOverReason.Checkmate && g.Player1.Timer.State == TimerState.Terminated);
    C("mate: can undo after the game ended", g.CanUndo);
    g.Undo();
    C("undo mate: game open again, black (Player1) to move, clocks running", !g.IsGameOver && g.Winner == PlayerSide.None && g.Result == null && g.CurrentTurn == R && Fen(g) == matePosFen && g.Player1.Timer.State == TimerState.Active && g.Player2.Timer.State == TimerState.Idle);
    C("undo mate: the mate can be played again", g.TryMove(0, 5, 0, 6) && g.TryMove(8, 5, 8, 0) && g.IsGameOver);
    // A game ended by its first move cannot be undone (one move is not a round).
    g = new GameManager(); g.LoadCustomBoard(matePos);
    g.TryMove(8, 5, 8, 0);
    C("mate in one ply: not undoable", g.IsGameOver && !g.CanUndo && g.Undo().Count == 0 && g.IsGameOver);

    // --- Resign: undo reopens the game ---
    g = new GameManager(); Play(g, "h2e2"); g.Resign(K);
    C("resign: both clocks stopped; one move is not a round", g.IsGameOver && g.Player1.Timer.State == TimerState.Terminated && g.Player2.Timer.State == TimerState.Terminated && !g.CanUndo);
    g = new GameManager(); Play(g, "h2e2", "h9g7"); g.Resign(R);
    g.Undo();
    C("undo after resign: game reopened at the start, red to move", !g.IsGameOver && g.Moves.Count == 0 && g.CurrentTurn == R && g.Player1.Timer.State == TimerState.Active);

    // --- Paused: undo keeps the game paused, the mover's clock held ---
    g = new GameManager(); Play(g, "h2e2", "h9g7"); g.PauseGame(); g.Undo();
    C("undo while paused: still paused, red's clock paused", g.IsPaused && g.Player1.Timer.State == TimerState.Paused && g.Player2.Timer.State == TimerState.Idle);
    g.ResumeGame();
    C("resume after undo: red's clock active", g.Player1.Timer.State == TimerState.Active);

    // --- Clock state goes back to before the round (increments taken back) ---
    var rules = new Rules { IncrementPerMove = TimeSpan.FromSeconds(10) };
    g = new GameManager(rules);
    Play(g, "h2e2", "h9g7");
    C("increment applied on both moves", g.Player1.Timer.CurrentTotalTime < TimeSpan.FromSeconds(-9) && g.Player2.Timer.CurrentTotalTime < TimeSpan.FromSeconds(-9));
    g.Undo();
    C("undo: increments taken back", g.Player1.Timer.CurrentTotalTime >= TimeSpan.Zero && g.Player1.Timer.CurrentTotalTime < TimeSpan.FromSeconds(1) && g.Player2.Timer.CurrentTotalTime == TimeSpan.Zero);

    // --- Several undos in a row back to the start ---
    g = new GameManager();
    Play(g, "h2e2", "h9g7", "h0g2", "i9h9", "e2e6", "g7e6");
    C("six moves played (one capture each way)", g.Moves.Count == 6 && g.Board.GetAllPieces().Count == 30);
    int n = 0; while (g.CanUndo) { g.Undo(); n++; }
    C("undo all: three rounds back to the start", n == 3 && Fen(g) == start && g.Board.GetAllPieces().Count == 32 && g.Board.Turn == 0 && g.Board.GetAllPieces().All(p => p.History.Count == 1));
    g = new GameManager();
    Play(g, "h2e2", "h9g7", "h0g2");
    while (g.CanUndo) g.Undo();
    C("undo all with an odd count: the first move stays, black to move", g.Moves.Count == 1 && g.CurrentTurn == K);

    // --- Endgame floor: the puzzle's position ---
    var puzzle = EndgamePgn.Parse("[FEN \"3k5/9/9/9/9/9/9/9/9/4K3R w\"]\n[Difficulty \"1\"]", "0001-測.pgn", PgnOrigin.BuiltIn);
    g = new GameManager(); g.StartEndgame(puzzle);
    string puzzleFen = Fen(g);
    C("endgame: nothing to undo at the puzzle's start", !g.CanUndo);
    g.TryMove(8, 9, 8, 8); g.TryMove(3, 0, 3, 1);
    g.Undo();
    C("endgame: undo back to the puzzle position, not further", Fen(g) == puzzleFen && !g.CanUndo && g.Undo().Count == 0 && g.CurrentEndgame == puzzle);

    // --- Opening floor: the preset line cannot be undone ---
    var opening = OpeningPgn.Parse("1. h2e2 h9g7 2. h0g2 *", "0001-測.pgn", PgnOrigin.BuiltIn);
    g = new GameManager(); g.StartOpening(opening);
    string afterLine = Fen(g);
    C("opening: floor = line length, nothing to undo", g.UndoFloor == 3 && !g.CanUndo && g.Undo().Count == 0 && g.Moves.Count == 3);
    g.TryMove(8, 0, 8, 1);  // 車9進1 (black)
    C("opening: one player move above the floor is not a round", !g.CanUndo);
    g.TryMove(8, 9, 8, 8);  // 車一進一 (red)
    C("opening: a player round can be undone", g.CanUndo);
    g.Undo();
    C("opening: back to the position after the line, not further", Fen(g) == afterLine && g.Moves.Count == 3 && !g.CanUndo && g.CurrentTurn == K && g.Player2.Timer.State == TimerState.Active);
    g.ResetBoardToDefault();
    C("new game resets the floor", g.UndoFloor == 0 && !g.CanUndo);

    f += F;
  }
}
