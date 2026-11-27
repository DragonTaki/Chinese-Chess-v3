/* ----- ----- ----- ----- */
// LessonSettings.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/14
// Update Date: 2026/10/14
// Version: v1.0
/* ----- ----- ----- ----- */

using System.Collections.Generic;

using Engine.Configs;
using Engine.Localization;

namespace Chinese_Chess_v3.Game.Configs
{
    public enum LessonLayout
    {
        InsetFrame,
        KeepMainMenu,
    }

    /// <summary>The player's lesson page layout, read when opening a chapter.</summary>
    public sealed class LessonSettings : ISettingsArea
    {
        private static readonly LessonSettings Default = new();
        public LessonLayout Layout { get; set; } = LessonLayout.KeepMainMenu;
        private IReadOnlyList<SettingsKey> _keys;

        public IReadOnlyList<SettingsKey> Keys => _keys ??= new[]
        {
            SettingsKey.Enum("tutorial", "layout", () => Layout, v => Layout = v, Default.Layout,
                Lang.Get("settings.lesson_layout.description")),
        };

        public void Apply() { }
    }
}
