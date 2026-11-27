/* ----- ----- ----- ----- */
// LessonPresenter.cs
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

using Chinese_Chess_v3.Game.Application.Catalogs;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Services;
using Engine.Localization;
using Engine.Logging;

namespace Chinese_Chess_v3.Game.Application.Lessons
{
    public sealed record LessonSectionText(string Heading, string Text);

    /// <summary>Lesson navigation and the heading-crossing scroll rule, independent of UI geometry.</summary>
    public sealed class LessonPresenter
    {
        private readonly INavigator _navigator;
        private readonly string _folder;
        private int _chapterIndex;
        public LessonPresenter(INavigator navigator) : this(navigator, Path.Combine(AppContext.BaseDirectory, "Assets", "Tutorial")) { }
        public LessonPresenter(INavigator navigator, string folder)
        {
            _navigator = navigator ?? throw new ArgumentNullException(nameof(navigator));
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        public event Action ChapterChanged;
        public event Action<HelpMenuTab> BackRequested;
        public LessonData Lesson { get; private set; }
        public HelpMenuTab Tab { get; private set; }
        public int SectionIndex { get; private set; }
        public LessonPlayback Playback { get; } = new();
        private IReadOnlyList<HelpCatalog.Item> Chapters => Tab == HelpMenuTab.Lessons ? HelpCatalog.Lessons : HelpCatalog.ModeIntroductions;
        public bool CanPreviousChapter => Lesson != null && _chapterIndex > 0;
        public bool CanNextChapter => Lesson != null && _chapterIndex + 1 < Chapters.Count;
        public string Title => Lesson == null ? string.Empty : Chapters[_chapterIndex].Label;
        public IReadOnlyList<LessonSectionText> Sections => Lesson.Sections.Select(section =>
            new LessonSectionText(Lang.Get(section.HeadingKey), Lang.Get(section.TextKey))).ToArray();
        public string PreviousChapterText => Lang.Get("tutorial.previous_chapter");
        public string NextChapterText => Lang.Get("tutorial.next_chapter");
        public string BackText => Lang.Get("tutorial.back");
        public string PreviousFrameText => Lang.Get("tutorial.previous_frame");
        public string NextFrameText => Lang.Get("tutorial.next_frame");
        public string PlayText => Lang.Get(Playback.IsPlaying ? "tutorial.pause" : "tutorial.play");
        public string Caption => Lang.Get(Playback.Snapshot.CaptionKey);

        public void Open(HelpMenuId id)
        {
            var tab = HelpCatalog.Lessons.Any(item => item.Id == id) ? HelpMenuTab.Lessons : HelpMenuTab.ModeIntroductions;
            var items = tab == HelpMenuTab.Lessons ? HelpCatalog.Lessons : HelpCatalog.ModeIntroductions;
            int index = items.ToList().FindIndex(item => item.Id == id);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(id));
            if (!Load(items[index])) return;
            Tab = tab;
            _chapterIndex = index;
            ChapterChanged?.Invoke();
            _navigator.Show(ScreenId.Lesson);
        }

        private bool Load(HelpCatalog.Item item)
        {
            try { Lesson = LessonLoader.LoadFile(Path.Combine(_folder, item.ContentId + ".json"), item.ContentId, Lang.Has); }
            catch (InvalidDataException error)
            {
                AppLogger.Log(error.Message, LogLevel.ERROR);
                return false;
            }
            SectionIndex = 0;
            Playback.SetScene(Lesson.Sections[0].Scene);
            return true;
        }

        public void PreviousChapter() { if (CanPreviousChapter) Open(Chapters[_chapterIndex - 1].Id); }
        public void NextChapter() { if (CanNextChapter) Open(Chapters[_chapterIndex + 1].Id); }

        public void Back()
        {
            _navigator.Show(ScreenId.MainMenu);
            BackRequested?.Invoke(Tab);
        }

        public void LinkScroll(IReadOnlyList<float> headingTops, float contentOffset, float referenceLine = 0f, bool atEnd = false)
        {
            ArgumentNullException.ThrowIfNull(headingTops);
            if (Lesson == null) return;
            if (headingTops.Count != Lesson.Sections.Length) throw new ArgumentException("Heading count must match the lesson sections", nameof(headingTops));
            int index = ActiveSection(headingTops, contentOffset, referenceLine, atEnd);
            if (index == SectionIndex) return;
            SectionIndex = index;
            Playback.SetScene(Lesson.Sections[index].Scene);
        }

        /// <summary>The last heading crossing the reference line is active; the scroll end selects the final section.</summary>
        public static int ActiveSection(IReadOnlyList<float> headingTops, float contentOffset, float referenceLine = 0f, bool atEnd = false)
        {
            ArgumentNullException.ThrowIfNull(headingTops);
            if (headingTops.Count == 0 || !float.IsFinite(contentOffset) || !float.IsFinite(referenceLine) || referenceLine < 0) throw new ArgumentException("Finite offset, nonnegative finite reference line and at least one heading are required");
            int active = 0;
            for (int index = 0; index < headingTops.Count; index++)
            {
                if (!float.IsFinite(headingTops[index]) || (index > 0 && headingTops[index] < headingTops[index - 1]))
                    throw new ArgumentException("Heading positions must be finite and ordered", nameof(headingTops));
                if (headingTops[index] <= contentOffset + referenceLine) active = index;
            }
            return atEnd ? headingTops.Count - 1 : active;
        }
    }
}
