/* ----- ----- ----- ----- */
// UILessonPageRenderer.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.3
/* ----- ----- ----- ----- */

using System;

using Chinese_Chess_v3.Game.Application.Lessons;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;
using Engine.Diagnostics;
using Engine.Styles;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.UI.Constants;
using Engine.Mathematics;
using Engine.Platform;
using Engine.UI.Core.Renderers;

namespace Chinese_Chess_v3.Game.UI.Lessons
{
    public sealed class UILessonPageRenderer : UIContainerRenderer<UILessonPage, UILessonPageHandler, UILessonPageRenderer>
    {
        private readonly TutorialBoardArt.ClassicBoard _classic = new();
        private readonly TutorialBoardArt.HalfCenterBoard _halfCenter = new();
        private readonly TutorialBoardArt.HalfCrossBoard _halfCross = new();

        public override void OnRender(IGraphics g, UILessonPage element)
        {
            if (element.PageLayout == LessonLayout.InsetFrame)
                FrameStyles.Of(DebugOptions.MenuFrameStyle).Draw(g, element.GetCurrentAbsoluteBounds(),
                    UIMainMenuRenderer.PanelFrameColor, null);
            base.OnRender(g, element);
            var title = element.TitleLabel.GetCurrentAbsoluteBounds().ToRectangleF();
            using var titlePen = GraphicsBackend.Factory.CreatePen(element.TitleAccent, UILayoutConstants.Lessons.TitleUnderlineWidth);
            g.DrawLine(titlePen, title.Left, title.Bottom, title.Right, title.Bottom);
            g.SetClip(element.ScrollContainer.AbsViewportBounds);
            try
            {
                using var divider = GraphicsBackend.Factory.CreatePen(UIPalette.LessonFrameBorder, UILayoutConstants.Lessons.DividerWidth);
                foreach (var section in element.Sections)
                {
                    var heading = section.Children[0].GetCurrentAbsoluteBounds().ToRectangleF();
                    g.DrawLine(divider, heading.Left, heading.Bottom, heading.Right, heading.Bottom);
                }
            }
            finally { g.ResetClip(); }
            if (element.Handler.Presenter.Lesson != null)
                DrawScene(g, element);
            foreach (var button in element.FixedButtons)
            {
                if (!button.DisableRender)
                    button.Style.Draw(g, button.Text, button.GetCurrentAbsolutePosition(), button.Size);
            }
        }

        private void DrawScene(IGraphics g, UILessonPage element)
        {
            var playback = element.Handler.Presenter.Playback;
            var scene = playback.Scene;
            var geometry = new TutorialBoardGeometry(scene.BoardKind);
            var crop = geometry.Crop(scene.Region);
            var available = element.BoardSlot.GetCurrentAbsoluteBounds();
            if (available.Width <= 0 || available.Height <= 0) return;
            float scale = Math.Min(available.Width / crop.Width, available.Height / crop.Height);
            float left = available.X + (available.Width - crop.Width * scale) / 2f;
            float top = available.Y + (available.Height - crop.Height * scale) / 2f;
            g.SetClip(new(left, top, crop.Width * scale, crop.Height * scale));
            try
            {
                g.PushTransform(scale, left - crop.Left * scale, top - crop.Top * scale);
                try
                {
                    _classic.Draw(g, geometry);
                    _halfCenter.Draw(g, geometry);
                    _halfCross.Draw(g, geometry);
                    var state = playback.Snapshot;
                    foreach (var square in state.Highlights) DrawRing(g, geometry.Center(square), PieceSettings.GlowColor);
                    foreach (var square in state.LegalTargets) DrawRing(g, geometry.Center(square), PieceSettings.LegalMoveRingColor);
                    foreach (var piece in state.Pieces) DrawPiece(g, geometry.Center(piece.Position), piece);
                }
                finally { g.PopTransform(); }
            }
            finally { g.ResetClip(); }
        }

        private static void DrawRing(IGraphics g, Vector2F center, System.Drawing.Color color)
        {
            float width = UILayoutConstants.Board.Piece.GlowMargin;
            float radius = UILayoutConstants.Board.Piece.Radius + width / 2f;
            using var pen = GraphicsBackend.Factory.CreatePen(color, width);
            g.DrawEllipse(pen, center.X - radius, center.Y - radius, radius * 2, radius * 2);
        }

        /// <summary>The disc, back, border and lettering from UIPieceRenderer, at its authored scale.</summary>
        private static void DrawPiece(IGraphics g, Vector2F center, LessonPiece piece)
        {
            float radius = UILayoutConstants.Board.Piece.Radius;
            float outerRadius = radius - UILayoutConstants.Board.Piece.OuterMargin;
            if (!piece.FaceUp)
            {
                g.FillEllipse(PieceSettings.FaceDownBackgroundBrush, center.X - radius, center.Y - radius, radius * 2, radius * 2);
                using var backPen = GraphicsBackend.Factory.CreatePen(PieceSettings.FaceDownOutlineColor,
                    UILayoutConstants.Board.Piece.FaceDownOutlineWidth);
                g.DrawEllipse(backPen, center.X - outerRadius, center.Y - outerRadius, outerRadius * 2, outerRadius * 2);
                return;
            }
            bool isRed = piece.Color == PieceColor.Red;
            var fill = isRed ? PieceSettings.RedBackgroundBrush : PieceSettings.BlackBackgroundBrush;
            g.FillEllipse(fill, center.X - radius, center.Y - radius, radius * 2, radius * 2);
            using var outline = GraphicsBackend.Factory.CreatePen(isRed ? PieceSettings.RedOutlineColor : PieceSettings.BlackOutlineColor,
                isRed ? UILayoutConstants.Board.Piece.RedOutlineWidth : UILayoutConstants.Board.Piece.BlackOutlineWidth);
            g.DrawEllipse(outline, center.X - outerRadius, center.Y - outerRadius, outerRadius * 2, outerRadius * 2);
            string label = PieceConstants.GetPieceText(piece.Type, piece.Color);
            var textSize = g.MeasureString(label, PieceSettings.Font);
            g.DrawString(label, PieceSettings.Font, isRed ? PieceSettings.RedTextBrush : PieceSettings.BlackTextBrush,
                center.X - textSize.Width / 2, center.Y - textSize.Height / 2);
        }

        internal void DisposeArt()
        {
            _classic.Dispose();
            _halfCenter.Dispose();
            _halfCross.Dispose();
        }
    }
}
