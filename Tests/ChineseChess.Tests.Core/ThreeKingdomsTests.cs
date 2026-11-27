using System;
using System.Collections.Generic;
using System.Linq;
using Chinese_Chess_v3.Game.Application.GameLog;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Chinese_Chess_v3.Game.Core.RulesHost;
using System.Text.Json;
using System.Text.Json.Nodes;
// 三國 (DARK-CHESS-RULES §1.2 author decisions): the deal, movement, claiming teams by flips,
// scoring, turn order with skips, 棄權, undo of a round, the end and the ranking.
static class ThreeKingdomsTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static readonly PlayerSide P1 = PlayerSide.Player1, P2 = PlayerSide.Player2, P3 = PlayerSide.Player3;
  static PieceInfo Up(PieceType t, PieceColor c, int x, int y, PlayerSide s = PlayerSide.None) => new PieceInfo(t, x, y, c, s, isFaceUp: true);
  static PieceInfo Down(PieceType t, PieceColor c, int x, int y) => new PieceInfo(t, x, y, c, PlayerSide.None, isFaceUp: false);
  static GameManager Start(List<PieceInfo> pieces, Action<Rules> rules = null) {
    var g = new GameManager();
    rules?.Invoke(g.DefaultRulesFor(GameKind.ThreeKingdoms));
    g.StartThreeKingdoms(() => pieces.Select(p => p.Clone()).ToList());
    return g;
  }
  static void Teams(GameManager g, int t1, int t2, int t3) { var s = g.Board.ThreeKingdoms; s.Teams[1] = t1; s.Teams[2] = t2; s.Teams[3] = t3; }
  static HashSet<(int, int)> Moves(GameManager g, int x, int y) => g.Board.GetPiece(x, y).GetLegalMoves(g.Board).ToHashSet();

  public static void Run(ref int f) {
    var red = PieceColor.Red; var black = PieceColor.Black;

    // ----- Deal -----
    var deal = ThreeKingdomsDealer.Deal(new Engine.Randomization.RandomTable(64, 3));
    bool corners = deal.All(p => p.X != 4 && p.Y != 2 && p.X >= 0 && p.X < 9 && p.Y >= 0 && p.Y < 5)
      && deal.Select(p => (p.X, p.Y)).Distinct().Count() == 32;
    bool sets = new[] { red, black }.All(c => deal.Count(p => p.Color == c) == 16 && deal.Count(p => p.Color == c && p.Type == PieceType.Soldier) == 5);
    C("3k deal: 32 face-down unowned pieces on the corner blocks, both full sets", deal.Count == 32 && corners && sets
      && deal.All(p => !p.IsFaceUp && p.Side == PlayerSide.None));
    C("3k deal: same seed same layout", deal.Select(p => $"{p.X}{p.Y}{p.Type}{p.Color}").SequenceEqual(
      ThreeKingdomsDealer.Deal(new Engine.Randomization.RandomTable(64, 3)).Select(p => $"{p.X}{p.Y}{p.Type}{p.Color}")));

    var g = new GameManager();
    g.StartThreeKingdoms(ThreeKingdomsDealer.Create(3));
    C("3k start: HalfCross, Player1 to move, 3 players, a round is 3 plies, no teams, not savable",
      g.Board.Type == BoardType.HalfCross && g.CurrentTurn == P1 && g.PlayerCount == 3 && g.UndoRoundPlies == 3
      && g.TeamOf(P1) == 0 && g.TeamOf(P3) == 0 && !g.CanSave && g.ColorOf(P1) == PieceColor.None);
    g.Restart();
    C("3k restart: dealt again", g.Board.Type == BoardType.HalfCross && g.Board.GetAllPieces().Count(p => !p.CurrentInfo.IsFaceUp) == 32);

    // ----- Movement (no palace / leg / eye; captures any face-up enemy) -----
    var m = Start(new List<PieceInfo> {
      Up(PieceType.General, red, 4, 2, P1), Up(PieceType.Soldier, red, 4, 0, P1),
      Up(PieceType.Elephant, red, 0, 0, P1), Up(PieceType.Advisor, red, 1, 1, P1),
      Up(PieceType.Horse, red, 8, 4, P1), Up(PieceType.Soldier, red, 8, 3, P1), Up(PieceType.Soldier, red, 7, 4, P1),
      Up(PieceType.Cannon, black, 0, 4, P2), Up(PieceType.Chariot, red, 1, 4, P1), Up(PieceType.Soldier, black, 6, 4, P3),
      Down(PieceType.Chariot, black, 3, 2) });
    Teams(m, 1, 2, 3);
    C("3k: the General slides like a chariot, stops at a face-down piece it cannot take",
      Moves(m, 4, 2).SetEquals(new[] { (4, 1), (5, 2), (6, 2), (7, 2), (8, 2), (4, 3), (4, 4) }));
    C("3k: the Elephant jumps two diagonally over a piece (no eye)", Moves(m, 0, 0).SetEquals(new[] { (2, 2) }));
    C("3k: the Advisor steps one diagonally anywhere", Moves(m, 1, 1).SetEquals(new[] { (0, 2), (2, 0), (2, 2) }));
    C("3k: the Horse jumps without a leg", Moves(m, 8, 4).SetEquals(new[] { (7, 2), (6, 3) }));
    m.Board.ThreeKingdoms.Teams[1] = 1;
    C("3k: the Cannon captures the first piece behind one screen, any distance; moves like a chariot",
      Moves(m, 0, 4).SetEquals(new[] { (0, 3), (0, 2), (0, 1), (6, 4) }));
    C("3k: the Soldier steps one orthogonally, sideways and back too", Moves(m, 4, 0).SetEquals(new[] { (3, 0), (5, 0), (4, 1) }));

    // ----- Claiming teams by flips (author decision 1) -----
    var c = Start(new List<PieceInfo> {
      Down(PieceType.Chariot, red, 0, 0), Down(PieceType.Horse, red, 1, 0), Down(PieceType.Soldier, black, 2, 0),
      Down(PieceType.Horse, black, 3, 0), Down(PieceType.Chariot, black, 8, 4), Down(PieceType.General, red, 7, 3),
      Down(PieceType.Cannon, black, 5, 0) });
    c.TryFlip(0, 0);
    C("3k claim: Player1 flips a red chariot and takes 仕相俥傌炮 (team 2)", c.TeamOf(P1) == 2 && c.Board.GetPiece(1, 0).Side == P1 && c.CurrentTurn == P2);
    c.TryFlip(1, 0);
    C("3k claim: a team someone owns decides nothing, the turn passes", c.TeamOf(P2) == 0 && c.CurrentTurn == P3);
    c.TryFlip(2, 0);
    C("3k claim: Player3 takes 帥將兵卒 and Player2 gets the last team",
      c.TeamOf(P3) == 1 && c.TeamOf(P2) == 3 && c.Board.GetPiece(8, 4).Side == P2 && c.Board.GetPiece(7, 3).Side == P3 && c.CurrentTurn == P1);
    c.TryMove(0, 0, 0, 4);
    c.TryFlip(8, 4);
    c.TryMove(2, 0, 2, 1);
    C("3k capture: Player1's chariot takes a face-up chariot: 1 point (every piece 1)", c.TryMove(0, 4, 8, 4) && c.ScoreOf(P1) == 1 && c.CurrentTurn == P2);
    var undone = c.Undo();
    C("3k undo: a round is three plies, the points and the flip are taken back",
      undone.Count == 3 && c.ScoreOf(P1) == 0 && c.CurrentTurn == P2 && !c.Board.GetPiece(8, 4).CurrentInfo.IsFaceUp
      && c.Board.GetPiece(0, 4)?.Type == PieceType.Chariot && c.Board.GetPiece(2, 0)?.Type == PieceType.Soldier);
    var undone2 = c.Undo();
    C("3k undo: the next round takes the later claims back (Player1's flip stays below a full round)",
      undone2.Count == 3 && c.Moves.Count == 1 && !c.CanUndo && c.TeamOf(P1) == 2 && c.TeamOf(P2) == 0 && c.TeamOf(P3) == 0
      && c.CurrentTurn == P2 && c.Board.GetPiece(8, 4).Side == PlayerSide.None && c.Board.GetPiece(1, 0).Side == P1
      && !c.Board.GetPiece(2, 0).CurrentInfo.IsFaceUp);

    c.TryFlip(5, 0);
    C("3k claim: Player2 flips a black cannon and takes team 3; Player3 gets team 1", c.TeamOf(P2) == 3 && c.TeamOf(P3) == 1);

    // ----- The end: a player out, skipped; the ranking by points above the threshold -----
    var e = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3) });
    Teams(e, 2, 3, 1);
    var lines = new List<string>(); e.Logged += ev => { var l = GameLogComposer.Compose(ev); if (l != null) lines.Add(l); };
    e.TryMove(0, 0, 0, 4);
    C("3k out: Player2 lost its last piece; the game goes on, Player3 to move (Player2 out, skipped)",
      !e.IsGameOver && !e.IsStillPlaying(P2) && e.CurrentTurn == P3 && e.ScoreOf(P1) == 1);
    C("3k log: by player, with the capture", lines.Contains("第1回合 玩家一：紅俥(0,0)→(0,4)，吃黑車"));
    e.TryMove(8, 0, 8, 4);
    C("3k out: Player1 next", e.CurrentTurn == P1);
    e.TryMove(0, 4, 8, 4);
    C("3k end: only Player1 has pieces: ranked by points above the threshold (P1 2-10, P2 0-10, P3 0-12)",
      e.IsGameOver && e.Result.Reason == GameOverReason.NoPiecesLeft && e.Result.Ranking.SequenceEqual(new[] { P1, P2, P3 })
      && e.Winner == P1 && e.Result.Loser == P3 && e.Result.Scores[1] == 2);

    // ----- 棄權: pieces stay, turns skipped; the end ranks by points, not by survival -----
    var r = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3),
      Up(PieceType.Soldier, black, 8, 4, P3) });
    Teams(r, 2, 3, 1);
    r.Board.ThreeKingdoms.Scores[1] = 9; r.Board.ThreeKingdoms.Scores[3] = 14;
    C("3k forfeit: Player1 resigns, the turn passes, its pieces stay", r.Resign(P1) && !r.IsGameOver && r.CurrentTurn == P2
      && r.HasResigned(P1) && r.Board.GetPiece(0, 0) != null);
    r.TryMove(0, 4, 0, 0);
    C("3k forfeit: a resigned player's piece is captured and scored; its turn is skipped",
      r.ScoreOf(P2) == 1 && r.CurrentTurn == P3);
    r.TryMove(8, 0, 7, 0);
    C("3k forfeit: Player1 skipped", r.CurrentTurn == P2);
    C("3k end by forfeit: ranked by points above the threshold (P3 14-12, P1 9-10, P2 1-10), cannot be undone",
      r.Resign(P2) && r.IsGameOver && r.Result.Reason == GameOverReason.Resign
      && r.Result.Ranking.SequenceEqual(new[] { P3, P1, P2 }) && !r.CanUndo);

    // ----- A tie goes to whoever reached it first (author 2026-10-06) -----
    var tie = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.Soldier, black, 5, 4, P2),
      Up(PieceType.General, red, 8, 0, P3), Up(PieceType.Chariot, red, 8, 4, P3) });
    Teams(tie, 3, 2, 1);
    tie.Board.ThreeKingdoms.Scores[3] = 2;
    tie.TryMove(0, 0, 0, 4);                 // P1 (team 3, 10 pieces): 1 - 10 = -9
    C("3k tie: a capture records the scoring order", tie.Board.ThreeKingdoms.ScoreOrder[1] == 1 && tie.RankingScoreOf(P1) == -9);
    tie.TryMove(5, 4, 6, 4);
    tie.TryMove(8, 4, 6, 4);                 // P3 (team 1, 12 pieces) takes a soldier: 3
    var ts3 = tie.Board.ThreeKingdoms;
    ts3.Scores[3] = 3;                       // 3 - 12 = -9, the same as P1, reached later
    C("3k tie: equal points above the threshold, the earlier scorer ranks ahead",
      tie.RankingScoreOf(P3) == -9 && ts3.ScoreOrder[3] == 2
      && Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms.ThreeKingdomsStandings.Rank(tie.Board).Take(2).SequenceEqual(new[] { P1, P3 }));
    (ts3.ScoreOrder[1], ts3.ScoreOrder[3]) = (2, 1);
    C("3k tie: and the other way round", Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms.ThreeKingdomsStandings.Rank(tie.Board).Take(2).SequenceEqual(new[] { P3, P1 }));

    // ----- Time-up: the player leaves (not a 棄權), pieces stay and can only be captured -----
    var to = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3),
      Up(PieceType.Soldier, black, 8, 4, P3) });
    Teams(to, 2, 3, 1);
    var onTimeUp = typeof(GameManager).GetMethod("OnTimeUp", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    onTimeUp.Invoke(to, new object[] { to.Player1 });
    C("3k time-up: Player1 leaves (not resigned), the turn passes, its piece stays", !to.IsGameOver && to.HasTimedOut(P1) && !to.HasResigned(P1)
      && to.CurrentTurn == P2 && to.Board.GetPiece(0, 0) != null && !to.IsStillPlaying(P1));
    C("3k time-up: its piece can be captured", to.TryMove(0, 4, 0, 0) && to.ScoreOf(P2) == 1 && to.CurrentTurn == P3);
    onTimeUp.Invoke(to, new object[] { to.Player3 });
    C("3k time-up: only one player left: the game ends, ranked by points, reason TimeUp, no undo",
      to.IsGameOver && to.Result.Reason == GameOverReason.TimeUp && to.Result.Ranking.SequenceEqual(new[] { P2, P1, P3 }) && !to.CanUndo);

    // ----- Other ways of winning -----
    var a = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3) },
      rules => rules.HalfCrossWinCondition = HalfCrossWinCondition.Annihilation);
    Teams(a, 2, 3, 1);
    a.TryMove(0, 0, 0, 4); a.TryMove(8, 0, 8, 4); a.TryMove(0, 4, 8, 4);
    C("3k 全滅: the survivor first, then the last one out", a.IsGameOver && a.Result.Ranking.SequenceEqual(new[] { P1, P3, P2 }));

    var s = Start(new List<PieceInfo> {
      Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Chariot, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3),
      Up(PieceType.Soldier, black, 5, 0, P3) },
      rules => rules.HalfCrossWinCondition = HalfCrossWinCondition.FirstTo200);
    Teams(s, 2, 3, 1);
    s.Board.ThreeKingdoms.Scores[1] = 160;
    C("3k 先得 200 分: a chariot is 50 (wiki values), reaching 200 ends the game", s.TryMove(0, 0, 0, 4) && s.IsGameOver
      && s.Result.Reason == GameOverReason.ScoreReached && s.Winner == P1 && s.ScoreOf(P1) == 210);

    var h = Start(new List<PieceInfo> { Down(PieceType.General, red, 0, 0), Down(PieceType.Chariot, red, 1, 0),
      Down(PieceType.General, black, 2, 0), Down(PieceType.Soldier, red, 3, 0) });
    h.TryFlip(0, 0); h.TryFlip(2, 0); h.TryFlip(3, 0);
    C("3k teams: both Generals and the Soldiers are one team (帥將兵卒, team 1)", h.TeamOf(P1) == 1 && h.TeamOf(P2) == 0 && h.TeamOf(P3) == 0
      && h.Board.GetPiece(3, 0).Side == P1);
    h.TryFlip(1, 0);
    C("3k claim: a player with a team flipping an unclaimed team's piece claims nothing", h.TeamOf(P1) == 1
      && h.Board.GetPiece(1, 0).Side == PlayerSide.None && h.Board.GetPiece(1, 0).CurrentInfo.IsFaceUp
      && GameLogComposer.Compose(new GameLogEvent.TeamClaimed(P2, 3, ThreeKingdomsTeamSplit.Standard)) == "(Faction) 玩家二 執士象車馬包隊");

    // ----- 自訂分隊 (author 2026-10-06): by colour and type; threshold = piece count; every team a piece -----
    var std = ThreeKingdomsTeamSplit.Standard;
    C("3k split: the default is 帥將兵卒 12 / 仕相俥傌炮 10 / 士象車馬包 10", std.IsValid && std.PieceCount(1) == 12 && std.PieceCount(2) == 10 && std.PieceCount(3) == 10
      && GameTexts.TeamName(1, std) == "帥將兵卒隊" && GameTexts.TeamName(2, std) == "仕相俥傌炮隊" && GameTexts.TeamName(3, std) == "士象車馬包隊");
    var custom = std.With(red, PieceType.Chariot, 3).With(black, PieceType.Soldier, 2);
    C("3k split: colour and type set apart; thresholds follow the piece counts", custom.TeamOf(red, PieceType.Chariot) == 3 && custom.TeamOf(black, PieceType.Chariot) == 3
      && custom.PieceCount(1) == 7 && custom.PieceCount(2) == 13 && custom.PieceCount(3) == 12 && GameTexts.TeamName(1, custom) == "帥將兵隊"
      && std.TeamOf(red, PieceType.Chariot) == 2);
    var empty = std;
    foreach (var col in ThreeKingdomsTeamSplit.Colors) foreach (var ty in ThreeKingdomsTeamSplit.Types) if (empty.TeamOf(col, ty) == 3) empty = empty.With(col, ty, 2);
    C("3k split: a team without pieces is invalid", !empty.IsValid);
    var cs = Start(new List<PieceInfo> { Down(PieceType.Chariot, red, 0, 0), Up(PieceType.Chariot, black, 8, 4) },
      rules => rules.HalfCrossTeams = custom);
    cs.TryFlip(0, 0);
    C("3k split: flipping a red chariot claims team 3 under the custom split", cs.TeamOf(P1) == 3 && cs.Board.GetPiece(8, 4).Side == P1);
    var badGame = new GameManager();
    badGame.DefaultRulesFor(GameKind.ThreeKingdoms).HalfCrossTeams = empty;
    bool badRefused = false;
    try { badGame.StartThreeKingdoms(ThreeKingdomsDealer.Create(1)); } catch (InvalidOperationException) { badRefused = true; }
    C("3k split: a game whose split leaves a team empty is refused", badRefused);
    var ts = new GameManager();
    ts.DefaultRulesFor(GameKind.ThreeKingdoms).HalfCrossTeams = custom;
    var tscore = Start(new List<PieceInfo> { Up(PieceType.Chariot, red, 0, 0, P1), Up(PieceType.Soldier, black, 0, 4, P2), Up(PieceType.General, red, 8, 0, P3) },
      rules => rules.HalfCrossTeams = custom);
    Teams(tscore, 3, 2, 1);
    tscore.Board.ThreeKingdoms.Scores[1] = 10;
    C("3k split: ranking subtracts the team's piece count (team 3 has 12)", tscore.RankingScoreOf(P1) == -2 && tscore.RankingScoreOf(P2) == -13 && tscore.RankingScoreOf(P3) == -7);

    // ----- Rules host: kind ThreeKingdoms, the state travels with the position -----
    JsonNode Ask(object req) => JsonNode.Parse(RequestHandler.Handle(JsonSerializer.Serialize(req)));
    object HP(string type, string color, int side, int x, int y, bool faceUp) => new { type, color, side, x, y, faceUp };
    var unclaimed = new { teams = new[] { 0, 0, 0 }, scores = new[] { 0, 0, 0 }, resigned = new[] { false, false, false }, timedOut = new[] { false, false, false }, outOrder = new[] { 0, 0, 0 }, scoreOrder = new[] { 0, 0, 0 } };
    var hostStart = new { toMove = 1, pieces = new[] { HP("Chariot", "Red", 0, 0, 0, false), HP("Soldier", "Black", 0, 2, 0, false), HP("General", "Red", 0, 8, 4, false) },
      threeKingdoms = unclaimed };
    var hr = Ask(new { id = "k1", op = "validate", kind = "ThreeKingdoms", position = hostStart, action = new { type = "flip", at = new[] { 0, 0 } } });
    var hstate = hr["position"]?["threeKingdoms"];
    C("3k host: a flip claims the team, Player2 to move, state returned", (bool)hr["ok"] && (bool)hr["legal"] && (bool)hr["factionsDecided"]
      && (int)hr["position"]["toMove"] == 2 && (int)hstate["teams"][0] == 2 && hr["gameOver"] == null);
    hr = Ask(new { id = "k2", op = "validate", kind = "ThreeKingdoms", position = new { toMove = 1, pieces = hostStart.pieces }, action = new { type = "flip", at = new[] { 0, 0 } } });
    C("3k host: missing state -> ok:false", !(bool)hr["ok"]);
    var lying = new { toMove = 1, pieces = new[] { HP("Chariot", "Red", 1, 0, 0, true) }, threeKingdoms = unclaimed };
    hr = Ask(new { id = "k3", op = "validate", kind = "ThreeKingdoms", position = lying, action = new { type = "move", from = new[] { 0, 0 }, to = new[] { 0, 1 } } });
    C("3k host: a piece owned against the teams -> ok:false", !(bool)hr["ok"] && ((string)hr["error"]).Contains("team"));
    var endPos = new { toMove = 1, pieces = new[] { HP("Chariot", "Red", 1, 0, 0, true), HP("Chariot", "Black", 2, 0, 4, true), HP("General", "Red", 3, 8, 0, true) },
      threeKingdoms = new { teams = new[] { 2, 3, 1 }, scores = new[] { 0, 0, 0 }, resigned = new[] { false, false, true }, timedOut = new[] { false, false, false }, outOrder = new[] { 0, 0, 0 }, scoreOrder = new[] { 0, 0, 0 } } };
    hr = Ask(new { id = "k4", op = "validate", kind = "ThreeKingdoms", position = endPos, action = new { type = "move", from = new[] { 0, 0 }, to = new[] { 0, 4 } } });
    C("3k host: capturing the last piece of the only other player still in ends the game with a ranking",
      (bool)hr["legal"] && hr["gameOver"] != null && (string)hr["gameOver"]["reason"] == "Resign" && (int)hr["gameOver"]["winner"] == 1
      && hr["gameOver"]["ranking"].AsArray().Select(n => (int)n).SequenceEqual(new[] { 1, 2, 3 }) && (int)hr["position"]["threeKingdoms"]["scores"][0] == 1
      && (int)hr["position"]["threeKingdoms"]["outOrder"][1] == 1);
    var splitJson = new Dictionary<string, Dictionary<string, int>> { ["Red"] = new(), ["Black"] = new() };
    foreach (var col in ThreeKingdomsTeamSplit.Colors) foreach (var ty in ThreeKingdomsTeamSplit.Types) splitJson[col.ToString()][ty.ToString()] = custom.TeamOf(col, ty);
    hr = Ask(new { id = "k6", op = "validate", kind = "ThreeKingdoms", rules = new { halfCrossTeams = splitJson }, position = hostStart, action = new { type = "flip", at = new[] { 0, 0 } } });
    C("3k host: a custom split in the rules (red chariot in team 3)", (bool)hr["ok"] && (int)hr["position"]["threeKingdoms"]["teams"][0] == 3);
    splitJson["Red"]["Chariot"] = 4;
    hr = Ask(new { id = "k7", op = "validate", kind = "ThreeKingdoms", rules = new { halfCrossTeams = splitJson }, position = hostStart, action = new { type = "flip", at = new[] { 0, 0 } } });
    C("3k host: a team outside 1..3 -> ok:false", !(bool)hr["ok"]);
    hr = Ask(new { id = "k5", op = "legalMoves", kind = "ThreeKingdoms", position = hostStart });
    C("3k host: legal moves are the three flips", hr["moves"].AsArray().Count == 0 && hr["flips"].AsArray().Count == 3);

    f += F;
  }
}
