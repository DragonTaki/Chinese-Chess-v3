// Program.cs
// Update Date: 2026/10/14
// Version: v1.14
// Headless composition check for Chinese-Chess-v3 (no window).
//
// 1. Builds the game's ServiceProvider from Composition (AddChineseChess) with ValidateOnBuild and
//    ValidateScopes: every registered service's constructor dependencies must be registered.
// 2. Resolves every registered (closed) service of the game and the engine once.
// 3. Scans the game's display-layer and launcher sources for the types they resolve from DI at run time
//    (CreateDIElement<E, H, R>, CreateDI<E, H, R>, NavigationManager.Show<E, H, R>, GetRequiredService<T>,
//    GetService<T>, Resolve<T>) and checks that each one is registered. This is the check that would have
//    caught the UIGameControls crash (a CreateDIElement of an unregistered module only fails when that screen opens).
// 4. Self-test: removes a module's registration (UIGameControls, the online screens) from a second collection
//    and confirms step 3 reports it.
//
// Usage: dotnet run --project custom_tools/chinese-chess-composition-check [-- <Chinese-Chess-v3 repo path>]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

using Chinese_Chess_v3.Composition;
using Chinese_Chess_v3.Game.Ai;
using Chinese_Chess_v3.Game.Application.Session;
using Chinese_Chess_v3.Game.Application.MainMenu;
using Chinese_Chess_v3.Game.Application.Settings;
using Chinese_Chess_v3.Game.Core;
using Chinese_Chess_v3.Game.Configs;
using Chinese_Chess_v3.Game.UI.Menus.KindMenu;
using Chinese_Chess_v3.Game.UI.Menus.HelpMenu;
using Chinese_Chess_v3.Game.UI.Menus.MainMenu;
using Engine.UI.Core.Interfaces;
using Chinese_Chess_v3.Game.UI.Menus.Online.Panel;

using Microsoft.Extensions.DependencyInjection;

static class Program
{
    static readonly string[] ScannedFolders = { "Game/UI", "Composition", "Launcher", "Launcher.Cross" };

    // Methods whose type arguments are resolved from the ServiceProvider.
    static readonly Regex CallSite = new(@"\b(CreateDIElement|CreateDI|Show|GetRequiredService|GetService|Resolve)\s*<", RegexOptions.Compiled);

    public static int Run(string[] args)
    {
        string repo = args.Length > 0 ? args[0] : TestPaths.Repository;
        int fails = 0;
        void Check(string name, bool ok, string detail = null)
        {
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok || detail == null ? "" : "\n     " + detail));
            if (!ok) fails++;
        }

        var types = LoadTypes();
        var sites = ScanSources(repo);
        Check($"found DI call sites in the sources ({sites.Count})", sites.Count > 0);

        // 1. Build with validation.
        IServiceCollection services = NewServices();
        ServiceProvider sp = null;
        try
        {
            sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
            Check("ServiceProvider builds with ValidateOnBuild + ValidateScopes", true);
        }
        catch (Exception e)
        {
            Check("ServiceProvider builds with ValidateOnBuild + ValidateScopes", false, e.Message);
            return Finish(fails);
        }

        // 2. Resolve every closed service of ours once.
        var resolveFailures = new List<string>();
        int resolved = 0;
        foreach (var descriptor in services)
        {
            var type = descriptor.ServiceType;
            if (type.ContainsGenericParameters || !IsOurs(type))
                continue;
            try
            {
                if (sp.GetService(type) == null)
                    resolveFailures.Add($"{type.FullName}: resolved null");
                else
                    resolved++;
            }
            catch (Exception e)
            {
                resolveFailures.Add($"{type.FullName}: {e.GetType().Name}: {e.Message}");
            }
        }
        Check($"every registered service of the game resolves ({resolved})", resolveFailures.Count == 0, string.Join("\n     ", resolveFailures));

        var aiTypes = new[] { typeof(AiOpponent), typeof(AiSettings), typeof(AiDataLocator), typeof(GameSession) };
        Check("computer opponent, its settings area, the AI folder locator and the session are singleton", aiTypes.All(t =>
            services.Single(d => d.ServiceType == t).Lifetime == ServiceLifetime.Singleton));
        Check("the AI settings area is the settings set's own", ReferenceEquals(sp.GetRequiredService<AiSettings>(), sp.GetRequiredService<PlayerSettings>().Ai));

        var kindTypes = new[] { typeof(UIKindMenu), typeof(UIKindMenuHandler), typeof(UIKindMenuRenderer) };
        Check("kind menu, handler and renderer are transient", kindTypes.All(t =>
            services.Single(d => d.ServiceType == t).Lifetime == ServiceLifetime.Transient));
        var kindMenus = new[] {
            sp.GetRequiredService<UIKindMenu>(), sp.GetRequiredService<UIKindMenu>() };
        kindMenus[0].Purpose = KindMenuPurpose.SinglePlayer;
        kindMenus[1].Purpose = KindMenuPurpose.VsComputer;
        Check("kind submenus have independent purposes", kindMenus.Select(m => m.Purpose).Distinct().Count() == 2);

        Check("general settings is the only tabbed settings screen", Enum.GetNames<SettingsScreen>().SequenceEqual(new[] { "Game" }));
        Check("main menu has no standalone rule settings entry", !Enum.GetNames<MainMenuOption>().Contains("RuleSettings")
            && MainMenuPresenter.SubmenuOptions.Count == 7);
        Check("every local mode has a pre-game rules page", Enum.GetValues<GameKind>().All(kind =>
            SettingsMenuContent.RulePage(kind).Sections.Count > 0));
        Check("pre-game settings editor dependencies are registered", sp.GetService<PlayerSettings>() != null
            && sp.GetService<Engine.Configs.SettingsFile>() != null
            && sp.GetService<Chinese_Chess_v3.Game.Application.Services.IDialogService>() != null);

        var panelTypes = new[] { typeof(UIOnlinePanel), typeof(UIOnlinePanelHandler), typeof(UIOnlinePanelRenderer) };
        Check("online panel, handler and renderer are singleton", panelTypes.All(t =>
            services.Single(d => d.ServiceType == t).Lifetime == ServiceLifetime.Singleton));
        Check("removed online screens are absent", !types.ContainsKey("UILoginMenu") && !types.ContainsKey("UIOnlineMenu"));

        // 3. Every type the sources resolve is registered.
        var missing = FindUnregistered(sites, types, sp.GetRequiredService<IServiceProviderIsService>(), out var unknown, out int checkedCount);
        Check($"every type resolved by the sources is registered ({checkedCount} type uses)", missing.Count == 0, string.Join("\n     ", missing));
        Check("every resolved type name was found in the game's assemblies", unknown.Count == 0, string.Join("\n     ", unknown));

        // 4. Self-test: without a module's registration, step 3 reports where the sources resolve it
        //    (UIGameControls: the original crash; the online panel: created by the main menu).
        foreach (string module in new[] { "UIKindMenu", "UIGameControls", "UIOnlinePanel", "UIRoomMenu", "UIHelpMenu" })
        {
            var broken = NewServices();
            foreach (var d in broken.Where(d => d.ServiceType.Name == module).ToList())
                broken.Remove(d);
            using var brokenSp = broken.BuildServiceProvider();
            var brokenMissing = FindUnregistered(sites, types, brokenSp.GetRequiredService<IServiceProviderIsService>(), out _, out _);
            Check($"self-test: a removed {module} registration is reported", brokenMissing.Any(m => m.Contains(module)));
        }

        MultiplayerPageChecks.Run(sp, repo, Check);

        // After the page checks: they install the headless graphics factory and load the language file.
        var helpTypes = new[] { typeof(HelpMenuPresenter), typeof(UIHelpMenu), typeof(UIHelpMenuHandler), typeof(UIHelpMenuRenderer) };
        Check("help presenter and UI module are singleton", helpTypes.All(t =>
            services.Single(d => d.ServiceType == t).Lifetime == ServiceLifetime.Singleton));
        var helpMenu = sp.GetRequiredService<IUiFactory>().CreateDIElement<UIHelpMenu, UIHelpMenuHandler, UIHelpMenuRenderer>();
        helpMenu.Handler.OnEnter();
        Check("help UI builds two tabs and seven normal lessons without back", helpMenu.IsInitialized
            && helpMenu.TabBar.Tabs.SequenceEqual(new[] { "基礎課程", "各玩法簡介" })
            && helpMenu.TabBar.Parent == helpMenu && helpMenu.TabBar.SelectedIndex == 0
            && helpMenu.ButtonList.Select(b => b.Text).SequenceEqual(new[] {
                "棋盤與棋子", "將帥與士相", "車馬炮", "兵與卒", "將軍與解殺", "勝負與和局", "絕殺入門" })
            && helpMenu.ButtonList.All(b => b.IsEnabled));
        sp.GetRequiredService<Engine.UI.Infrastructure.NavigationManager>().Init(sp.GetRequiredService<Engine.UI.Core.Elements.UIRootNode>());
        var lessons = sp.GetRequiredService<Chinese_Chess_v3.Game.Application.Lessons.LessonPresenter>();
        var navigator = sp.GetRequiredService<Chinese_Chess_v3.Game.Application.Services.INavigator>();
        var helpButtons = helpMenu.ButtonList.ToArray();
        helpButtons[0].Handler.Action();
        Check("first lesson button opens the lesson page with previous locked", lessons.Lesson != null
            && navigator.IsShown(Chinese_Chess_v3.Game.Application.Services.ScreenId.Lesson) && !lessons.CanPreviousChapter && lessons.CanNextChapter);
        lessons.NextChapter();
        Check("next chapter unlocks previous", lessons.CanPreviousChapter);
        lessons.Open(Chinese_Chess_v3.Game.Application.Catalogs.HelpCatalog.Lessons[^1].Id);
        Check("last lesson locks next", lessons.CanPreviousChapter && !lessons.CanNextChapter);
        helpMenu.Handler.OnEnter();
        helpMenu.ScrollContainer.ScrollY = -100f;
        helpMenu.ScrollContainer.ScrollVelocity = 50f;
        helpMenu.TabBar.Handler.Select(1);
        Check("help introduction tab swaps list and resets scroll", helpMenu.TabBar.SelectedIndex == 1
            && helpMenu.ScrollContainer.ScrollY == 0f && helpMenu.ScrollContainer.ScrollVelocity == 0f
            && helpMenu.ButtonList.Select(b => b.Text).SequenceEqual(new[] {
                "傳統象棋", "揭棋", "暗棋與明棋半盤", "三國暗棋" }) && helpMenu.ButtonList.All(b => b.IsEnabled));
        helpMenu.ButtonList.First().Handler.Action();
        Check("introduction button opens its page on the introduction tab", lessons.Tab == HelpMenuTab.ModeIntroductions && lessons.Lesson != null);
        helpMenu.TabBar.Handler.Select(0);
        Check("help switches back to seven lessons", helpMenu.ButtonList.Count == 7 && helpMenu.TabBar.SelectedIndex == 0);
        helpMenu.TabBar.Handler.Select(1);
        helpMenu.Handler.OnEnter();
        Check("help reopens on lesson tab", helpMenu.TabBar.SelectedIndex == 0 && helpMenu.ButtonList.Count == 7);
        var navigation = sp.GetRequiredService<Engine.UI.Infrastructure.NavigationManager>();
        var playerSettings = sp.GetRequiredService<Chinese_Chess_v3.Game.Configs.PlayerSettings>();
        foreach (var layout in Enum.GetValues<Chinese_Chess_v3.Game.Configs.LessonLayout>())
        {
            playerSettings.Lessons.Layout = layout;
            foreach (var tab in new[] { HelpMenuTab.Lessons, HelpMenuTab.ModeIntroductions })
            {
                var chapter = tab == HelpMenuTab.Lessons
                    ? Chinese_Chess_v3.Game.Application.Catalogs.HelpCatalog.Lessons[0].Id
                    : Chinese_Chess_v3.Game.Application.Catalogs.HelpCatalog.ModeIntroductions[0].Id;
                lessons.Open(chapter);
                var main = navigation.GetScreen<UIMainMenu>();
                var page = layout == Chinese_Chess_v3.Game.Configs.LessonLayout.KeepMainMenu
                    ? main.Handler.LessonPage
                    : navigation.GetScreen<Chinese_Chess_v3.Game.UI.Lessons.UILessonPage>();
                Check("lesson setting selects layout " + layout, page != null && page.PageLayout == layout
                    && navigator.IsShown(Chinese_Chess_v3.Game.Application.Services.ScreenId.Lesson));
                Check("lesson parent matches layout " + layout,
                    layout == Chinese_Chess_v3.Game.Configs.LessonLayout.KeepMainMenu
                        ? page.Parent == main && main.Handler.IsLessonShown
                        : page.Parent != main && main.Parent == null);
                Check("lesson panel margins and width " + layout,
                    layout == Chinese_Chess_v3.Game.Configs.LessonLayout.KeepMainMenu
                        ? page.LayoutRules.Left == Chinese_Chess_v3.Game.UI.Constants.UILayoutSheet.Submenu.Panel.Left
                            && page.LayoutRules.Width.Equals(Chinese_Chess_v3.Game.UI.Constants.UILayoutSheet.Submenu.Panel.Width.Value)
                            && page.LayoutRules.Right == null && page.LayoutRules.Bottom == null
                        : page.LayoutRules.Left == Chinese_Chess_v3.Game.UI.Constants.UILayoutConstants.Lessons.Margin
                            && page.LayoutRules.Right == Chinese_Chess_v3.Game.UI.Constants.UILayoutConstants.Lessons.Margin
                            && page.LayoutRules.Bottom == Chinese_Chess_v3.Game.UI.Constants.UILayoutConstants.Lessons.Margin);
                Check("lesson content uses flexible columns " + layout, page.ScrollContainer.LayoutRules.MinWidth == 0
                    && page.BoardSlot.LayoutRules.FlexShrink == 1);
                Check("lesson text disables overscroll " + layout, !page.ScrollContainer.AllowOverscroll);
                Check("lesson section count has no trailing spacer " + layout,
                    page.ScrollContainer.Children.Count == lessons.Lesson.Sections.Length);
                Check("lesson frame controls have their own style " + layout,
                    ReferenceEquals(page.FixedButtons[1].Style, Chinese_Chess_v3.Game.UI.Constants.UILayoutStyles.Lessons.FrameButtonStyle)
                    && ReferenceEquals(page.FixedButtons[4].Style, Chinese_Chess_v3.Game.UI.Constants.UILayoutStyles.SettingsMenu.ButtonStyle)
                    && !ReferenceEquals(page.FixedButtons[1].Style, page.FixedButtons[4].Style));
                lessons.NextChapter();
                Check("chapter navigation preserves layout " + layout, page.PageLayout == layout && lessons.CanPreviousChapter);
                lessons.Back();
                var restoredHelp = (UIHelpMenu)main.Handler.Submenus[MainMenuOption.Help];
                Check("lesson back restores help tab " + layout + " " + tab,
                    navigator.IsShown(Chinese_Chess_v3.Game.Application.Services.ScreenId.MainMenu)
                    && !navigator.IsShown(Chinese_Chess_v3.Game.Application.Services.ScreenId.Lesson)
                    && !main.Handler.IsLessonShown && main.Handler.CurrentSubmenu == MainMenuOption.Help
                    && restoredHelp.TabBar.SelectedIndex == (int)tab);
            }
        }
        playerSettings.Lessons.Layout = Chinese_Chess_v3.Game.Configs.LessonLayout.KeepMainMenu;
        LocalGameChecks.Run(sp, repo, Check);
        GameLayoutChecks.Run(sp, Check);

        sp.Dispose();
        return Finish(fails);
    }

    static int Finish(int fails)
    {
        Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAIL");
        return fails == 0 ? 0 : 1;
    }

    static IServiceCollection NewServices()
    {
        var settings = new PlayerSettings();
        string path = Path.Combine(Path.GetTempPath(), "composition-check-settings.ini");
        return new ServiceCollection().AddChineseChess(settings, PlayerSettingsFile.Open(settings, path));
    }

    static bool IsOurs(Type type)
    {
        string ns = type.Namespace ?? "";
        return ns.StartsWith("Chinese_Chess_v3", StringComparison.Ordinal) || ns.StartsWith("Engine", StringComparison.Ordinal);
    }

    // The game's and the engine's types by simple name (loaded through Composition's references).
    static Dictionary<string, List<Type>> LoadTypes()
    {
        var seen = new HashSet<string>();
        var queue = new Queue<Assembly>();
        queue.Enqueue(typeof(ServiceCollectionExtensions).Assembly);
        var byName = new Dictionary<string, List<Type>>();
        while (queue.Count > 0)
        {
            var assembly = queue.Dequeue();
            if (!seen.Add(assembly.FullName))
                continue;
            Type[] all;
            try { all = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { all = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in all.Where(IsOurs))
            {
                int tick = t.Name.IndexOf('`');
                string name = tick < 0 ? t.Name : t.Name.Substring(0, tick);
                if (!byName.TryGetValue(name, out var list))
                    byName[name] = list = new List<Type>();
                list.Add(t);
            }
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (seen.Contains(reference.FullName))
                    continue;
                try { queue.Enqueue(Assembly.Load(reference)); } catch { }
            }
        }
        return byName;
    }

    sealed record Site(string File, int Line, string Method, List<string> TypeArgs);

    static List<Site> ScanSources(string repo)
    {
        var sites = new List<Site>();
        foreach (var folder in ScannedFolders)
        {
            string dir = Path.Combine(repo, folder);
            if (!Directory.Exists(dir))
                continue;
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("/bin/") || file.Contains("/obj/") || file.Contains("/DEPRECATED/"))
                    continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    string code = line.TrimStart();
                    if (code.StartsWith("//") || code.StartsWith("*") || code.StartsWith("///"))
                        continue;
                    foreach (Match m in CallSite.Matches(line))
                    {
                        int start = m.Index + m.Length;
                        string inner = ReadBalanced(line, start);
                        if (inner == null)
                            continue;
                        var args = SplitTopLevel(inner);
                        // Generic declarations (where clauses, method definitions) use type parameters, not types.
                        if (args.Any(a => Regex.IsMatch(a, @"^T([A-Z]\w*)?$")))
                            continue;
                        sites.Add(new Site(Path.GetRelativePath(repo, file), i + 1, m.Groups[1].Value, args));
                    }
                }
            }
        }
        return sites;
    }

    // The text between the '<' just before start and its matching '>' (null when not closed on this line).
    static string ReadBalanced(string line, int start)
    {
        int depth = 1;
        for (int i = start; i < line.Length; i++)
        {
            if (line[i] == '<') depth++;
            else if (line[i] == '>' && --depth == 0)
                return line.Substring(start, i - start);
        }
        return null;
    }

    static List<string> SplitTopLevel(string text)
    {
        var parts = new List<string>();
        int depth = 0, last = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<') depth++;
            else if (text[i] == '>') depth--;
            else if (text[i] == ',' && depth == 0)
            {
                parts.Add(text.Substring(last, i - last).Trim());
                last = i + 1;
            }
        }
        parts.Add(text.Substring(last).Trim());
        return parts;
    }

    // A type name as written in the source (simple or dotted, maybe generic) → the closed types it can mean.
    static List<Type> ResolveTypeName(string text, Dictionary<string, List<Type>> types)
    {
        text = text.Trim();
        int lt = text.IndexOf('<');
        string name = lt < 0 ? text : text.Substring(0, lt);
        name = name.Substring(name.LastIndexOf('.') + 1);
        if (!types.TryGetValue(name, out var candidates))
            return new List<Type>();
        if (lt < 0)
            return candidates.Where(t => !t.IsGenericTypeDefinition).ToList();

        var argTexts = SplitTopLevel(text.Substring(lt + 1, text.LastIndexOf('>') - lt - 1));
        var argTypes = argTexts.Select(a => ResolveTypeName(a, types).FirstOrDefault()).ToList();
        if (argTypes.Any(a => a == null))
            return new List<Type>();
        var result = new List<Type>();
        foreach (var definition in candidates.Where(t => t.IsGenericTypeDefinition && t.GetGenericArguments().Length == argTypes.Count))
        {
            try { result.Add(definition.MakeGenericType(argTypes.ToArray())); } catch (ArgumentException) { }
        }
        return result;
    }

    static List<string> FindUnregistered(List<Site> sites, Dictionary<string, List<Type>> types, IServiceProviderIsService isService,
        out List<string> unknown, out int checkedCount)
    {
        var missing = new List<string>();
        unknown = new List<string>();
        checkedCount = 0;
        foreach (var site in sites)
        {
            foreach (var arg in site.TypeArgs)
            {
                var candidates = ResolveTypeName(arg, types);
                if (candidates.Count == 0)
                {
                    // Not a type of the game or the engine (e.g. a BCL type): nothing to check here.
                    if (types.ContainsKey(arg.Split('<')[0].Split('.').Last()))
                        unknown.Add($"{site.File}:{site.Line} {site.Method}<{arg}>");
                    continue;
                }
                checkedCount++;
                if (!candidates.Any(isService.IsService))
                    missing.Add($"{site.File}:{site.Line} {site.Method}<...{arg}...>: {string.Join(" / ", candidates.Select(c => c.FullName))} is not registered");
            }
        }
        return missing;
    }
}
