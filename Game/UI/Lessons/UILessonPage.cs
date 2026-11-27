/* ----- ----- ----- ----- */
// UILessonPage.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.3
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;

using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;
using Chinese_Chess_v3.Game.UI.Constants;
using Chinese_Chess_v3.Game.UI.Menus.CategoryListMenu;
using Engine.Platform;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Interfaces;
using Engine.UI.Core.Renderers;
using Engine.UI.Models;

namespace Chinese_Chess_v3.Game.UI.Lessons
{
    public sealed class UILessonPage : UIContainer<UILessonPage, UILessonPageHandler, UILessonPageRenderer>
    {
        private readonly List<UIButtonRow> _sections = new();
        private UILabel _title;
        private UILabel _caption;
        private UIButton _previousChapter;
        private UIButton _nextChapter;
        private UIButton _play;
        private UIButton _previousFrame;
        private UIButton _nextFrame;
        internal UILabel TitleLabel => _title;
        internal IReadOnlyList<UIButtonRow> Sections => _sections;
        internal System.Drawing.Color TitleAccent { get; private set; }
        public LessonLayout PageLayout { get; private set; }
        public UIScrollContainer ScrollContainer { get; private set; }
        public UIButtonRow BoardSlot { get; private set; }
        public List<UIButton> FixedButtons { get; } = new();

        protected override void OnInit(IUiFactory factory)
        {
            SetPageLayout(LessonLayout.InsetFrame);
            _title = Label(string.Empty, UILayoutSheet.Lessons.Title, true);
            var entries = MainMenuOptions.Create(_ => { });
            int helpIndex = entries.ToList().FindIndex(entry => entry.Id == MainMenuOption.Help);
            TitleAccent = MenuAccent.Gradient(entries.Count)[helpIndex];
            _title.Font = UILayoutStyles.Lessons.TitleFont;
            _title.ForeColor = TitleAccent;
            AddChild(_title);
            var content = Row(UILayoutSheet.Lessons.Content);
            AddChild(content);
            ScrollContainer = factory.CreateScrollContainer();
            ScrollContainer.AllowOverscroll = false;
            ScrollContainer.LayoutRules.Apply(UILayoutSheet.Lessons.Text);
            content.AddChild(ScrollContainer);
            var column = Row(UILayoutSheet.Lessons.Column);
            content.AddChild(column);
            BoardSlot = Row(UILayoutSheet.Lessons.Board);
            column.AddChild(BoardSlot);
            _caption = Label(string.Empty, UILayoutSheet.Lessons.Caption);
            column.AddChild(_caption);
            var controls = Row(UILayoutSheet.Lessons.Row);
            column.AddChild(controls);
            var presenter = Handler.Presenter;
            _previousFrame = Button(controls, presenter.PreviousFrameText, presenter.Playback.Previous, true);
            _play = Button(controls, presenter.PlayText, presenter.Playback.TogglePlay, true);
            _nextFrame = Button(controls, presenter.NextFrameText, presenter.Playback.Next, true);
            var footer = Row(UILayoutSheet.Lessons.Footer);
            AddChild(footer);
            _previousChapter = Button(footer, presenter.PreviousChapterText, presenter.PreviousChapter);
            Button(footer, presenter.BackText, presenter.Back);
            _nextChapter = Button(footer, presenter.NextChapterText, presenter.NextChapter);
            presenter.ChapterChanged += RefreshChapter;
        }

        public void SetPageLayout(LessonLayout layout)
        {
            PageLayout = layout;
            LayoutRules.Right = null;
            LayoutRules.Bottom = null;
            LayoutRules.Apply(layout == LessonLayout.KeepMainMenu
                ? UILayoutSheet.Lessons.KeepMainMenu : UILayoutSheet.Lessons.InsetFrame);
        }

        private UIButtonRow Row(UILayoutStyle style)
        {
            var row = _factory.CreateElement<UIButtonRow, UIButtonRowHandler, UIButtonRowRenderer>();
            row.LayoutRules.Apply(style);
            return row;
        }

        private UILabel Label(string text, UILayoutStyle style, bool heading = false)
        {
            var label = _factory.CreateElement<UILabel, UILabelHandler, UILabelRenderer>();
            label.Text = text;
            label.Font = heading ? UILayoutStyles.SettingsMenu.ItemFont : UILayoutStyles.SettingsMenu.ValueFont;
            label.ForeColor = heading ? UIPalette.SectionHeadingText : UIPalette.LabelText;
            label.TextAlign = ContentAlign.TopLeft;
            label.WordWrap = true;
            label.LayoutRules.Apply(style);
            return label;
        }

        private UIButton Button(UIButtonRow row, string text, Action action, bool frameControl = false)
        {
            var button = _factory.CreateElement<UIButton, UIButtonHandler, UIButtonRenderer>();
            button.Text = text;
            button.Handler.Action = action;
            button.LayoutRules.Apply(UILayoutSheet.Lessons.Button);
            button.Style = frameControl ? UILayoutStyles.Lessons.FrameButtonStyle : UILayoutStyles.SettingsMenu.ButtonStyle;
            row.AddChild(button);
            FixedButtons.Add(button);
            return button;
        }

        internal void RefreshChapter()
        {
            var presenter = Handler.Presenter;
            if (presenter.Lesson == null) return;
            foreach (var child in ScrollContainer.Children.ToArray()) child.Dispose();
            _sections.Clear();
            _title.Text = presenter.Title;
            foreach (var section in presenter.Sections)
            {
                var block = Row(UILayoutSheet.Lessons.Section);
                block.AddChild(Label(section.Heading, UILayoutSheet.Lessons.Heading, true));
                var paragraphs = Row(UILayoutSheet.Lessons.Paragraphs);
                foreach (var paragraph in section.Text.Split(new[] { "\r\n\r\n", "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                    paragraphs.AddChild(Label(paragraph, UILayoutSheet.Lessons.Paragraph));
                block.AddChild(paragraphs);
                ScrollContainer.AddChild(block);
                _sections.Add(block);
            }
            ScrollContainer.ScrollHandler.StopInertia();
            ScrollContainer.Wheel.Release();
            ScrollContainer.ScrollY = 0;
            ScrollContainer.ScrollVelocity = 0;
            UpdatePresentation();
        }

        internal void LinkScroll()
        {
            if (_sections.Count == 0) return;
            UpdateLayout();
            var headings = _sections.Select(block => block.LocalPosition.Current.Y).ToArray();
            bool atEnd = ScrollContainer.OverContent && ScrollContainer.ScrollY <= ScrollContainer.MinNormalScrollY + UILayoutConstants.Lessons.EndTolerance;
            Handler.Presenter.LinkScroll(headings, Math.Max(0, -ScrollContainer.ScrollY),
                ScrollContainer.Size.Y * UILayoutConstants.Lessons.ActiveReferenceFraction, atEnd);
        }

        internal void UpdatePresentation()
        {
            var presenter = Handler.Presenter;
            if (presenter.Lesson == null) return;
            _caption.Text = presenter.Caption;
            _play.Text = presenter.PlayText;
            Enabled(_previousChapter, presenter.CanPreviousChapter);
            Enabled(_nextChapter, presenter.CanNextChapter);
            Enabled(_previousFrame, presenter.Playback.CanPrevious, true);
            Enabled(_nextFrame, presenter.Playback.CanNext, true);
        }

        private static void Enabled(UIButton button, bool enabled, bool frameControl = false)
        {
            button.IsEnabled = enabled;
            button.Style = enabled ? (frameControl ? UILayoutStyles.Lessons.FrameButtonStyle : UILayoutStyles.SettingsMenu.ButtonStyle) : UILayoutStyles.OnlineMenu.DisabledButtonStyle;
        }

        protected override void OnBeforeDispose()
        {
            Handler.Presenter.ChapterChanged -= RefreshChapter;
            Renderer.DisposeArt();
            base.OnBeforeDispose();
        }
    }
}
