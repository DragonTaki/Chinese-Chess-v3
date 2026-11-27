using Chinese_Chess_v3.Game.Application.Session;
using System;
using System.Linq;
using Chinese_Chess_v3.Game.Application.Boards;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Players;
// Board view model (Game/Application/Boards/BoardViewModel.cs): selection, hint filtering.
static class ViewModelTests {
  static int F;
  static void C(string n, bool ok) { Console.WriteLine((ok ? "PASS " : "FAIL ") + n); if (!ok) F++; }
  public static void Run(ref int f) {
    var g = new GameManager(); g.ResetBoardToDefault();
    var st = PlayerSettings.Defaults;
    using var vm = new BoardViewModel(g, st.Hints, a => a());
    int selected = 0; vm.PieceSelected += _ => selected++;
    vm.HandleClick(1, 7); // red cannon
    C("vm: select raises event, piece and targets set", selected == 1 && vm.SelectedPiece == g.SelectedPiece && vm.SelectedPiece != null && vm.LegalTargets.Count > 0);
    st.Hints.ShowLegalMoveHints = false;
    C("vm: move hints off -> no targets", vm.LegalTargets.Count == 0);
    st.Hints.ShowLegalMoveHints = true;
    vm.HandleClick(1, 7);
    C("vm: unselect clears", vm.SelectedPiece == null && vm.LegalTargets.Count == 0);
    vm.HandleClick(1, 7); vm.HandleClick(4, 7);
    C("vm: move clears selection and targets", vm.SelectedPiece == null && vm.LegalTargets.Count == 0);
    C("vm: hanging squares match game (face-up)", vm.HangingSquares.Count == g.HangingPieces.Count(p => p.CurrentInfo.IsFaceUp));
    st.Hints.ShowHangingPieceHints = false;
    C("vm: hanging hints off -> none", vm.HangingSquares.Count == 0);
    st.Hints.ShowHangingPieceHints = true;
    vm.HandleClick(1, 7);
    g.ResetBoardToDefault();
    C("vm: reset clears selection", vm.SelectedPiece == null && vm.LegalTargets.Count == 0);
    C("vm: flipped follows perspective", vm.IsFlipped == BoardPerspective.IsFlipped(g));
    // Info board view model (Game/Application/InfoBoards/InfoBoardViewModel.cs).
    var ig = new GameManager(); ig.ResetBoardToDefault();
    var ib = new Chinese_Chess_v3.Game.Application.InfoBoards.InfoBoardViewModel(ig);
    C("info: unnamed -> colour names", ib.GetPlayerName(PlayerSide.Player1) == "紅方玩家" && ib.GetPlayerName(PlayerSide.Player2) == "黑方玩家");
    ig.SetPlayerNames("Ann", null, null);
    C("info: settings name", ib.GetPlayerName(PlayerSide.Player1) == "Ann");
    ib.Player1Name = "X"; C("info: override name", ib.GetPlayerName(PlayerSide.Player1) == "X"); ib.Player1Name = null;
    C("info: sides", ib.LeftSide == PlayerSide.Player1 && ib.RightSide == PlayerSide.Player2);
    C("info: clock text default " + ib.TotalTimeText(PlayerSide.Player2) + " / " + ib.StepTimeText(PlayerSide.Player2), ib.TotalTimeText(PlayerSide.Player2).Contains(":") && ib.StepTimeText(PlayerSide.Player2).Contains("."));
    var hg = new GameManager(); hg.StartHalfCenter(true, HalfCenterDealer.Create());
    var hb = new Chinese_Chess_v3.Game.Application.InfoBoards.InfoBoardViewModel(hg);
    C("info: undecided colours -> 先手/後手 " + hb.GetPlayerName(PlayerSide.Player1), hb.GetPlayerName(PlayerSide.Player1) == "先手玩家" && hb.GetPlayerName(PlayerSide.Player2) == "後手玩家");
    var cg = new GameManager(); cg.LoadCustomBoard(Chinese_Chess_v3.Game.Core.Pgn.XiangqiFen.Parse("4k4/9/9/9/9/9/9/9/4R4/3K5 b").Pieces, Chinese_Chess_v3.Game.Core.Pieces.PieceColor.Black);
    var cb = new Chinese_Chess_v3.Game.Application.InfoBoards.InfoBoardViewModel(cg);
    C("info: check suffix " + cb.NameWithCheck(cg.CurrentTurn), cg.IsInCheck && cb.NameWithCheck(cg.CurrentTurn).EndsWith("（將軍）") && !cb.NameWithCheck(cg.CurrentTurn == PlayerSide.Player1 ? PlayerSide.Player2 : PlayerSide.Player1).EndsWith("（將軍）"));
    f += F;
  }
}
