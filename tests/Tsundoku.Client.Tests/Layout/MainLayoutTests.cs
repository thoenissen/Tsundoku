using System.Net;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Layout;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;

namespace Tsundoku.Client.Tests.Layout;

/// <summary>
/// Tests the layout of the application
/// </summary>
public sealed class MainLayoutTests : ClientTestContext
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MainLayoutTests"/> class
    /// </summary>
    public MainLayoutTests()
    {
        AddAuthorization().SetAuthorized("Alice");
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The navigation links to all main areas of the application
    /// </summary>
    [Fact]
    public void NavigationLinksToMainAreas()
    {
        StubUser("en");

        var cut = RenderLayout();
        var links = cut.FindAll(".app-nav a").Select(link => link.GetAttribute("href")).ToList();

        Assert.Equal([string.Empty, "series", "scan", "orders", "suggestions", "settings"], links);
        Assert.Equal("Main navigation", cut.Find(".app-nav").GetAttribute("aria-label"));
    }

    /// <summary>
    /// The app bar shows the signed-in user and a sign-out form posting to the server
    /// </summary>
    [Fact]
    public void AppBarShowsUserAndSignOut()
    {
        StubUser("en");

        var cut = RenderLayout();

        Assert.Equal("Alice", cut.Find(".app-bar__user").TextContent);
        Assert.Equal("account/logout", cut.Find(".app-bar__sign-out").GetAttribute("action"));
        Assert.Equal("post", cut.Find(".app-bar__sign-out").GetAttribute("method"));
        Assert.Contains("Page content", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// When the culture of the user differs from the current culture, it is stored and the application is reloaded
    /// </summary>
    [Fact]
    public void DifferentUserCultureReloadsApplication()
    {
        StubUser("de");

        var cut = RenderLayout();

        cut.WaitForAssertion(() => Assert.True(Navigation.History.FirstOrDefault()?.Options.ForceLoad));

        var invocation = JSInterop.VerifyInvoke("localStorage.setItem");

        Assert.Equal([CultureService.StorageKey, "de"], invocation.Arguments);
    }

    /// <summary>
    /// When the culture of the user is already applied, the application is not reloaded
    /// </summary>
    [Fact]
    public void MatchingUserCultureKeepsApplication()
    {
        StubUser("en");

        RenderLayout();

        Assert.Empty(Navigation.History);
        JSInterop.VerifyNotInvoke("localStorage.setItem");
    }

    /// <summary>
    /// Lets the server return the signed-in user
    /// </summary>
    /// <param name="culture">Culture of the user</param>
    private void StubUser(string culture)
    {
        Server.Respond(HttpMethod.Get,
                       "/api/account/me",
                       HttpStatusCode.OK,
                       new CurrentUserResponse
                       {
                           Id = Guid.CreateVersion7(),
                           DisplayName = "Alice",
                           Culture = culture
                       });
    }

    /// <summary>
    /// Renders the layout around a page
    /// </summary>
    /// <returns>The rendered layout</returns>
    private IRenderedComponent<MainLayout> RenderLayout()
    {
        RenderFragment body = builder => builder.AddContent(0, "Page content");

        return Render<MainLayout>(parameters => parameters.Add(layout => layout.Body, body));
    }

    #endregion // Methods
}