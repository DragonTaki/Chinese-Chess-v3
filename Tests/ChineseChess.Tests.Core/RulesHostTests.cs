using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chinese_Chess_v3.Game.Core.Pgn;
using Chinese_Chess_v3.Game.Core.RulesHost;
// The rules host's request handling (docs/RULES-HOST.md), called directly (no process).
static class RulesHostTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  static JsonNode Ask(object request) => JsonNode.Parse(RequestHandler.Handle(JsonSerializer.Serialize(request)));
  static object P(string type, string color, int side, int x, int y, bool faceUp = true) => new { type, color, side, x, y, faceUp };
  static object[] StartPieces() {
    var (ps, first) = XiangqiFen.Parse("rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1");
    return ps.Select(p => P(p.Type.ToString(), p.Color.ToString(), p.Color.ToString() == "Red" ? 1 : 2, p.X, p.Y)).ToArray();
  }
  public static void Run(ref int f) {
    var start = new { toMove = 1, pieces = StartPieces() };
    var r = Ask(new { id = "p", op = "ping" });
    C("host: ping", (string)r["id"] == "p" && (bool)r["ok"]);

    r = Ask(new { id = "1", op = "validate", kind = "Traditional", position = start, action = new { type = "move", from = new[] { 7, 7 }, to = new[] { 4, 7 } } });
    C("host: 炮二平五 legal, recorded, black to move", (bool)r["ok"] && (bool)r["legal"] && (string)r["record"]["notation"] == "炮二平五"
      && (int)r["position"]["toMove"] == 2 && r["position"]["pieces"].AsArray().Count == 32 && !(bool)r["check"] && r["gameOver"] == null);

    r = Ask(new { id = "2", op = "validate", kind = "Traditional", position = start, action = new { type = "move", from = new[] { 7, 7 }, to = new[] { 6, 6 } } });
    C("host: illegal move answered as legal:false (not an error)", (bool)r["ok"] && !(bool)r["legal"] && (string)r["reason"] == "IllegalMove");
    r = Ask(new { id = "3", op = "validate", kind = "Traditional", position = start, action = new { type = "move", from = new[] { 7, 2 }, to = new[] { 4, 2 } } });
    C("host: opponent's piece rejected", !(bool)r["legal"] && (string)r["reason"] == "NotYourPiece");
    r = Ask(new { id = "4", op = "validate", kind = "Traditional", position = start, action = new { type = "move", from = new[] { 4, 5 }, to = new[] { 4, 4 } } });
    C("host: empty square rejected", !(bool)r["legal"] && (string)r["reason"] == "NoPieceThere");

    var mate = new { toMove = 1, pieces = new[] { P("General", "Red", 1, 3, 9), P("Chariot", "Red", 1, 0, 1), P("Chariot", "Red", 1, 8, 9), P("General", "Black", 2, 4, 0) } };
    r = Ask(new { id = "5", op = "validate", kind = "Traditional", position = mate, action = new { type = "move", from = new[] { 8, 9 }, to = new[] { 8, 0 } } });
    C("host: checkmate reported", (bool)r["legal"] && (bool)r["check"] && (int)r["gameOver"]["winner"] == 1 && (string)r["gameOver"]["reason"] == "Checkmate");

    r = Ask(new { id = "6", op = "legalMoves", kind = "Traditional", position = start });
    C("host: 44 legal moves in the start position, no flips", r["moves"].AsArray().Count == 44 && r["flips"].AsArray().Count == 0);
    r = Ask(new { id = "7", op = "legalMoves", kind = "Traditional", position = start, from = new[] { 1, 9 } });
    C("host: legal moves of one piece (horse b0: 2)", r["moves"].AsArray().Count == 2);

    // Dark chess: undecided factions, the first flip decides them; a hidden capture reveals the target.
    var dark = new { toMove = 1, pieces = new[] {
      P("Chariot", "Red", 0, 0, 0, false), P("Soldier", "Black", 0, 1, 0, false), P("General", "Black", 0, 7, 3, false), P("General", "Red", 0, 6, 3, false) } };
    r = Ask(new { id = "8", op = "validate", kind = "DarkHalf", position = dark, action = new { type = "flip", at = new[] { 0, 0 } } });
    var flipped = r["position"]["pieces"].AsArray().First(p => (int)p["x"] == 0 && (int)p["y"] == 0);
    C("host: first flip decides the factions", (bool)r["legal"] && (bool)r["factionsDecided"] && (string)r["record"]["kind"] == "Flip"
      && (string)r["record"]["revealed"]["type"] == "Chariot" && (bool)flipped["faceUp"] && (int)flipped["side"] == 1 && (int)r["position"]["toMove"] == 2);
    r = Ask(new { id = "9", op = "validate", kind = "DarkHalf", position = dark, action = new { type = "move", from = new[] { 0, 0 }, to = new[] { 1, 0 } } });
    C("host: a face-down piece cannot move", !(bool)r["legal"] && (string)r["reason"] == "FaceDownPiece");
    var dark2 = new { toMove = 1, pieces = new[] {
      P("Chariot", "Red", 1, 0, 0), P("Soldier", "Black", 2, 1, 0, false), P("General", "Black", 2, 7, 3, false), P("General", "Red", 1, 6, 3, false) } };
    r = Ask(new { id = "10", op = "validate", kind = "DarkHalf", rules = new { canCaptureHiddenPiece = true }, position = dark2, action = new { type = "move", from = new[] { 0, 0 }, to = new[] { 1, 0 } } });
    C("host: hidden capture reveals and takes the soldier", (bool)r["legal"] && (string)r["record"]["kind"] == "HiddenCapture"
      && (string)r["record"]["captured"]["type"] == "Soldier" && r["position"]["pieces"].AsArray().Count == 3);
    r = Ask(new { id = "11", op = "legalMoves", kind = "DarkHalf", position = dark });
    C("host: dark chess lists the flips", r["flips"].AsArray().Count == 4 && r["moves"].AsArray().Count == 0);

    // Bad requests: ok:false with a reason, never an exception.
    r = JsonNode.Parse(RequestHandler.Handle("{not json"));
    C("host: malformed line -> ok:false", !(bool)r["ok"]);
    r = Ask(new { id = "12", op = "validate", kind = "ThreeKingdoms", position = start, action = new { type = "move", from = new[] { 0, 0 }, to = new[] { 0, 1 } } });
    C("host: a Full-board position for ThreeKingdoms -> ok:false", !(bool)r["ok"] && ((string)r["error"]).Contains("off the board"));
    r = Ask(new { id = "13", op = "validate", kind = "Traditional", rules = new { noSuchRule = true }, position = start, action = new { type = "move", from = new[] { 7, 7 }, to = new[] { 4, 7 } } });
    C("host: unknown rule name -> ok:false", !(bool)r["ok"]);
    var twoOnOne = new { toMove = 1, pieces = new[] { P("General", "Red", 1, 4, 9), P("Chariot", "Red", 1, 4, 9), P("General", "Black", 2, 4, 0) } };
    r = Ask(new { id = "14", op = "legalMoves", kind = "Traditional", position = twoOnOne });
    C("host: two pieces on one square -> ok:false", !(bool)r["ok"]);
    var mixedOwner = new { toMove = 1, pieces = new[] { P("General", "Red", 1, 4, 9), P("Chariot", "Red", 2, 0, 9), P("General", "Black", 2, 4, 0) } };
    r = Ask(new { id = "15", op = "legalMoves", kind = "Traditional", position = mixedOwner });
    C("host: one colour with two owners -> ok:false", !(bool)r["ok"]);
    r = Ask(new { id = "16", op = "validate", kind = "Traditional", position = start, history = new { pliesSinceCapture = -1 }, action = new { type = "move", from = new[] { 7, 7 }, to = new[] { 4, 7 } } });
    C("host: negative history count -> ok:false", !(bool)r["ok"]);
    f += F;
  }
}
