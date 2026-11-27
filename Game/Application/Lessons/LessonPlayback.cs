/* ----- ----- ----- ----- */
// LessonPlayback.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;
using System.Linq;

namespace Chinese_Chess_v3.Game.Application.Lessons
{
    public sealed class LessonPlayback
    {
        private double _elapsed;
        public LessonScene Scene { get; private set; }
        public int FrameIndex { get; private set; }
        public bool IsPlaying { get; private set; } = true;
        public bool CanPrevious => Scene != null && FrameIndex > 0;
        public bool CanNext => Scene != null && FrameIndex < Scene.Frames.Length;

        public void SetScene(LessonScene scene)
        {
            Scene = scene ?? throw new ArgumentNullException(nameof(scene));
            FrameIndex = 0;
            _elapsed = 0;
        }

        public void TogglePlay()
        {
            IsPlaying = !IsPlaying;
            _elapsed = 0;
        }

        public void Previous()
        {
            if (CanPrevious) FrameIndex--;
            _elapsed = 0;
        }

        public void Next()
        {
            if (CanNext) FrameIndex++;
            _elapsed = 0;
        }

        public void Tick(double seconds)
        {
            if (!double.IsFinite(seconds) || seconds < 0) throw new ArgumentOutOfRangeException(nameof(seconds));
            if (!IsPlaying || Scene == null) return;
            _elapsed += seconds;
            if (_elapsed < Scene.FrameInterval) return;
            long steps = (long)Math.Min(_elapsed / Scene.FrameInterval, long.MaxValue);
            _elapsed %= Scene.FrameInterval;
            FrameIndex = (int)((FrameIndex + steps % (Scene.Frames.Length + 1)) % (Scene.Frames.Length + 1));
        }

        public LessonSnapshot Snapshot => AtFrame(Scene, FrameIndex);

        public static LessonSnapshot AtFrame(LessonScene scene, int frameIndex)
        {
            ArgumentNullException.ThrowIfNull(scene);
            if (frameIndex < 0 || frameIndex > scene.Frames.Length) throw new ArgumentOutOfRangeException(nameof(frameIndex));
            var pieces = scene.Pieces.ToDictionary(piece => piece.Id, StringComparer.Ordinal);
            var highlights = Array.Empty<LessonSquare>();
            var targets = Array.Empty<LessonSquare>();
            string caption = scene.CaptionKey;
            foreach (var frame in scene.Frames.Take(frameIndex))
            {
                if (frame.Kind == LessonStepKind.Move)
                {
                    var piece = pieces[frame.PieceId];
                    if (frame.CaptureId != null) pieces.Remove(frame.CaptureId);
                    pieces[frame.PieceId] = piece with { Position = frame.To, FaceUp = piece.FaceUp || scene.IsJieqi };
                }
                else if (frame.Kind == LessonStepKind.Flip)
                    pieces[frame.PieceId] = pieces[frame.PieceId] with { FaceUp = true };
                highlights = frame.Highlights;
                targets = frame.LegalTargets;
                caption = frame.CaptionKey;
            }
            return new(pieces.Values.ToArray(), highlights, targets, caption);
        }
    }
}
