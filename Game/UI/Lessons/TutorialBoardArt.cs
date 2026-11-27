/* ----- ----- ----- ----- */
// TutorialBoardArt.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Drawing;

using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.UI.Boards;
using Chinese_Chess_v3.Game.UI.Constants;
using Engine.GraphicsUtils;
using Engine.Mathematics;
using Engine.Platform;

namespace Chinese_Chess_v3.Game.UI.Lessons
{
    /// <summary>Drawing code from UIBoardRenderer, using its board styles and geometry without a live game.</summary>
    internal static class TutorialBoardArt
    {
        internal sealed class ClassicBoard : IDisposable
        {
            private IPen _boardPen;
            private float _boardPenScale = float.NaN;

            private Vector2F _origin;
            private float _cell;
            private float _scale = 1f;
            private float _lineWidth = UILayoutConstants.Board.Grid.LineWidth;

            public void Draw(IGraphics g, TutorialBoardGeometry element)
            {
                if (element.BoardType != BoardType.Full)
                    return;

                GraphicsHelper.ApplyHighQualitySettings(g);

                _origin = element.GridOrigin;
                _cell = element.GridCellSize;
                _scale = element.DetailScale;
                _lineWidth = UILayoutConstants.Board.Grid.LineWidth * _scale;
                UpdateBoardPen();

                RectangleF fullArea = element.GetCurrentAbsoluteBounds();

                using (IBrush backgroundBrush = UIBoardStyles.CreateBoardBackgroundBrush(fullArea))
                {
                    g.FillRectangle(backgroundBrush, fullArea);
                }

                for (int i = 1; i < BoardConstants.Full.Columns - 1; i++)
                {
                    float x = _origin.X + i * _cell;
                    float y = _origin.Y;
                    g.DrawLine(
                        _boardPen,
                        x,
                        y,
                        x,
                        y + BoardConstants.Full.RiverLineYBlackSide * _cell
                    );
                    g.DrawLine(
                        _boardPen,
                        x,
                        y + BoardConstants.Full.RiverLineYRedSide * _cell,
                        x,
                        y + (BoardConstants.Full.Rows - 1) * _cell
                    );
                }

                for (int i = 1; i < BoardConstants.Full.Rows - 1; i++)
                {
                    float x = _origin.X;
                    float y = _origin.Y + i * _cell;
                    g.DrawLine(
                        _boardPen,
                        x,
                        y,
                        x + (BoardConstants.Full.Columns - 1) * _cell,
                        y
                    );
                }

                DrawPalaces(g, _boardPen);

                DrawPositioningPoints(g, _boardPen);

                DrawOuterFrame(g, _boardPen);
            }

            private void UpdateBoardPen()
            {
                if (_boardPen != null && _boardPenScale == _scale)
                    return;
                _boardPen?.Dispose();
                _boardPen = GraphicsBackend.Factory.CreatePen(Color.Black, _lineWidth);
                _boardPenScale = _scale;
            }

            private void DrawPalaces(IGraphics g, IPen pen)
            {
                float x1 = _origin.X + BoardConstants.Full.PalaceXRange.MinX * _cell;
                float y1 = _origin.Y + BoardConstants.Full.BlackPalaceYRange.MinY * _cell;
                float x2 = _origin.X + BoardConstants.Full.PalaceXRange.MaxX * _cell;
                float y2 = _origin.Y + BoardConstants.Full.BlackPalaceYRange.MaxY * _cell;

                g.DrawLine(pen, x1, y1, x2, y2);
                g.DrawLine(pen, x2, y1, x1, y2);

                float x3 = _origin.X + BoardConstants.Full.PalaceXRange.MinX * _cell;
                float y3 = _origin.Y + BoardConstants.Full.RedPalaceYRange.MinY * _cell;
                float x4 = _origin.X + BoardConstants.Full.PalaceXRange.MaxX * _cell;
                float y4 = _origin.Y + BoardConstants.Full.RedPalaceYRange.MaxY * _cell;

                g.DrawLine(pen, x3, y3, x4, y4);
                g.DrawLine(pen, x4, y3, x3, y4);
            }

            private void DrawPositioningPoints(IGraphics g, IPen pen)
            {
                int[] soldierCols = { 0, 2, 4, 6, 8 };
                foreach (int col in soldierCols)
                {
                    DrawCorner(g, col, 3, pen);
                    DrawCorner(g, col, 6, pen);
                }

                int[] cannonCols = { 1, 7 };
                foreach (int col in cannonCols)
                {
                    DrawCorner(g, col, 2, pen);
                    DrawCorner(g, col, 7, pen);
                }
            }

            void DrawCorner(IGraphics g, int x, int y, IPen pen)
            {
                float cx = _origin.X + x * _cell;
                float cy = _origin.Y + y * _cell;

                float cornerLength = UILayoutConstants.Board.Grid.MarkLength * _scale;
                float gap = UILayoutConstants.Board.Grid.MarkGap * _scale;

                bool leftEdge = x == 0;
                bool rightEdge = x == BoardConstants.Full.Columns - 1;

                if (!leftEdge)
                {
                    g.DrawLine(pen, cx - gap - cornerLength, cy - gap, cx - gap, cy - gap);
                    g.DrawLine(pen, cx - gap, cy - gap - cornerLength, cx - gap, cy - gap);
                }

                if (!rightEdge)
                {
                    g.DrawLine(pen, cx + gap, cy - gap, cx + gap + cornerLength, cy - gap);
                    g.DrawLine(pen, cx + gap, cy - gap - cornerLength, cx + gap, cy - gap);
                }

                if (!leftEdge)
                {
                    g.DrawLine(pen, cx - gap - cornerLength, cy + gap, cx - gap, cy + gap);
                    g.DrawLine(pen, cx - gap, cy + gap, cx - gap, cy + gap + cornerLength);
                }

                if (!rightEdge)
                {
                    g.DrawLine(pen, cx + gap, cy + gap, cx + gap + cornerLength, cy + gap);
                    g.DrawLine(pen, cx + gap, cy + gap, cx + gap, cy + gap + cornerLength);
                }
            }

            private void DrawOuterFrame(IGraphics g, IPen pen)
            {
                float gap1 = 0.0f;
                float gap2 = _lineWidth * 2;
                float boardWidthPx = (BoardConstants.Full.Columns - 1) * _cell;
                float boardHeightPx = (BoardConstants.Full.Rows - 1) * _cell;

                RectangleF outerRect1 = new RectangleF(
                    _origin.X - gap1 - _lineWidth / 2,
                    _origin.Y - gap1 - _lineWidth / 2,
                    boardWidthPx + 2 * gap1 + _lineWidth,
                    boardHeightPx + 2 * gap1 + _lineWidth
                );

                RectangleF outerRect2 = new RectangleF(
                    _origin.X - gap2 - _lineWidth / 2,
                    _origin.Y - gap2 - _lineWidth / 2,
                    boardWidthPx + 2 * gap2 + _lineWidth,
                    boardHeightPx + 2 * gap2 + _lineWidth
                );

                g.DrawRectangle(pen, outerRect1);
                g.DrawRectangle(pen, outerRect2);
            }
            public void Dispose() => _boardPen?.Dispose();
        }

        internal sealed class HalfCenterBoard : IDisposable
        {
            private IPen _boardPen;
            private float _boardPenScale = float.NaN;

            public void Draw(IGraphics g, TutorialBoardGeometry element)
            {
                if (element.BoardType != BoardType.HalfCenter)
                    return;

                GraphicsHelper.ApplyHighQualitySettings(g);

                Vector2F origin = element.GridOrigin;
                float cell = element.GridCellSize;
                float scale = element.DetailScale;
                float lineWidth = UILayoutConstants.Board.Grid.LineWidth * scale;
                UpdateBoardPen(scale, lineWidth);

                RectangleF fullArea = element.GetCurrentAbsoluteBounds();
                using (IBrush backgroundBrush = UIBoardStyles.CreateBoardBackgroundBrush(fullArea))
                {
                    g.FillRectangle(backgroundBrush, fullArea);
                }

                int columns = BoardConstants.HalfCenter.Columns;
                int rows = BoardConstants.HalfCenter.Rows;
                float width = columns * cell;
                float height = rows * cell;

                for (int i = 1; i < columns; i++)
                {
                    float x = origin.X + i * cell;
                    g.DrawLine(_boardPen, x, origin.Y, x, origin.Y + height);
                }
                for (int j = 1; j < rows; j++)
                {
                    float y = origin.Y + j * cell;
                    g.DrawLine(_boardPen, origin.X, y, origin.X + width, y);
                }

                float gap = lineWidth * 2;
                g.DrawRectangle(_boardPen, new RectangleF(
                    origin.X - lineWidth / 2, origin.Y - lineWidth / 2,
                    width + lineWidth, height + lineWidth));
                g.DrawRectangle(_boardPen, new RectangleF(
                    origin.X - gap - lineWidth / 2, origin.Y - gap - lineWidth / 2,
                    width + 2 * gap + lineWidth, height + 2 * gap + lineWidth));
            }

            private void UpdateBoardPen(float scale, float lineWidth)
            {
                if (_boardPen != null && _boardPenScale == scale)
                    return;
                _boardPen?.Dispose();
                _boardPen = GraphicsBackend.Factory.CreatePen(Color.Black, lineWidth);
                _boardPenScale = scale;
            }
            public void Dispose() => _boardPen?.Dispose();
        }

        internal sealed class HalfCrossBoard : IDisposable
        {
            private IPen _boardPen;
            private float _boardPenScale = float.NaN;

            public void Draw(IGraphics g, TutorialBoardGeometry element)
            {
                if (element.BoardType != BoardType.HalfCross)
                    return;

                GraphicsHelper.ApplyHighQualitySettings(g);

                Vector2F origin = element.GridOrigin;
                float cell = element.GridCellSize;
                float scale = element.DetailScale;
                float lineWidth = UILayoutConstants.Board.Grid.LineWidth * scale;
                if (_boardPen == null || _boardPenScale != scale)
                {
                    _boardPen?.Dispose();
                    _boardPen = GraphicsBackend.Factory.CreatePen(Color.Black, lineWidth);
                    _boardPenScale = scale;
                }

                RectangleF fullArea = element.GetCurrentAbsoluteBounds();
                using (IBrush backgroundBrush = UIBoardStyles.CreateBoardBackgroundBrush(fullArea))
                {
                    g.FillRectangle(backgroundBrush, fullArea);
                }

                int columns = BoardConstants.HalfCross.Columns;
                int rows = BoardConstants.HalfCross.Rows;
                float width = (columns - 1) * cell;
                float height = (rows - 1) * cell;

                for (int i = 1; i < columns - 1; i++)
                {
                    float x = origin.X + i * cell;
                    g.DrawLine(_boardPen, x, origin.Y, x, origin.Y + height);
                }
                for (int j = 1; j < rows - 1; j++)
                {
                    float y = origin.Y + j * cell;
                    g.DrawLine(_boardPen, origin.X, y, origin.X + width, y);
                }

                float gap = lineWidth * 2;
                g.DrawRectangle(_boardPen, new RectangleF(
                    origin.X - lineWidth / 2, origin.Y - lineWidth / 2,
                    width + lineWidth, height + lineWidth));
                g.DrawRectangle(_boardPen, new RectangleF(
                    origin.X - gap - lineWidth / 2, origin.Y - gap - lineWidth / 2,
                    width + 2 * gap + lineWidth, height + 2 * gap + lineWidth));
            }
            public void Dispose() => _boardPen?.Dispose();
        }
    }
}
