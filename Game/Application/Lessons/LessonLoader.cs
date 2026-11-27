/* ----- ----- ----- ----- */
// LessonLoader.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;

namespace Chinese_Chess_v3.Game.Application.Lessons
{
    /// <summary>Strict tutorial data validation, including Full-board moves through the Core rules.</summary>
    public static class LessonLoader
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        };

        public static LessonData LoadFile(string path, string expectedId, Func<string, bool> hasText = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            try
            {
                return Parse(File.ReadAllText(path), expectedId, hasText);
            }
            catch (Exception error) when (error is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw new InvalidDataException($"Tutorial '{path}': {error.Message}", error);
            }
        }

        public static IReadOnlyList<LessonData> LoadAll(string folder, Func<string, bool> hasText = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folder);
            var items = HelpCatalog.Lessons.Concat(HelpCatalog.ModeIntroductions).ToArray();
            var knownIds = items.Select(item => item.ContentId).ToHashSet(StringComparer.Ordinal);
            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
                Require(knownIds.Contains(Path.GetFileNameWithoutExtension(path)), $"Unknown tutorial id in '{path}'");
            return Array.AsReadOnly(items.Select(item => LoadFile(Path.Combine(folder, item.ContentId + ".json"),
                item.ContentId, hasText)).ToArray());
        }

        public static LessonData Parse(string json, string expectedId, Func<string, bool> hasText = null)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentException.ThrowIfNullOrWhiteSpace(expectedId);
            LessonData lesson;
            try { lesson = JsonSerializer.Deserialize<LessonData>(json, Options); }
            catch (JsonException error) { throw new InvalidDataException($"Invalid tutorial JSON: {error.Message}", error); }
            Require(lesson != null && lesson.Id == expectedId, $"Expected tutorial id '{expectedId}'");
            Require(HelpCatalog.Lessons.Concat(HelpCatalog.ModeIntroductions).Any(item => item.ContentId == lesson.Id),
                $"Unknown tutorial id '{lesson.Id}'");
            Require(lesson.Sections != null && lesson.Sections.Length > 0, "Sections must not be empty");
            var sectionIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var section in lesson.Sections)
            {
                Require(section != null && !string.IsNullOrWhiteSpace(section.Id) && sectionIds.Add(section.Id), "Invalid or duplicate section id");
                string context = $"{lesson.Id}/{section.Id}";
                Text(section.HeadingKey, context, hasText);
                Text(section.TextKey, context, hasText);
                ValidateScene(section.Scene, context, hasText);
            }
            return lesson;
        }

        private static void ValidateScene(LessonScene scene, string context, Func<string, bool> hasText)
        {
            Require(scene != null, $"{context}: scene is required");
            Require(Enum.IsDefined(scene.BoardKind), $"{context}: unknown board kind");
            Require(!scene.IsJieqi || scene.BoardKind == BoardType.Full, $"{context}: Jieqi requires a Full board");
            var board = new Board(scene.BoardKind, isJieqi: scene.IsJieqi);
            var region = scene.Region;
            Require(region != null && region.X0 >= 0 && region.Y0 >= 0 && region.X1 >= region.X0 && region.Y1 >= region.Y0
                && region.X1 < board.Columns && region.Y1 < board.Rows, $"{context}: invalid board region");
            Require(double.IsFinite(scene.FrameInterval) && scene.FrameInterval > 0, $"{context}: frame interval must be positive and finite");
            Text(scene.CaptionKey, context, hasText);
            Require(scene.Pieces != null && scene.Frames != null, $"{context}: pieces and frames are required");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var squares = new HashSet<LessonSquare>();
            foreach (var piece in scene.Pieces)
            {
                Require(piece != null && !string.IsNullOrWhiteSpace(piece.Id) && ids.Add(piece.Id), $"{context}: invalid or duplicate piece id");
                Require(piece.Type >= PieceType.General && piece.Type <= PieceType.Soldier, $"{context}: unknown piece type '{piece.Type}'");
                Require(piece.Color is PieceColor.Red or PieceColor.Black, $"{context}: invalid piece colour");
                Square(piece.Position, region, context);
                Require(squares.Add(piece.Position), $"{context}: pieces overlap at {piece.Position}");
                Require(scene.BoardKind != BoardType.Full || piece.FaceUp || scene.IsJieqi, $"{context}: hidden Full-board pieces require Jieqi");
            }
            var state = scene.Pieces.ToDictionary(piece => piece.Id, StringComparer.Ordinal);
            var firstMove = scene.Frames.FirstOrDefault(frame => frame?.Kind == LessonStepKind.Move);
            var firstColor = scene.Pieces.FirstOrDefault(piece => piece.Id == firstMove?.PieceId)?.Color ?? PieceColor.Red;
            for (int index = 0; index < scene.Frames.Length; index++)
            {
                string frameContext = $"{context}/frame {index + 1}";
                var frame = scene.Frames[index];
                Require(frame != null && Enum.IsDefined(frame.Kind), $"{frameContext}: unknown frame kind");
                Text(frame.CaptionKey, frameContext, hasText);
                Require(frame.Highlights != null && frame.LegalTargets != null, $"{frameContext}: highlight lists must not be null");
                foreach (var square in frame.Highlights.Concat(frame.LegalTargets)) Square(square, region, frameContext);
                if (frame.Kind == LessonStepKind.Highlight)
                {
                    Require(frame.PieceId == null && frame.From == null && frame.To == null && frame.CaptureId == null,
                        $"{frameContext}: a highlight must not move or flip a piece");
                    continue;
                }
                Require(frame.PieceId != null && state.ContainsKey(frame.PieceId), $"{frameContext}: unknown or captured piece id '{frame.PieceId}'");
                var moving = state[frame.PieceId];
                if (frame.Kind == LessonStepKind.Flip)
                {
                    Require(!moving.FaceUp && frame.From == null && frame.To == null && frame.CaptureId == null,
                        $"{frameContext}: flip requires a face-down piece and no move coordinates");
                    Require(scene.BoardKind != BoardType.Full, $"{frameContext}: Jieqi reveals as part of moving, not a standalone flip");
                    state[frame.PieceId] = moving with { FaceUp = true };
                    continue;
                }
                Square(frame.From, region, frameContext);
                Square(frame.To, region, frameContext);
                Require(frame.From == moving.Position && frame.From != frame.To, $"{frameContext}: move must start at the piece's occupied square and change it");
                var target = state.Values.FirstOrDefault(piece => piece.Position == frame.To);
                Require(target?.Id == frame.CaptureId, $"{frameContext}: capture id does not match the destination");
                if (scene.BoardKind == BoardType.Full)
                {
                    board.Initialize(state.Values.Select(piece => new PieceInfo(piece.Type, piece.Position.X, piece.Position.Y,
                        piece.Color, piece.Color == firstColor ? PlayerSide.Player1 : PlayerSide.Player2, isFaceUp: piece.FaceUp)).ToList());
                    Require(board.GetPiece(frame.From.X, frame.From.Y).IsValidMove(board, frame.To.X, frame.To.Y),
                        $"{frameContext}: illegal Full-board move for {moving.Type}");
                }
                else Require(moving.FaceUp, $"{frameContext}: hidden half-board pieces cannot move");
                if (target != null) state.Remove(target.Id);
                state[frame.PieceId] = moving with { Position = frame.To, FaceUp = moving.FaceUp || scene.IsJieqi };
            }
        }

        private static void Square(LessonSquare square, LessonRegion region, string context) =>
            Require(square != null && region.Contains(square), $"{context}: coordinate outside scene region");

        private static void Text(string key, string context, Func<string, bool> hasText) =>
            Require(!string.IsNullOrWhiteSpace(key) && (hasText == null || hasText(key)), $"{context}: unknown or missing language key '{key}'");

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
        }
    }
}
