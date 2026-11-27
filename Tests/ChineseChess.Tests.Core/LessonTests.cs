/* ----- ----- ----- ----- */
// LessonTests.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.1
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Application.Lessons;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Core.Boards;
using Chinese_Chess_v3.Game.Core.Pieces;
using Chinese_Chess_v3.Game.Core.Players;
using Engine.Localization;
using Xunit;

namespace ChineseChess.Tests.Lessons
{
    [CollectionDefinition("Lesson localization", DisableParallelization = true)]
    public sealed class LessonLocalizationCollection { }

    [Collection("Lesson localization")]
    public sealed class LessonTests
    {
        private static string AssetFolder
        {
            get
            {
                foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
                    {
                        string folder = Path.Combine(directory.FullName, "Assets", "Tutorial");
                        if (Directory.Exists(folder)) return folder;
                    }
                throw new DirectoryNotFoundException("Cannot locate the shipped tutorial assets");
            }
        }

        private static IReadOnlyDictionary<string, string> Texts => JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(AssetFolder, "..", "Lang", "zh-TW.json")),
            new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip });

        private static IReadOnlyList<LessonData> Shipped()
        {
            var texts = Texts;
            return LessonLoader.LoadAll(AssetFolder, texts.ContainsKey);
        }

        [Fact]
        public void EveryCatalogEntryHasOneValidatedLessonAndLocalizedSections()
        {
            var lessons = Shipped();
            Assert.Equal(11, lessons.Count);
            Assert.Equal(HelpCatalog.Lessons.Concat(HelpCatalog.ModeIntroductions).Select(item => item.ContentId), lessons.Select(lesson => lesson.Id));
            Assert.Equal(11, Directory.GetFiles(AssetFolder, "*.json").Length);
            foreach (var lesson in lessons)
            {
                Assert.NotEmpty(lesson.Sections);
                foreach (var section in lesson.Sections)
                {
                    Assert.True(Texts.ContainsKey(section.HeadingKey));
                    Assert.True(Texts.ContainsKey(section.TextKey));
                    for (int frame = 0; frame <= section.Scene.Frames.Length; frame++)
                    {
                        var snapshot = LessonPlayback.AtFrame(section.Scene, frame);
                        Assert.All(snapshot.Pieces, piece => Assert.True(section.Scene.Region.Contains(piece.Position)));
                        Assert.Equal(snapshot.Pieces.Count, snapshot.Pieces.Select(piece => piece.Position).Distinct().Count());
                        Assert.True(Texts.ContainsKey(snapshot.CaptionKey));
                    }
                }
            }
        }

        [Fact]
        public void EveryFullBoardMoveIsLegalInItsPrecedingFrameState()
        {
            int checkedMoves = 0;
            foreach (var scene in Shipped().SelectMany(lesson => lesson.Sections).Select(section => section.Scene))
                for (int index = 0; index < scene.Frames.Length; index++)
                {
                    var frame = scene.Frames[index];
                    if (frame.Kind != LessonStepKind.Move) continue;
                    var state = LessonPlayback.AtFrame(scene, index);
                    var moving = Assert.Single(state.Pieces, piece => piece.Id == frame.PieceId);
                    Assert.Equal(moving.Position, frame.From);
                    var target = state.Pieces.SingleOrDefault(piece => piece.Position == frame.To);
                    Assert.Equal(target?.Id, frame.CaptureId);
                    if (scene.BoardKind != BoardType.Full) continue;
                    var firstMove = scene.Frames.First(step => step.Kind == LessonStepKind.Move);
                    var firstColor = scene.Pieces.Single(piece => piece.Id == firstMove.PieceId).Color;
                    var board = new Board(BoardType.Full, isJieqi: scene.IsJieqi);
                    board.Initialize(state.Pieces.Select(piece => new PieceInfo(piece.Type, piece.Position.X, piece.Position.Y, piece.Color,
                        piece.Color == firstColor ? PlayerSide.Player1 : PlayerSide.Player2, isFaceUp: piece.FaceUp)).ToList());
                    Assert.True(board.GetPiece(frame.From.X, frame.From.Y).IsValidMove(board, frame.To.X, frame.To.Y),
                        $"Illegal tutorial move {frame.PieceId} in frame {index + 1}");
                    checkedMoves++;
                }
            Assert.True(checkedMoves > 20);
        }

        [Fact]
        public void InvalidCoordinatesOverlapsIdsMovesAndKeysHaveClearErrors()
        {
            void Reject(Action<JsonObject> corrupt, string expected)
            {
                var data = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetFolder, "rook-horse-cannon.json"))).AsObject();
                corrupt(data);
                var error = Assert.Throws<InvalidDataException>(() => LessonLoader.Parse(data.ToJsonString(), "rook-horse-cannon", Texts.ContainsKey));
                Assert.Contains(expected, error.Message);
            }
            JsonObject Scene(JsonObject lesson) => lesson["sections"][0]["scene"].AsObject();
            Reject(lesson => Scene(lesson)["region"]["x1"] = 20, "invalid board region");
            Reject(lesson => Scene(lesson)["pieces"][0]["position"]["x"] = 8, "coordinate outside");
            Reject(lesson => Scene(lesson)["pieces"].AsArray().Add(Scene(lesson)["pieces"][0].DeepClone()), "duplicate piece id");
            Reject(lesson =>
            {
                var duplicate = Scene(lesson)["pieces"][0].DeepClone();
                duplicate["id"] = "other";
                Scene(lesson)["pieces"].AsArray().Add(duplicate);
            }, "pieces overlap");
            Reject(lesson => Scene(lesson)["frames"][0]["pieceId"] = "missing", "unknown or captured piece id");
            Reject(lesson => Scene(lesson)["frames"][0]["from"]["y"] = 6, "occupied square");
            Reject(lesson => Scene(lesson)["frames"][0]["to"]["x"] = 2, "illegal Full-board move");
            Reject(lesson => Scene(lesson)["frames"][0]["captureId"] = "missing", "capture id");
            Reject(lesson => Scene(lesson)["frameInterval"] = 0, "frame interval");
            Reject(lesson => lesson["sections"][0]["textKey"] = "missing", "language key");
            Reject(lesson => lesson["id"] = "unknown", "Expected tutorial id");
            Reject(lesson => Scene(lesson)["boardKind"] = "Unknown", "Invalid tutorial JSON");
            Reject(lesson => Scene(lesson)["pieces"][0]["type"] = "Shadow", "unknown piece type");
            Reject(lesson => Scene(lesson)["frames"][0]["kind"] = "Unknown", "Invalid tutorial JSON");
        }

        [Fact]
        public void CapturedIdsCannotBeUsedAgainAndFlipsRequireHiddenPieces()
        {
            var data = JsonNode.Parse(File.ReadAllText(Path.Combine(AssetFolder, "dark-half.json")));
            var frames = data["sections"][0]["scene"]["frames"].AsArray();
            frames.Add(new JsonObject { ["kind"] = "Flip", ["pieceId"] = "black", ["captionKey"] = "test.caption" });
            Assert.Contains("unknown or captured", Assert.Throws<InvalidDataException>(() =>
                LessonLoader.Parse(data.ToJsonString(), "dark-half")).Message);
            frames.RemoveAt(frames.Count - 1);
            frames.Insert(1, frames[0].DeepClone());
            Assert.Contains("face-down", Assert.Throws<InvalidDataException>(() => LessonLoader.Parse(data.ToJsonString(), "dark-half")).Message);
        }

        [Fact]
        public void ScrollUsesTheReferenceLineAndSelectsAShortFinalSectionAtTheEnd()
        {
            float[] headings = { 0, 170, 420 };
            Assert.Equal(0, LessonPresenter.ActiveSection(headings, -20));
            Assert.Equal(0, LessonPresenter.ActiveSection(headings, 169));
            Assert.Equal(1, LessonPresenter.ActiveSection(headings, 170));
            Assert.Equal(1, LessonPresenter.ActiveSection(headings, 419));
            Assert.Equal(2, LessonPresenter.ActiveSection(headings, 420));
            Assert.Equal(2, LessonPresenter.ActiveSection(headings, 800));
            Assert.Equal(0, LessonPresenter.ActiveSection(headings, 99, 70));
            Assert.Equal(1, LessonPresenter.ActiveSection(headings, 100, 70));
            Assert.Equal(1, LessonPresenter.ActiveSection(headings, 210, 70));
            Assert.Equal(2, LessonPresenter.ActiveSection(headings, 210, 70, atEnd: true));
            Assert.Equal(1, LessonPresenter.ActiveSection(headings, 209, 70));
            Assert.Equal(0, LessonPresenter.ActiveSection(new float[] { 0 }, 0, 70, atEnd: true));
            Assert.Throws<ArgumentException>(() => LessonPresenter.ActiveSection(new float[] { 20, 10 }, 5));
            Assert.Throws<ArgumentException>(() => LessonPresenter.ActiveSection(headings, 0, float.NaN));
            Assert.Throws<ArgumentException>(() => LessonPresenter.ActiveSection(headings, 0, -1));
            Assert.Throws<ArgumentException>(() => LessonPresenter.ActiveSection(new float[] { 0, float.NaN }, 5, atEnd: true));
        }

        [Fact]
        public void SectionSwitchResetsFrameButKeepsPlaybackState()
        {
            Lang.Use("zh-TW", Texts);
            var presenter = new LessonPresenter(new FakeNavigator(), AssetFolder);
            presenter.Open(HelpMenuId.RookHorseCannon);
            presenter.Playback.TogglePlay();
            presenter.Playback.Next();
            Assert.Equal(1, presenter.Playback.FrameIndex);
            presenter.LinkScroll(new float[] { 0, 200, 400, 600 }, 200);
            Assert.Equal(1, presenter.SectionIndex);
            Assert.Same(presenter.Lesson.Sections[1].Scene, presenter.Playback.Scene);
            Assert.Equal(0, presenter.Playback.FrameIndex);
            Assert.False(presenter.Playback.IsPlaying);
            presenter.Playback.TogglePlay();
            presenter.Playback.Next();
            presenter.LinkScroll(new float[] { 0, 200, 400, 600 }, 400);
            Assert.True(presenter.Playback.IsPlaying);
            Assert.Equal(0, presenter.Playback.FrameIndex);
            presenter.LinkScroll(new float[] { 0, 200, 400, 600 }, 410, 70, atEnd: true);
            Assert.Equal(3, presenter.SectionIndex);
            Assert.Same(presenter.Lesson.Sections[3].Scene, presenter.Playback.Scene);
            presenter.LinkScroll(new float[] { 0, 200, 400, 600 }, 409, 70);
            Assert.Equal(2, presenter.SectionIndex);
        }

        [Fact]
        public void PlaybackLoopsAndManualControlsStopAtSceneEnds()
        {
            var scene = Shipped().Single(lesson => lesson.Id == "rook-horse-cannon").Sections[0].Scene;
            var playback = new LessonPlayback();
            playback.SetScene(scene);
            Assert.False(playback.CanPrevious);
            playback.Previous();
            Assert.Equal(0, playback.FrameIndex);
            playback.Next();
            Assert.False(playback.CanNext);
            playback.Next();
            Assert.Equal(1, playback.FrameIndex);
            playback.Tick(scene.FrameInterval);
            Assert.Equal(0, playback.FrameIndex);
            playback.TogglePlay();
            playback.Tick(scene.FrameInterval * 10);
            Assert.Equal(0, playback.FrameIndex);
            playback.Next();
            playback.Previous();
            Assert.Equal(0, playback.FrameIndex);
            Assert.Throws<ArgumentOutOfRangeException>(() => playback.Tick(double.NaN));
        }

        [Fact]
        public void ChapterButtonsStayInsideTheirTabAndBackRestoresThatTab()
        {
            Lang.Use("zh-TW", Texts);
            var navigator = new FakeNavigator();
            var presenter = new LessonPresenter(navigator, AssetFolder);
            var help = new HelpMenuPresenter();
            help.ContentRequested += presenter.Open;
            presenter.BackRequested += tab => { help.Open(); help.SelectTab((int)tab); };
            foreach (var tab in new[] { HelpMenuTab.Lessons, HelpMenuTab.ModeIntroductions })
            {
                help.Open();
                help.SelectTab((int)tab);
                var expected = tab == HelpMenuTab.Lessons ? HelpCatalog.Lessons : HelpCatalog.ModeIntroductions;
                help.Model.Entries[0].Action();
                Assert.Equal(ScreenId.Lesson, navigator.Current);
                Assert.False(presenter.CanPreviousChapter);
                presenter.PreviousChapter();
                Assert.Equal(expected[0].ContentId, presenter.Lesson.Id);
                for (int index = 0; index < expected.Count; index++)
                {
                    Assert.Equal(expected[index].ContentId, presenter.Lesson.Id);
                    Assert.Equal(index > 0, presenter.CanPreviousChapter);
                    Assert.Equal(index + 1 < expected.Count, presenter.CanNextChapter);
                    presenter.NextChapter();
                }
                Assert.Equal(expected[^1].ContentId, presenter.Lesson.Id);
                presenter.PreviousChapter();
                Assert.Equal(expected[^2].ContentId, presenter.Lesson.Id);
                presenter.Back();
                Assert.Equal(ScreenId.MainMenu, navigator.Current);
                Assert.Equal(tab, help.Tab);
            }
        }

        [Fact]
        public void JieqiRevealsAfterMovingWithoutMutatingItsInitialScene()
        {
            var scene = Shipped().Single(lesson => lesson.Id == "jieqi").Sections[1].Scene;
            var id = scene.Frames[0].PieceId;
            Assert.False(scene.Pieces.Single(piece => piece.Id == id).FaceUp);
            Assert.True(LessonPlayback.AtFrame(scene, 1).Pieces.Single(piece => piece.Id == id).FaceUp);
            Assert.False(LessonPlayback.AtFrame(scene, 0).Pieces.Single(piece => piece.Id == id).FaceUp);
        }

        [Fact]
        public void LessonWordingUsesTheAuthorsTerminology()
        {
            Assert.Equal("將軍與解殺", Texts["help.lesson.check-escape"]);
            Assert.Equal("雙車錯", Texts["tutorial.mate-intro.double-rook.heading"]);
            Assert.All(Texts.Where(item => item.Key.StartsWith("tutorial.") || item.Key.StartsWith("help.")), item =>
            {
                Assert.DoesNotContain("解" + "將", item.Value);
                Assert.DoesNotContain("雙車錯" + "殺", item.Value);
            });
        }

        private sealed class FakeNavigator : INavigator
        {
            public ScreenId Current { get; private set; } = ScreenId.MainMenu;
            public void Show(ScreenId screen) => Current = screen;
            public bool IsShown(ScreenId screen) => Current == screen;
        }
    }
}
