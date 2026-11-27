// MultiplayerPageChecks.cs
// Update Date: 2026/10/13
// Version: v1.0

using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

using Chinese_Chess_v3.Game.Application.Online;
using Chinese_Chess_v3.Game.Application.Texts;
using Chinese_Chess_v3.Game.UI.Constants;
using Chinese_Chess_v3.Game.UI.Menus.Online.Panel;

using Engine.Localization;
using Engine.Platform;
using Engine.UI.Constants.Core;
using Engine.UI.Core.Bases;
using Engine.UI.Core.Elements;
using Engine.UI.Core.Interfaces;

using Microsoft.Extensions.DependencyInjection;

internal static class MultiplayerPageChecks
{
    public static void Run(ServiceProvider services, string repo, Action<string, bool, string> check)
    {
        Lang.Load(System.IO.Path.Combine(repo, "Assets", "Lang"));
        GraphicsBackend.Factory = DispatchProxy.Create<IGraphicsFactory, PageGraphicsFactory>();
        var factory = services.GetRequiredService<IUiFactory>();
        var menu = services.GetRequiredService<OnlineMenuPresenter>();
        var session = services.GetRequiredService<OnlineSession>();
        var panel = factory.CreateDIElement<UIOnlinePanel, UIOnlinePanelHandler, UIOnlinePanelRenderer>();
        menu.OpenPage(OnlineMenuPage.Login);
        var visible = Visible(panel).ToArray();
        check("combined first page shows login, remember checkbox and both LAN actions",
            visible.OfType<UITextField>().Count() == 2
            && visible.OfType<UICheckbox>().Single().Text == OnlineTexts.RememberLogin
            && visible.OfType<UIButton>().Any(button => button.Text == OnlineTexts.CreateRoom)
            && visible.OfType<UIButton>().Any(button => button.Text == LanTexts.JoinRoom), null);
        check("first page has no back or logout action", !visible.OfType<UIButton>().Any(button =>
            button.Text == OnlineTexts.Back || button.Text == OnlineTexts.Logout), null);

        // Network authentication is covered by netclient-e2e; this isolates the view's logged-in state.
        typeof(OnlineSession).GetProperty(nameof(OnlineSession.State)).SetValue(session, OnlineState.LoggedIn);
        menu.OpenPage(OnlineMenuPage.GameKinds);
        visible = Visible(panel).ToArray();
        var logout = visible.OfType<UIButton>().Single(button => button.Text == OnlineTexts.Logout);
        check("logged-in first page replaces login with selection and a small distinct logout",
            !visible.OfType<UITextField>().Any() && !visible.OfType<UICheckbox>().Any()
            && visible.OfType<UIButton>().Any(button => button.Text == menu.GameKinds()[0].Label)
            && logout.LayoutRules.Width.Value < UILayoutSheet.OnlineMenu.Button.Width.Value.Value
            && logout.LayoutRules.Height.Value < UILayoutSheet.OnlineMenu.Button.Height.Value.Value
            && ReferenceEquals(logout.Style, UILayoutStyles.OnlineMenu.LogoutStyle)
            && UIPalette.LogoutFill != UIPalette.ButtonFill, null);
        check("logged-in first page keeps both LAN actions and no back button",
            visible.OfType<UIButton>().Any(button => button.Text == OnlineTexts.CreateRoom)
            && visible.OfType<UIButton>().Any(button => button.Text == LanTexts.JoinRoom)
            && !visible.OfType<UIButton>().Any(button => button.Text == OnlineTexts.Back), null);

        menu.ChooseKind(menu.GameKinds()[0].Id);
        check("online modes keep their back button", Visible(panel).OfType<UIButton>()
            .Any(button => button.Text == OnlineTexts.Back), null);
        menu.OpenPage(OnlineMenuPage.Lobby);
        check("online lobby visibly offers room number entry, search refresh and room creation",
            Visible(panel).OfType<UITextField>().Any()
            && Visible(panel).OfType<UIButton>().Any(button => button.Text == OnlineTexts.Join)
            && Visible(panel).OfType<UIButton>().Any(button => button.Text == OnlineTexts.CreateRoom)
            && Visible(panel).OfType<UIButton>().Any(button => button.Text == OnlineTexts.Refresh), null);

        menu.OpenPage(OnlineMenuPage.Lan);
        check("LAN browser shows number/address and search without pre-room settings",
            Visible(panel).OfType<UITextField>().Count() == 2
            && Visible(panel).OfType<UIButton>().Any(button => button.Text == LanTexts.Search)
            && Visible(panel).OfType<UIButton>().Any(button => button.Text == OnlineTexts.Join)
            && !Visible(panel).OfType<UIToggleSwitch>().Any()
            && !Visible(panel).OfType<UIButton>().Any(button => button.Text == OnlineTexts.CreateRoom), null);
        menu.Back();
        check("LAN browser back returns to the logged-in combined first page", menu.IsFirstPage && menu.IsLoggedIn, null);
        typeof(OnlineSession).GetProperty(nameof(OnlineSession.State)).SetValue(session, OnlineState.LoggedOut);
    }

    private static IEnumerable<UIElementBase> Visible(UIElementBase element)
    {
        if (element.LayoutRules.Display == DisplayMode.None)
            yield break;
        yield return element;
        foreach (var child in element.Children)
            foreach (var descendant in Visible(child))
                yield return descendant;
    }
}

public class PageGraphicsFactory : DispatchProxy
{
    protected override object Invoke(MethodInfo method, object[] args) => method.Name switch
    {
        "CreateFont" => new PageFont((float)args[1], (FontStyleFlags)args[2]),
        "CreateMeasurementContext" => DispatchProxy.Create<IGraphics, PageMeasurement>(),
        _ => null,
    };
}

public class PageMeasurement : DispatchProxy
{
    protected override object Invoke(MethodInfo method, object[] args) =>
        method.Name == "MeasureString" ? new SizeF(100f, 24f) : null;
}

internal sealed class PageFont : IFont
{
    public IFontFamily FontFamily => null;
    public float Size { get; }
    public FontStyleFlags Style { get; }
    public float Height => Size;
    public PageFont(float size, FontStyleFlags style) { Size = size; Style = style; }
    public void Dispose() { }
}
