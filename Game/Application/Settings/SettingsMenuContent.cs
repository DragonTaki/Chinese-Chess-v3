/* ----- ----- ----- ----- */
// SettingsMenuContent.cs
// Do not distribute or modify
// Author: DragonTaki (https://github.com/DragonTaki)
// Create Date: 2026/10/01
// Update Date: 2026/10/14
// Version: v3.3
/* ----- ----- ----- ----- */

using System;
using System.Collections.Generic;
using System.Linq;

using Chinese_Chess_v3.Game.Ai;
using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Core.Families.ThreeKingdoms;
using Chinese_Chess_v3.Game.Core.Players;

using Engine.Configs;
using Engine.Localization;
using Engine.Timing;

namespace Chinese_Chess_v3.Game.Application.Settings
{
    /// <summary>The general settings screen opened from the main menu.</summary>
    public enum SettingsScreen
    {
        /// <summary>遊戲設定: tabs 畫面 / 聲音 / 遊戲 / DEBUG.</summary>
        Game,
    }

    /// <summary>What control a setting's row has (the right side of the row).</summary>
    public enum SettingsItemKind
    {
        /// <summary>On/off: a switch (<see cref="SettingsToggleItem"/>).</summary>
        Toggle,

        /// <summary>One of a few named choices: a dropdown (<see cref="SettingsChoiceItem"/>).</summary>
        Choice,

        /// <summary>A number in a range: a slider (<see cref="SettingsNumberItem"/>).</summary>
        Number,

        /// <summary>A line of text: a text field (<see cref="SettingsTextItem"/>).</summary>
        Text,

        /// <summary>A whole number typed in a digits-only field with range checks, never a slider (<see cref="SettingsIntegerItem"/>).</summary>
        Integer,
    }

    /// <summary>
    /// One setting's row: its name and how its control reads and edits the value. The value
    /// lives in the <see cref="PlayerSettings"/> given to the accessors - except for settings
    /// that are not implemented yet (<see cref="IsImplemented"/> false), whose value is only
    /// kept for this session (<see cref="UnimplementedSettings"/>), not saved, and does nothing.
    /// </summary>
    public abstract class SettingsMenuItem
    {
        protected SettingsMenuItem(string name, bool isImplemented)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            IsImplemented = isImplemented;
        }

        /// <summary>The setting's name (the row's left side).</summary>
        public string Name { get; }

        /// <summary>Whether changing the setting does something yet (false: 未實作; not shown on screen, see <see cref="RowText"/>).</summary>
        public bool IsImplemented { get; }

        /// <summary>The kind of control the row has.</summary>
        public abstract SettingsItemKind Kind { get; }

        /// <summary>
        /// The row's text in <paramref name="settings"/>: the name. A setting that is not
        /// implemented is not marked (the author's choice, 2026-10-02); <see cref="IsImplemented"/>
        /// still says which ones do nothing.
        /// </summary>
        public virtual string RowText(PlayerSettings settings) => Name;

        /// <summary>
        /// Copies this setting's value from <paramref name="source"/> to <paramref name="target"/>
        /// (the 恢復初始 button copies from <see cref="PlayerSettings.Defaults"/>).
        /// </summary>
        public abstract void CopyValue(PlayerSettings source, PlayerSettings target);
    }

    /// <summary>An on/off setting (a switch).</summary>
    public sealed class SettingsToggleItem : SettingsMenuItem
    {
        private readonly Func<PlayerSettings, bool> _isAvailable;
        private readonly Func<string, string> _unavailableText;

        /// <param name="name">The setting's name.</param>
        /// <param name="get">Reads the value.</param>
        /// <param name="set">Writes the value.</param>
        /// <param name="isAvailable">Whether the switch can be used in a settings instance (null: always); an unavailable switch is shown disabled.</param>
        /// <param name="unavailableText">The row text while unavailable, from the name (null: the name).</param>
        /// <param name="isImplemented">See <see cref="SettingsMenuItem.IsImplemented"/>.</param>
        public SettingsToggleItem(string name, Func<PlayerSettings, bool> get, Action<PlayerSettings, bool> set,
            Func<PlayerSettings, bool> isAvailable = null, Func<string, string> unavailableText = null, bool isImplemented = true)
            : base(name, isImplemented)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            _isAvailable = isAvailable;
            _unavailableText = unavailableText;
        }

        public override void CopyValue(PlayerSettings source, PlayerSettings target) => Set(target, Get(source));

        public override SettingsItemKind Kind => SettingsItemKind.Toggle;

        /// <summary>Reads the value.</summary>
        public Func<PlayerSettings, bool> Get { get; }

        /// <summary>Writes the value.</summary>
        public Action<PlayerSettings, bool> Set { get; }

        /// <summary>Whether the switch can be used in <paramref name="settings"/> (e.g. a time-limit switch only with countdown clocks).</summary>
        public bool IsAvailable(PlayerSettings settings) => _isAvailable?.Invoke(settings) ?? true;

        public override string RowText(PlayerSettings settings) =>
            !IsAvailable(settings) && _unavailableText != null ? _unavailableText(base.RowText(settings)) : base.RowText(settings);
    }

    /// <summary>A setting that is one of a few named choices.</summary>
    public sealed class SettingsChoiceItem : SettingsMenuItem
    {
        /// <param name="name">The setting's name.</param>
        /// <param name="options">The choices' texts, in order (at least one).</param>
        /// <param name="getIndex">Reads the chosen index.</param>
        /// <param name="setIndex">Writes the chosen index.</param>
        /// <param name="isImplemented">See <see cref="SettingsMenuItem.IsImplemented"/>.</param>
        public SettingsChoiceItem(string name, IReadOnlyList<string> options, Func<PlayerSettings, int> getIndex, Action<PlayerSettings, int> setIndex,
            bool isImplemented = true)
            : base(name, isImplemented)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            if (options.Count == 0)
                throw new ArgumentException("A choice needs at least one option.", nameof(options));
            GetIndex = getIndex ?? throw new ArgumentNullException(nameof(getIndex));
            SetIndex = setIndex ?? throw new ArgumentNullException(nameof(setIndex));
        }

        public override void CopyValue(PlayerSettings source, PlayerSettings target) => SetIndex(target, GetIndex(source));

        public override SettingsItemKind Kind => SettingsItemKind.Choice;

        /// <summary>The choices' texts, in order.</summary>
        public IReadOnlyList<string> Options { get; }

        /// <summary>Reads the chosen index.</summary>
        public Func<PlayerSettings, int> GetIndex { get; }

        /// <summary>Writes the chosen index.</summary>
        public Action<PlayerSettings, int> SetIndex { get; }

        /// <summary>The chosen option's text in <paramref name="settings"/>.</summary>
        public string ValueText(PlayerSettings settings) => Options[Math.Clamp(GetIndex(settings), 0, Options.Count - 1)];
    }

    /// <summary>A number setting in a range.</summary>
    public sealed class SettingsNumberItem : SettingsMenuItem
    {
        private readonly Func<float, string> _format;

        /// <param name="name">The setting's name.</param>
        /// <param name="get">Reads the value.</param>
        /// <param name="set">Writes the value (given within the range, on a step).</param>
        /// <param name="min">Smallest value.</param>
        /// <param name="max">Largest value.</param>
        /// <param name="step">Distance between two values a control offers.</param>
        /// <param name="format">The value's text (e.g. with its unit).</param>
        /// <param name="isImplemented">See <see cref="SettingsMenuItem.IsImplemented"/>.</param>
        public SettingsNumberItem(string name, Func<PlayerSettings, float> get, Action<PlayerSettings, float> set,
            float min, float max, float step, Func<float, string> format, bool isImplemented = true)
            : base(name, isImplemented)
        {
            if (!(min <= max))
                throw new ArgumentException($"min {min} is above max {max}.", nameof(min));
            if (!(step > 0f))
                throw new ArgumentOutOfRangeException(nameof(step), step, "The step must be positive.");
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            Min = min;
            Max = max;
            Step = step;
            _format = format ?? throw new ArgumentNullException(nameof(format));
        }

        public override void CopyValue(PlayerSettings source, PlayerSettings target) => Set(target, Get(source));

        public override SettingsItemKind Kind => SettingsItemKind.Number;

        /// <summary>Reads the value.</summary>
        public Func<PlayerSettings, float> Get { get; }

        /// <summary>Writes the value.</summary>
        public Action<PlayerSettings, float> Set { get; }

        /// <summary>Smallest value.</summary>
        public float Min { get; }

        /// <summary>Largest value.</summary>
        public float Max { get; }

        /// <summary>Distance between two values a control offers.</summary>
        public float Step { get; }

        /// <summary>The value's text in <paramref name="settings"/>.</summary>
        public string ValueText(PlayerSettings settings) => _format(Get(settings));

        /// <summary>The text of <paramref name="value"/> (e.g. with its unit; what a slider shows next to it).</summary>
        public string FormatValue(float value) => _format(value);
    }

    /// <summary>A whole-number setting typed in a number field (<c>UINumberField</c>): digits only, corrected into the range.</summary>
    public sealed class SettingsIntegerItem : SettingsMenuItem
    {
        /// <param name="name">The setting's name.</param>
        /// <param name="get">Reads the value.</param>
        /// <param name="set">Writes the value (given within the range).</param>
        /// <param name="min">Smallest value (at least 0).</param>
        /// <param name="max">Largest value.</param>
        /// <param name="unit">Text drawn after the field (e.g. "分鐘").</param>
        /// <param name="isImplemented">See <see cref="SettingsMenuItem.IsImplemented"/>.</param>
        public SettingsIntegerItem(string name, Func<PlayerSettings, int> get, Action<PlayerSettings, int> set,
            int min, int max, string unit, bool isImplemented = true)
            : base(name, isImplemented)
        {
            if (min < 0)
                throw new ArgumentOutOfRangeException(nameof(min), min, "A digits-only field cannot go below 0.");
            if (min > max)
                throw new ArgumentException($"min {min} is above max {max}.", nameof(min));
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            Min = min;
            Max = max;
            Unit = unit ?? string.Empty;
        }

        public override void CopyValue(PlayerSettings source, PlayerSettings target) => Set(target, Get(source));

        public override SettingsItemKind Kind => SettingsItemKind.Integer;

        /// <summary>Reads the value.</summary>
        public Func<PlayerSettings, int> Get { get; }

        /// <summary>Writes the value.</summary>
        public Action<PlayerSettings, int> Set { get; }

        /// <summary>Smallest value.</summary>
        public int Min { get; }

        /// <summary>Largest value.</summary>
        public int Max { get; }

        /// <summary>Text drawn after the field.</summary>
        public string Unit { get; }
    }

    /// <summary>A text setting (one line).</summary>
    public sealed class SettingsTextItem : SettingsMenuItem
    {
        /// <param name="name">The setting's name.</param>
        /// <param name="get">Reads the value.</param>
        /// <param name="set">Writes the value (at most <paramref name="maxLength"/> characters).</param>
        /// <param name="maxLength">Longest value.</param>
        /// <param name="placeholder">Shown while the value is empty.</param>
        /// <param name="isImplemented">See <see cref="SettingsMenuItem.IsImplemented"/>.</param>
        public SettingsTextItem(string name, Func<PlayerSettings, string> get, Action<PlayerSettings, string> set, int maxLength,
            string placeholder = "", bool isImplemented = true)
            : base(name, isImplemented)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            MaxLength = maxLength >= 0 ? maxLength : throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "Cannot be negative.");
            Placeholder = placeholder ?? string.Empty;
        }

        public override void CopyValue(PlayerSettings source, PlayerSettings target) => Set(target, Get(source));

        public override SettingsItemKind Kind => SettingsItemKind.Text;

        /// <summary>Reads the value.</summary>
        public Func<PlayerSettings, string> Get { get; }

        /// <summary>Writes the value.</summary>
        public Action<PlayerSettings, string> Set { get; }

        /// <summary>Longest value.</summary>
        public int MaxLength { get; }

        /// <summary>Shown while the value is empty.</summary>
        public string Placeholder { get; }
    }

    /// <summary>A group of settings under an optional header.</summary>
    public sealed class SettingsMenuSection
    {
        public SettingsMenuSection(string header, IReadOnlyList<SettingsMenuItem> items)
        {
            Header = header;
            Items = items ?? throw new ArgumentNullException(nameof(items));
        }

        /// <summary>The header text (also says when the settings take effect); null for no header.</summary>
        public string Header { get; }

        public IReadOnlyList<SettingsMenuItem> Items { get; }
    }

    /// <summary>One tab of a settings screen: its title and sections.</summary>
    public sealed class SettingsMenuPage
    {
        public SettingsMenuPage(string title, IReadOnlyList<SettingsMenuSection> sections)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Sections = sections ?? throw new ArgumentNullException(nameof(sections));
        }

        /// <summary>The tab's text.</summary>
        public string Title { get; }

        public IReadOnlyList<SettingsMenuSection> Sections { get; }

        /// <summary>
        /// Resets the tab's settings in <paramref name="target"/> to <paramref name="defaults"/>'
        /// values. Items that are not implemented yet (<see cref="SettingsMenuItem.IsImplemented"/>
        /// false) are left alone: UI-only, never saved.
        /// </summary>
        public void ResetToDefaults(PlayerSettings target, PlayerSettings defaults)
        {
            foreach (var section in Sections)
                foreach (var item in section.Items)
                    if (item.IsImplemented)
                        item.CopyValue(defaults, target);
        }
    }

    /// <summary>
    /// Values of the settings that are not implemented yet (未實作): kept for this session only
    /// (never saved) so their controls work; nothing reads them.
    /// Defaults are what a later implementation would most likely start with.
    /// </summary>
    public static class UnimplementedSettings
    {
        public static int ResolutionIndex = 2;    // 1920 × 1080
        public static int DisplayModeIndex = 0;   // 視窗
        public static bool VSync = true;
        public static float UiScalePercent = 100f;
        public static float MasterVolume = 100f;
        public static float MusicVolume = 80f;
        public static float EffectsVolume = 80f;
        public static bool Mute = false;
        public static int MoveAnimationSpeedIndex = 1;  // 普通
        public static int BoardStyleIndex = 0;
        public static int PieceStyleIndex = 0;
        public static int LanguageIndex = 0;      // 繁體中文
    }

    /// <summary>
    /// General settings and each mode's pre-game rule and clock sections.
    /// Folders are only edited in <c>settings.ini</c>.
    /// </summary>
    public static class SettingsMenuContent
    {
        #region Ranges of the not-implemented numbers

        private const float UiScaleMin = 50f, UiScaleMax = 200f, UiScaleStep = 10f;
        private const float VolumeMin = 0f, VolumeMax = 100f, VolumeStep = 5f;

        #endregion

        /// <summary>The tabs of <paramref name="screen"/>, in order.</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="screen"/> is not a <see cref="SettingsScreen"/>.</exception>
        public static IReadOnlyList<SettingsMenuPage> PagesFor(SettingsScreen screen) => screen switch
        {
            SettingsScreen.Game => GamePages,
            _ => throw new ArgumentOutOfRangeException(nameof(screen), screen, "Unknown settings screen"),
        };

        #region 遊戲設定

        private static SettingsMenuSection Section(params SettingsMenuItem[] items) => new(null, items);

        private static SettingsChoiceItem Placeholder(string name, string[] options, Func<int> get, Action<int> set) =>
            new(name, options, _ => get(), (_, v) => set(v), isImplemented: false);

        private static SettingsNumberItem Placeholder(string name, float min, float max, float step, Func<float, string> format, Func<float> get, Action<float> set) =>
            new(name, _ => get(), (_, v) => set(v), min, max, step, format, isImplemented: false);

        private static SettingsToggleItem Placeholder(string name, Func<bool> get, Action<bool> set) =>
            new(name, _ => get(), (_, v) => set(v), isImplemented: false);

        /// <summary>遊戲設定's tabs: 畫面, 聲音, 遊戲, DEBUG (the debug features' switches, one section per kind).</summary>
        public static IReadOnlyList<SettingsMenuPage> GamePages { get; } = new[]
        {
            new SettingsMenuPage(SettingsTexts.TabDisplay, new[]
            {
                Section(
                    Placeholder(SettingsTexts.Resolution, SettingsTexts.ResolutionOptions,
                        () => UnimplementedSettings.ResolutionIndex, v => UnimplementedSettings.ResolutionIndex = v),
                    Placeholder(SettingsTexts.DisplayMode, SettingsTexts.DisplayModeOptions,
                        () => UnimplementedSettings.DisplayModeIndex, v => UnimplementedSettings.DisplayModeIndex = v),
                    new SettingsToggleItem(SettingsTexts.VSync, s => s.FrameRate.VSync, (s, v) =>
                        {
                            if (TimerSettings.SupportsVSync)
                                s.FrameRate.VSync = v;
                        },
                        isImplemented: TimerSettings.SupportsVSync),
                    new SettingsChoiceItem(SettingsTexts.Fps, SettingsTexts.FpsOptions,
                        s => Math.Max(0, FrameRateSettings.FpsOptions.ToList().IndexOf(s.FrameRate.Fps)), (s, i) => s.FrameRate.Fps = FrameRateSettings.FpsOptions[i]),
                    Placeholder(SettingsTexts.UiScale, UiScaleMin, UiScaleMax, UiScaleStep, SettingsTexts.Percent,
                        () => UnimplementedSettings.UiScalePercent, v => UnimplementedSettings.UiScalePercent = v),
                    new SettingsNumberItem(SettingsTexts.WheelScrollStep, s => s.Input.WheelScrollStep, (s, v) => s.Input.WheelScrollStep = v,
                        InputSettings.WheelScrollStepMin, InputSettings.WheelScrollStepMax, 1f, SettingsTexts.PlainNumber)),
            }),

            new SettingsMenuPage(SettingsTexts.TabSound, new[]
            {
                Section(
                    Placeholder(SettingsTexts.MasterVolume, VolumeMin, VolumeMax, VolumeStep, SettingsTexts.PlainNumber,
                        () => UnimplementedSettings.MasterVolume, v => UnimplementedSettings.MasterVolume = v),
                    Placeholder(SettingsTexts.MusicVolume, VolumeMin, VolumeMax, VolumeStep, SettingsTexts.PlainNumber,
                        () => UnimplementedSettings.MusicVolume, v => UnimplementedSettings.MusicVolume = v),
                    Placeholder(SettingsTexts.EffectsVolume, VolumeMin, VolumeMax, VolumeStep, SettingsTexts.PlainNumber,
                        () => UnimplementedSettings.EffectsVolume, v => UnimplementedSettings.EffectsVolume = v),
                    Placeholder(SettingsTexts.Mute, () => UnimplementedSettings.Mute, v => UnimplementedSettings.Mute = v)),
            }),

            new SettingsMenuPage(SettingsTexts.TabGame, new[]
            {
                Section(
                    EnumChoice(Lang.Get("settings.lesson_layout"), Enum.GetValues<LessonLayout>(),
                        new[] { Lang.Get("settings.lesson_layout.inset_frame"), Lang.Get("settings.lesson_layout.keep_main_menu") },
                        s => s.Lessons.Layout, (s, v) => s.Lessons.Layout = v),
                    new SettingsTextItem(SettingsTexts.PlayerName, s => s.Names.PlayerName, (s, v) => s.Names.PlayerName = v,
                        PlayerNameSettings.PlayerNameMaxLength, SettingsTexts.PlayerNamePlaceholder),
                    new SettingsTextItem(SettingsTexts.Player1Name, s => s.Names.Player1Name, (s, v) => s.Names.Player1Name = v,
                        PlayerNameSettings.PlayerNameMaxLength, GameTexts.DefaultPlayerName(PlayerSide.Player1)),
                    new SettingsTextItem(SettingsTexts.Player2Name, s => s.Names.Player2Name, (s, v) => s.Names.Player2Name = v,
                        PlayerNameSettings.PlayerNameMaxLength, GameTexts.DefaultPlayerName(PlayerSide.Player2)),
                    new SettingsTextItem(SettingsTexts.Player3Name, s => s.Names.Player3Name, (s, v) => s.Names.Player3Name = v,
                        PlayerNameSettings.PlayerNameMaxLength, GameTexts.DefaultPlayerName(PlayerSide.Player3)),
                    new SettingsToggleItem(SettingsTexts.LegalMoveHints, s => s.Hints.ShowLegalMoveHints, (s, v) => s.Hints.ShowLegalMoveHints = v),
                    new SettingsToggleItem(SettingsTexts.HangingPieceHints, s => s.Hints.ShowHangingPieceHints, (s, v) => s.Hints.ShowHangingPieceHints = v),
                    Placeholder(SettingsTexts.MoveAnimationSpeed, SettingsTexts.MoveAnimationSpeedOptions,
                        () => UnimplementedSettings.MoveAnimationSpeedIndex, v => UnimplementedSettings.MoveAnimationSpeedIndex = v),
                    Placeholder(SettingsTexts.BoardStyle, SettingsTexts.BoardStyleOptions,
                        () => UnimplementedSettings.BoardStyleIndex, v => UnimplementedSettings.BoardStyleIndex = v),
                    Placeholder(SettingsTexts.PieceStyle, SettingsTexts.PieceStyleOptions,
                        () => UnimplementedSettings.PieceStyleIndex, v => UnimplementedSettings.PieceStyleIndex = v),
                    Placeholder(SettingsTexts.Language, SettingsTexts.LanguageOptions,
                        () => UnimplementedSettings.LanguageIndex, v => UnimplementedSettings.LanguageIndex = v)),
            }),

            // One section per kind of debug feature ([debug] in settings.ini; applied at once).
            new SettingsMenuPage(SettingsTexts.TabDebug, new[]
            {
                new SettingsMenuSection(SettingsTexts.SectionDebugLog, new SettingsMenuItem[]
                {
                    new SettingsToggleItem(SettingsTexts.DebugLog, s => s.Debug.VerboseLog, (s, v) => s.Debug.VerboseLog = v),
                    new SettingsToggleItem(SettingsTexts.ConsoleTrace, s => s.Debug.ConsoleTrace, (s, v) => s.Debug.ConsoleTrace = v),
                }),
                new SettingsMenuSection(SettingsTexts.SectionDebugVisual, new SettingsMenuItem[]
                {
                    new SettingsToggleItem(SettingsTexts.LabelBackgrounds, s => s.Debug.LabelBackgrounds, (s, v) => s.Debug.LabelBackgrounds = v),
                    new SettingsToggleItem(SettingsTexts.LayoutOutlines, s => s.Debug.LayoutOutlines, (s, v) => s.Debug.LayoutOutlines = v),
                    new SettingsToggleItem(SettingsTexts.StarEffectFrames, s => s.Debug.StarEffectFrames, (s, v) => s.Debug.StarEffectFrames = v),
                }),
                new SettingsMenuSection(SettingsTexts.SectionDebugPerformance, new SettingsMenuItem[]
                {
                    new SettingsToggleItem(SettingsTexts.ShowFps, s => s.Debug.ShowFps, (s, v) => s.Debug.ShowFps = v),
                    new SettingsToggleItem(SettingsTexts.ShowNetworkLatency, s => s.Debug.ShowNetworkLatency, (s, v) => s.Debug.ShowNetworkLatency = v),
                }),
            }),
        };

        #endregion

        #region 單機規則設定

        /// <summary>The name of an on/off rule option (also the online room settings' lines).</summary>
        internal static string OptionName(RuleOption option) => option switch
        {
            RuleOption.GeneralCanSeeGeneral => SettingsTexts.GeneralCanSeeGeneral,
            RuleOption.GeneralCanLeavePalace => SettingsTexts.GeneralCanLeavePalace,
            RuleOption.AdvisorCanLeavePalace => SettingsTexts.AdvisorCanLeavePalace,
            RuleOption.ElephantEyeBlocks => SettingsTexts.ElephantEyeBlocks,
            RuleOption.HorseLegBlocks => SettingsTexts.HorseLegBlocks,
            RuleOption.CanCaptureHiddenPiece => SettingsTexts.CanCaptureHiddenPiece,
            RuleOption.CaptureHiddenStrongerSuicide => SettingsTexts.CaptureHiddenStrongerSuicide,
            RuleOption.AllowChainCapture => SettingsTexts.AllowChainCapture,
            RuleOption.ChariotRushHorseDiagonal => SettingsTexts.ChariotRushHorseDiagonal,
            RuleOption.CannonMustJump => SettingsTexts.CannonMustJump,
            RuleOption.CaptureOwnPiece => SettingsTexts.CaptureOwnPiece,
            RuleOption.Suicide => SettingsTexts.Suicide,
            _ => throw new ArgumentOutOfRangeException(nameof(option), option, "Unknown rule option"),
        };

        private static readonly TimerMode[] TimerModes = { TimerMode.CountDown, TimerMode.CountUp };
        private static readonly string[] TimerModeTexts = { SettingsTexts.TimerModeCountDown, SettingsTexts.TimerModeCountUp };

        private static readonly HalfCrossWinCondition[] WinConditions =
        {
            HalfCrossWinCondition.Points, HalfCrossWinCondition.Annihilation,
            HalfCrossWinCondition.ScoreBalance, HalfCrossWinCondition.FirstTo200,
        };
        private static readonly string[] WinConditionTexts =
        {
            SettingsTexts.HalfCrossWinPoints, SettingsTexts.HalfCrossWinAnnihilation,
            SettingsTexts.HalfCrossWinScoreBalance, SettingsTexts.HalfCrossWinFirstTo200,
        };

        /// <summary>A choice over <paramref name="values"/> (an enum setting), shown as <paramref name="texts"/>.</summary>
        private static SettingsChoiceItem EnumChoice<T>(string name, T[] values, string[] texts, Func<PlayerSettings, T> get, Action<PlayerSettings, T> set,
            bool isImplemented = true) where T : struct, Enum =>
            new(name, texts, s => Math.Max(0, Array.IndexOf(values, get(s))), (s, i) => set(s, values[i]), isImplemented);

        /// <summary>
        /// A switch that only means something with countdown clocks: with count-up clocks
        /// (正數, only measuring time) it is disabled and its row says 正數不限時.
        /// </summary>
        private static SettingsToggleItem CountDownToggle(string name, Func<PlayerSettings, RuleSettings> rules,
            Func<RuleSettings, bool> get, Action<RuleSettings, bool> set, Func<PlayerSettings, TimerMode> mode = null) =>
            new(name, s => get(rules(s)), (s, v) => set(rules(s), v),
                isAvailable: s => (mode?.Invoke(s) ?? rules(s).TimerMode) != TimerMode.CountUp, unavailableText: SettingsTexts.WithCountUpNote);

        /// <summary>One game kind's tab: its rule options, then its clock settings.</summary>
        /// <summary>
        /// 計時預設: the <see cref="PlayerTimerPresets"/> plus 自訂. Choosing a preset fills in 局時,
        /// 步時 and 加秒; the shown choice is the preset matching the current values, else 自訂.
        /// </summary>
        private static SettingsChoiceItem PresetChoice(Func<PlayerSettings, RuleSettings> rules)
        {
            var presets = PlayerTimerPresets.Presets;
            var options = presets.Select(p => p.Name).Append(SettingsTexts.TimerPresetCustom).ToArray();
            int Matching(RuleSettings r)
            {
                for (int i = 0; i < presets.Count; i++)
                {
                    var p = presets[i];
                    if (r.TotalTimeMinutes == (int)p.TotalTime.TotalMinutes && r.StepTimeSeconds == (int)p.StepTime.TotalSeconds
                        && r.IncrementSeconds == (int)p.Increment.TotalSeconds)
                        return i;
                }
                return presets.Count;
            }
            return new SettingsChoiceItem(SettingsTexts.TimerPreset, options, s => Matching(rules(s)), (s, index) =>
            {
                if (index < 0 || index >= presets.Count)
                    return;
                var p = presets[index];
                var r = rules(s);
                r.TotalTimeMinutes = (int)p.TotalTime.TotalMinutes;
                r.StepTimeSeconds = (int)p.StepTime.TotalSeconds;
                r.IncrementSeconds = (int)p.Increment.TotalSeconds;
            });
        }

        /// <summary>The existing local rule and clock sections for one mode, without tabs.</summary>
        public static SettingsMenuPage RulePage(GameKind kind) =>
            new(SettingsTexts.GameKindName(kind), RuleSections(kind, forRoom: false, SettingsTexts.SectionRules, SettingsTexts.SectionTimer));

        /// <summary>
        /// One mode's pre-game pages: 規則 (every rule row) and 計時 (the clock rows). A page without rows is left out.
        /// </summary>
        public static IReadOnlyList<SettingsMenuPage> PreGamePages(GameKind kind) =>
            SplitRulesAndTimer(RuleSections(kind, forRoom: false, SettingsTexts.SectionRules, SettingsTexts.SectionTimer));

        /// <summary>The computer game's pre-game pages: 規則, 計時, then 電腦 (strength and side; the opening row is the view's).</summary>
        public static IReadOnlyList<SettingsMenuPage> ComputerPages => _computerPages ??= BuildComputerPages();

        /// <summary>The merged local setup, preserving each board kind's rule and timer settings.</summary>
        public static IReadOnlyList<SettingsMenuPage> LocalPages(GameKind kind)
        {
            var pages = SplitRulesAndTimer(RuleSections(kind, forRoom: false, SettingsTexts.SectionRules, SettingsTexts.SectionTimer, aiGame: true));
            pages.Add(new SettingsMenuPage(SettingsTexts.PageComputer, new[] { AiSection }));
            return pages;
        }

        private static List<SettingsMenuPage> _computerPages;

        private static List<SettingsMenuPage> BuildComputerPages()
        {
            var pages = SplitRulesAndTimer(AiRuleSections);
            pages.Add(new SettingsMenuPage(SettingsTexts.PageComputer, new[] { AiSection }));
            return pages;
        }

        /// <summary>The clock section (always the last) becomes the 計時 page; the sections before it, if any, the 規則 page.</summary>
        private static List<SettingsMenuPage> SplitRulesAndTimer(IReadOnlyList<SettingsMenuSection> sections)
        {
            var pages = new List<SettingsMenuPage>();
            if (sections.Count > 1)
                pages.Add(new SettingsMenuPage(SettingsTexts.PageRules, sections.Take(sections.Count - 1).ToArray()));
            pages.Add(new SettingsMenuPage(SettingsTexts.PageTimer, new[] { sections[sections.Count - 1] }));
            return pages;
        }

        /// <summary>
        /// An online custom room's rule and clock sections for <paramref name="kind"/>, editing
        /// <c>Rules.RulesFor(kind)</c> of the settings instance given to the items (the lobby's own,
        /// not the player's): only the rule switches a room sends (<see cref="OnlineRoomSettings.IsSent"/>),
        /// without 三國's choices and 超時判負 (not room settings: the server decides them).
        /// </summary>
        /// <param name="kind">The room's game kind.</param>
        /// <param name="rulesHeader">The rule section's header.</param>
        /// <param name="timerHeader">The clock section's header.</param>
        /// <returns>The sections (the rule one only when the kind has a switch a room sends).</returns>
        public static IReadOnlyList<SettingsMenuSection> RoomRuleSections(GameKind kind, string rulesHeader, string timerHeader) =>
            RuleSections(kind, forRoom: true, rulesHeader, timerHeader);

        /// <summary>One game kind's rule options, then its clock settings (<paramref name="forRoom"/>: an online room's subset).</summary>
        private static List<SettingsMenuSection> RuleSections(GameKind kind, bool forRoom, string rulesHeader, string timerHeader, bool aiGame = false)
        {
            RuleSettings R(PlayerSettings s) => s.Rules.RulesFor(kind);

            var rules = RuleSettings.OptionsFor(kind)
                .Where(option => !forRoom || OnlineRoomSettings.IsSent(option))
                .Select(option => (SettingsMenuItem)new SettingsToggleItem(OptionName(option), s => R(s).Get(option), (s, v) => R(s).Set(option, v)))
                .ToList();
            if (kind == GameKind.ThreeKingdoms && !forRoom)
            {
                rules.Add(EnumChoice(SettingsTexts.HalfCrossWinCondition, WinConditions, WinConditionTexts,
                    s => R(s).HalfCrossWinCondition, (s, v) => R(s).HalfCrossWinCondition = v));
                // 自訂分隊: each colour and type's team.
                var teamTexts = new[] { 1, 2, 3 }.Select(GameTexts.TeamNumber).ToArray();
                foreach (var color in ThreeKingdomsTeamSplit.Colors)
                {
                    foreach (var type in ThreeKingdomsTeamSplit.Types)
                    {
                        var (c, t) = (color, type);
                        rules.Add(new SettingsChoiceItem(SettingsTexts.TeamOf(c, t), teamTexts,
                            s => R(s).HalfCrossTeams.TeamOf(c, t) - 1, (s, index) => R(s).HalfCrossTeams = R(s).HalfCrossTeams.With(c, t, index + 1)));
                    }
                }
            }

            // A computer game has its own clock mode (count-up unless changed); the other clock values are the mode's.
            Func<PlayerSettings, TimerMode> modeOf = aiGame ? s => s.Ai.Enabled ? s.Ai.TimerMode : R(s).TimerMode : null;
            var timer = new List<SettingsMenuItem>
            {
                aiGame
                    ? EnumChoice(SettingsTexts.TimerMode, TimerModes, TimerModeTexts, s => s.Ai.Enabled ? s.Ai.TimerMode : R(s).TimerMode, (s, v) => { if (s.Ai.Enabled) s.Ai.TimerMode = v; else R(s).TimerMode = v; })
                    : EnumChoice(SettingsTexts.TimerMode, TimerModes, TimerModeTexts, s => R(s).TimerMode, (s, v) => R(s).TimerMode = v),
                PresetChoice(R),
                new SettingsIntegerItem(SettingsTexts.TotalTime, s => R(s).TotalTimeMinutes, (s, v) => R(s).TotalTimeMinutes = v,
                    RuleSettings.TotalTimeMinutesMin, RuleSettings.TotalTimeMinutesMax, SettingsTexts.MinutesUnit),
                new SettingsIntegerItem(SettingsTexts.StepTime, s => R(s).StepTimeSeconds, (s, v) => R(s).StepTimeSeconds = v,
                    RuleSettings.StepTimeSecondsMin, RuleSettings.StepTimeSecondsMax, SettingsTexts.SecondsUnit),
                new SettingsIntegerItem(SettingsTexts.Increment, s => R(s).IncrementSeconds, (s, v) => R(s).IncrementSeconds = v,
                    RuleSettings.IncrementSecondsMin, RuleSettings.IncrementSecondsMax, SettingsTexts.SecondsUnit),
                CountDownToggle(SettingsTexts.StepTimer, R, r => r.StepTimerEnabled, (r, v) => r.StepTimerEnabled = v, modeOf),
            };
            if (!forRoom)
                timer.Add(CountDownToggle(SettingsTexts.LoseOnTimeUp, R, r => r.EndGameWhenTimesUp, (r, v) => r.EndGameWhenTimesUp = v, modeOf));

            var sections = new List<SettingsMenuSection>();
            if (rules.Count > 0)
                sections.Add(new SettingsMenuSection(rulesHeader, rules));
            sections.Add(new SettingsMenuSection(timerHeader, timer));
            return sections;
        }

        /// <summary>The persistent computer-opponent choices, shared with the pre-game form: strength, then who moves first.</summary>
        public static SettingsMenuSection AiSection { get; } = new(SettingsTexts.SectionVsComputer, new SettingsMenuItem[]
        {
            EnumChoice(SettingsTexts.AiLevelName, Enum.GetValues<EngineLevel>(),
                Enum.GetValues<EngineLevel>().Select(SettingsTexts.AiLevelText).ToArray(),
                s => s.Ai.Level, (s, v) => s.Ai.Level = v),
            EnumChoice(SettingsTexts.AiPlayerSideName, Enum.GetValues<AiPlayerSide>(),
                Enum.GetValues<AiPlayerSide>().Select(SettingsTexts.AiSideName).ToArray(),
                s => s.Ai.PlayerSide, (s, v) => s.Ai.PlayerSide = v),
        });

        /// <summary>The computer game's Traditional rule switches, and its clock rows (its own mode, count-up by default, then the shared clock values).</summary>
        public static IReadOnlyList<SettingsMenuSection> AiRuleSections { get; } =
            RuleSections(GameKind.Traditional, forRoom: false, SettingsTexts.SectionRules, SettingsTexts.SectionTimer, aiGame: true);

        /// <summary>The computer game's clock section.</summary>
        public static SettingsMenuSection AiTimerSection => AiRuleSections[AiRuleSections.Count - 1];

        #endregion
    }
}
