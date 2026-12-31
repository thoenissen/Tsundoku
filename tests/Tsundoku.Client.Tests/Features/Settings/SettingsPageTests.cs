using System.Net;

using Microsoft.JSInterop;

using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.AniList;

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

        Server.Respond(HttpMethod.Get,
                       "/api/anilist/link",
                       HttpStatusCode.OK,
                       new AniListLinkResponse
                       {
                           IsConfigured = true
                       });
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
    /// The page contains the section that links an AniList account
    /// </summary>
    [Fact]
    public void RendersAniListLink()
    {
        var cut = Render<SettingsPage>();

        cut.WaitForAssertion(() => Assert.Contains("Link AniList account", cut.Find("#anilist-link").TextContent, StringComparison.Ordinal));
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

        Assert.Contains("\"de\"", Server.Requests.Single(request => request.Method == HttpMethod.Put).Body, StringComparison.Ordinal);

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

    /// <summary>
    /// While the change is pending the new language stays selected, and after a failure the current language is selected again
    /// </summary>
    [Fact]
    public void FailedChangeRestoresSelection()
    {
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        Server.RespondAsync(HttpMethod.Put, "/api/account/culture", _ => response.Task);

        var cut = Render<SettingsPage>();

        Assert.Equal("en", cut.Find("#settings-language").GetAttribute("value"));

        cut.Find("#settings-language").Change("de");

        cut.WaitForAssertion(() =>
                             {
                                 Assert.Equal("de", cut.Find("#settings-language").GetAttribute("value"));
                                 Assert.True(cut.Find("#settings-language").HasAttribute("disabled"));
                             });

        response.SetResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        cut.WaitForAssertion(() =>
                             {
                                 Assert.Equal("en", cut.Find("#settings-language").GetAttribute("value"));
                                 Assert.False(cut.Find("#settings-language").HasAttribute("disabled"));
                                 Assert.NotEmpty(cut.FindAll("[role=alert]"));
                             });
    }

    /// <summary>
    /// When the browser storage is not available, the change is reported as failed and the page stays usable
    /// </summary>
    [Fact]
    public void UnavailableBrowserStorageIsReported()
    {
        Server.Respond(HttpMethod.Put, "/api/account/culture", HttpStatusCode.NoContent);
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("The storage is not available."));

        var cut = Render<SettingsPage>();

        cut.Find("#settings-language").Change("de");

        cut.WaitForAssertion(() => Assert.Contains("could not be changed", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.False(cut.Find("#settings-language").HasAttribute("disabled"));
        Assert.Equal("en", cut.Find("#settings-language").GetAttribute("value"));
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// The about section names the application and its version
    /// </summary>
    [Fact]
    public void AboutSectionNamesApplication()
    {
        var cut = Render<SettingsPage>();

        Assert.Contains(cut.FindAll("h2"), heading => heading.TextContent == "About Tsundoku");
    }

    #endregion // Methods
}