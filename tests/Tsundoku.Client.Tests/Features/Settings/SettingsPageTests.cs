using System.Net;

using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Settings;

/// <summary>
/// Tests the personal settings page
/// </summary>
public sealed class SettingsPageTests : ClientTestContext
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsPageTests"/> class
    /// </summary>
    public SettingsPageTests()
    {
        AddAuthorization().SetAuthorized("Alice");
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The page offers both languages, the signed-in user and the sign-out
    /// </summary>
    [Fact]
    public void RendersLanguagesAndAccount()
    {
        var cut = Render<SettingsPage>();

        Assert.Equal(["en", "de"], cut.FindAll("#settings-language option").Select(option => option.GetAttribute("value")));
        Assert.Contains("Signed in as Alice.", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("account/logout", cut.Find("form").GetAttribute("action"));
        Assert.Equal("post", cut.Find("form").GetAttribute("method"));
    }

    /// <summary>
    /// Selecting a language stores it for the user and in the browser, then reloads the application
    /// </summary>
    [Fact]
    public void ChangingLanguageStoresItAndReloads()
    {
        Server.Respond(HttpMethod.Put, "/api/account/culture", HttpStatusCode.NoContent);

        var cut = Render<SettingsPage>();

        cut.Find("#settings-language").Change("de");

        cut.WaitForAssertion(() => Assert.True(Navigation.History.FirstOrDefault()?.Options.ForceLoad));

        Assert.Contains("\"de\"", Server.Requests.Single().Body, StringComparison.Ordinal);

        var invocation = JSInterop.VerifyInvoke("localStorage.setItem");

        Assert.Equal([CultureService.StorageKey, "de"], invocation.Arguments);
    }

    /// <summary>
    /// A failed change is reported and the application is not reloaded
    /// </summary>
    [Fact]
    public void FailedChangeIsReported()
    {
        Server.Respond(HttpMethod.Put, "/api/account/culture", HttpStatusCode.InternalServerError);

        var cut = Render<SettingsPage>();

        cut.Find("#settings-language").Change("de");

        cut.WaitForAssertion(() => Assert.Contains("could not be changed", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(Navigation.History);
    }

    #endregion // Methods
}