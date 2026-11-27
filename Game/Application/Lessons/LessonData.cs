/* ----- ----- ----- ----- */
// LessonData.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;

using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;

namespace Chinese_Chess_v3.Game.Application.Lessons
{
    public sealed record LessonData
    {
        public required string Id { get; init; }
        public required LessonSection[] Sections { get; init; }
    }

    public sealed record LessonSection
    {
        public required string Id { get; init; }
        public required string HeadingKey { get; init; }
        public required string TextKey { get; init; }
        public required LessonScene Scene { get; init; }
    }

    public sealed record LessonRegion
    {
        public required int X0 { get; init; }
        public required int Y0 { get; init; }
        public required int X1 { get; init; }
        public required int Y1 { get; init; }
        public bool Contains(LessonSquare square) => square.X >= X0 && square.X <= X1 && square.Y >= Y0 && square.Y <= Y1;
    }

    public sealed record LessonSquare
    {
        public required int X { get; init; }
        public required int Y { get; init; }
    }

    public sealed record LessonPiece
    {
        public required string Id { get; init; }
        public required PieceType Type { get; init; }
        public required PieceColor Color { get; init; }
        public required LessonSquare Position { get; init; }
        public required bool FaceUp { get; init; }
    }

    public sealed record LessonScene
    {
        public required BoardType BoardKind { get; init; }
        public bool IsJieqi { get; init; }
        public required LessonRegion Region { get; init; }
        public required LessonPiece[] Pieces { get; init; }
        public required LessonFrame[] Frames { get; init; }
        public required double FrameInterval { get; init; }
        public required string CaptionKey { get; init; }
    }

    public enum LessonStepKind { Move, Flip, Highlight }

    public sealed record LessonFrame
    {
        public required LessonStepKind Kind { get; init; }
        public string PieceId { get; init; }
        public LessonSquare From { get; init; }
        public LessonSquare To { get; init; }
        public string CaptureId { get; init; }
        public LessonSquare[] Highlights { get; init; } = Array.Empty<LessonSquare>();
        public LessonSquare[] LegalTargets { get; init; } = Array.Empty<LessonSquare>();
        public required string CaptionKey { get; init; }
    }

    /// <summary>Frame zero is the initial scene; subsequent frames apply steps cumulatively.</summary>
    public sealed record LessonSnapshot(IReadOnlyList<LessonPiece> Pieces, IReadOnlyList<LessonSquare> Highlights,
        IReadOnlyList<LessonSquare> LegalTargets, string CaptionKey);
}
