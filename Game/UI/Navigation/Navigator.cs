/* ----- ----- ----- ----- */
// Navigator.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/04
// Update Date: 2026/10/14
// Version: v1.4
/* ----- ----- ----- ----- */

using System;

using Chinese_Chess_v3.Game.Application.Services;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.UI.Menus.GameMenu;
using Chinese_Chess_v3.Game.UI.Lessons;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;
using Chinese_Chess_v3.Game.UI.Menus.Online.Room;

using Engine.UI.Core.Bases;
using Engine.UI.Infrastructure;

namespace Chinese_Chess_v3.Game.UI.Navigation
{
    /// <summary>
    /// The UI's <see cref="INavigator"/>: maps each <see cref="ScreenId"/> to its screen type
    /// and shows it through the engine's <see cref="NavigationManager"/>.
    /// </summary>
    public sealed class Navigator : INavigator
    {
        private readonly NavigationManager _navigationManager;
        private readonly PlayerSettings _settings;

        public Navigator(NavigationManager navigationManager, PlayerSettings settings)
        {
            _navigationManager = navigationManager ?? throw new ArgumentNullException(nameof(navigationManager));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public void Show(ScreenId screen)
        {
            switch (screen)
            {
                case ScreenId.MainMenu:
                    _navigationManager.GetScreen<UIMainMenu>()?.Handler.HideLesson();
                    _navigationManager.Show<UIMainMenu, UIMainMenuHandler, UIMainMenuRenderer>();
                    break;
                case ScreenId.Game:
                    _navigationManager.Show<UIGameMenu, UIGameMenuHandler, UIGameMenuRenderer>();
                    break;
                case ScreenId.Room:
                    _navigationManager.Show<UIRoomMenu, UIRoomMenuHandler, UIRoomMenuRenderer>();
                    break;
                case ScreenId.Lesson:
                    if (_settings.Lessons.Layout == LessonLayout.KeepMainMenu)
                    {
                        _navigationManager.Hide<UILessonPage>();
                        var menu = _navigationManager.Show<UIMainMenu, UIMainMenuHandler, UIMainMenuRenderer>();
                        menu.Handler.ShowLesson();
                    }
                    else
                    {
                        _navigationManager.GetScreen<UIMainMenu>()?.Handler.HideLesson();
                        var page = _navigationManager.Show<UILessonPage, UILessonPageHandler, UILessonPageRenderer>();
                        page.SetPageLayout(LessonLayout.InsetFrame);
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown screen");
            }
        }

        public bool IsShown(ScreenId screen)
        {
            var mainMenu = _navigationManager.GetScreen<UIMainMenu>();
            if (screen == ScreenId.Lesson && mainMenu?.Parent != null && mainMenu.IsVisible && mainMenu.Handler.IsLessonShown)
                return true;
            UIElementBase instance = screen switch
            {
                ScreenId.MainMenu => _navigationManager.GetScreen<UIMainMenu>(),
                ScreenId.Game => _navigationManager.GetScreen<UIGameMenu>(),
                ScreenId.Lesson => _navigationManager.GetScreen<UILessonPage>(),
                ScreenId.Room => _navigationManager.GetScreen<UIRoomMenu>(),
                _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown screen"),
            };
            // A screen another Show replaced is off the root (Parent null) but may still be IsVisible.
            return instance != null && instance.Parent != null && instance.IsVisible;
        }
    }
}
