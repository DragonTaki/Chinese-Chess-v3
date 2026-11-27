/* ----- ----- ----- ----- */
// TutorialBoardGeometry.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Drawing;

using Chinese_Chess_v3.Game.Application.Lessons;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.UI.Constants;
using Engine.Mathematics;

namespace Chinese_Chess_v3.Game.UI.Lessons
{
    /// <summary>Canonical real-board geometry; the renderer clips and scales the selected region.</summary>
    internal sealed class TutorialBoardGeometry
    {
        public BoardType BoardType { get; }
        public float DetailScale => 1f;
        public float GridCellSize { get; }
        public Vector2F GridOrigin { get; }
        private readonly Vector2F _size;

        public TutorialBoardGeometry(BoardType kind)
        {
            BoardType = kind;
            Vector2F area;
            switch (kind)
            {
                case BoardType.Full:
                    _size = UILayoutConstants.Board.Size;
                    area = UILayoutConstants.Board.Grid.GridAreaSize;
                    GridCellSize = UILayoutConstants.Board.Grid.CellSize;
                    break;
                case BoardType.HalfCenter:
                    _size = UILayoutConstants.Board.HalfCenter.Size;
                    area = UILayoutConstants.Board.HalfCenter.Grid.GridAreaSize;
                    GridCellSize = UILayoutConstants.Board.HalfCenter.Grid.CellSize;
                    break;
                case BoardType.HalfCross:
                    _size = UILayoutConstants.Board.HalfCross.Size;
                    area = UILayoutConstants.Board.HalfCross.Grid.GridAreaSize;
                    GridCellSize = UILayoutConstants.Board.HalfCross.Grid.CellSize;
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            GridOrigin = new((_size.X - area.X) / 2f, (_size.Y - area.Y) / 2f);
        }

        public RectangleF GetCurrentAbsoluteBounds() => new(0, 0, _size.X, _size.Y);
        public Vector2F Center(LessonSquare square)
        {
            float inset = BoardType == BoardType.HalfCenter ? 0.5f : 0f;
            return new(GridOrigin.X + (square.X + inset) * GridCellSize, GridOrigin.Y + (square.Y + inset) * GridCellSize);
        }

        public RectangleF Crop(LessonRegion region)
        {
            if (BoardType == BoardType.HalfCenter)
            {
                float frameMargin = UILayoutConstants.Board.Grid.LineWidth * 3f;
                return new(GridOrigin.X + region.X0 * GridCellSize - frameMargin,
                    GridOrigin.Y + region.Y0 * GridCellSize - frameMargin,
                    (region.X1 - region.X0 + 1) * GridCellSize + frameMargin * 2,
                    (region.Y1 - region.Y0 + 1) * GridCellSize + frameMargin * 2);
            }
            float margin = UILayoutConstants.Board.Piece.Radius + UILayoutConstants.Board.Piece.GlowMargin;
            return new(GridOrigin.X + region.X0 * GridCellSize - margin,
                GridOrigin.Y + region.Y0 * GridCellSize - margin,
                (region.X1 - region.X0) * GridCellSize + margin * 2,
                (region.Y1 - region.Y0) * GridCellSize + margin * 2);
        }
    }
}
