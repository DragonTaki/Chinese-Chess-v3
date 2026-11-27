/* ----- ----- ----- ----- */
// UILessonPageHandler.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System;

using Chinese_Chess_v3.Game.Application.Lessons;
using Engine.Globals;
using Engine.Timing;
using Engine.UI.Core.Handlers;
using Engine.UI.Core.Interfaces;

namespace Chinese_Chess_v3.Game.UI.Lessons
{
    public sealed class UILessonPageHandler : UIContainerHandler<UILessonPage, UILessonPageHandler, UILessonPageRenderer>, IScreen
    {
        public LessonPresenter Presenter { get; }
        public UILessonPageHandler(LessonPresenter presenter) => Presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        public void OnEnter() => Element.RefreshChapter();
        public void OnExit() { }

        protected override void OnEndFrame()
        {
            if (Presenter.Lesson == null) return;
            Element.LinkScroll();
            Presenter.Playback.Tick(GlobalTime.Timer.DeltaTimeInSeconds);
            Element.UpdatePresentation();
        }
    }
}
