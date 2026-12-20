using System.Net;
using System.Text.Json;

using Tsundoku.Client.Features.Setup;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Tests.Features.Setup;

/// <summary>
/// Tests the first-run setup wizard
/// </summary>
public sealed class SetupPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Setup token accepted by the stubbed server
    /// </summary>
    private const string Token = "0123456789abcdef0123456789abcdef";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The wizard reports when the setup is not available
    /// </summary>
    [Fact]
    public void CompletedSetupIsReported()
    {
        Server.Respond(HttpMethod.Get, "/api/setup", HttpStatusCode.NotFound);

        var cut = Render<SetupPage>();

        cut.WaitForAssertion(() => Assert.Contains("already been completed", cut.Markup, StringComparison.Ordinal));
    }

    /// <summary>
    /// A server error while loading the state is reported with a retry instead of claiming the setup is completed
    /// </summary>
    [Fact]
    public void ServerErrorWhileLoadingCanBeRetried()
    {
        Server.Respond(HttpMethod.Get, "/api/setup", HttpStatusCode.InternalServerError);

        var cut = Render<SetupPage>();

        cut.WaitForAssertion(() => Assert.Contains("could not be loaded", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain("already been completed", cut.Markup, StringComparison.Ordinal);

        StubStatus();
        cut.Find("button").Click();

        cut.WaitForElement("#setup-token");
    }

    /// <summary>
    /// An unreachable server while loading the state is reported
    /// </summary>
    [Fact]
    public void UnreachableServerWhileLoadingIsReported()
    {
        Server.Fail(HttpMethod.Get, "/api/setup");

        var cut = Render<SetupPage>();

        cut.WaitForAssertion(() => Assert.Contains("could not be loaded", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
    }

    /// <summary>
    /// A setup completed elsewhere in the meantime is reported as completed when saving
    /// </summary>
    [Fact]
    public void SetupCompletedElsewhereIsReported()
    {
        Server.Respond(HttpMethod.Post, "/api/setup", HttpStatusCode.NotFound);

        var cut = RenderSettingsStep();

        EnterSettings(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("already been completed", cut.Markup, StringComparison.Ordinal));
        Assert.DoesNotContain("cannot be reached", cut.Markup, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("form"));
    }

    /// <summary>
    /// A server error without a reason is reported as a failed request
    /// </summary>
    [Fact]
    public void ServerErrorWhileSavingIsExplained()
    {
        Server.Respond(HttpMethod.Post, "/api/setup", HttpStatusCode.InternalServerError);

        var cut = RenderSettingsStep();

        EnterSettings(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("reported an error", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
    }

    /// <summary>
    /// A wrong setup token is rejected with a message
    /// </summary>
    [Fact]
    public void WrongTokenIsRejected()
    {
        StubStatus();
        Server.Respond(HttpMethod.Post,
                       "/api/setup/token",
                       HttpStatusCode.Unauthorized,
                       new SetupErrorResponse
                       {
                           Error = SetupError.InvalidSetupToken
                       });

        var cut = Render<SetupPage>();

        cut.WaitForElement("#setup-token").Change("wrong");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("The setup token is invalid", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Equal("wrong", Server.Requests.Last().Headers[ApiHeaders.SetupToken]);
    }

    /// <summary>
    /// A valid token opens the settings, prefilled with the public base URL detected by the server
    /// </summary>
    [Fact]
    public void ValidTokenOpensSettings()
    {
        var cut = RenderSettingsStep();

        Assert.Equal("https://app.example.com", cut.Find("#setup-public-base-url").GetAttribute("value"));
        Assert.Contains("https://app.example.com/signin-oidc", cut.Markup, StringComparison.Ordinal);
        Assert.Contains("https://app.example.com/signout-callback-oidc", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A rejected authority is explained
    /// </summary>
    [Fact]
    public void UnreachableAuthorityIsExplained()
    {
        Server.Respond(HttpMethod.Post,
                       "/api/setup",
                       HttpStatusCode.BadRequest,
                       new SetupErrorResponse
                       {
                           Error = SetupError.AuthorityUnreachable
                       });

        var cut = RenderSettingsStep();

        EnterSettings(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("The authority cannot be reached", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.DoesNotContain(Navigation.History, entry => entry.Options.ForceLoad);
    }

    /// <summary>
    /// An unreachable server is explained
    /// </summary>
    [Fact]
    public void ConnectionErrorIsExplained()
    {
        Server.Fail(HttpMethod.Post, "/api/setup");

        var cut = RenderSettingsStep();

        EnterSettings(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Contains("The server cannot be reached", cut.Find("[role=alert]").TextContent, StringComparison.Ordinal));
    }

    /// <summary>
    /// Saving the settings sends them with the token and redirects to the sign-in
    /// </summary>
    [Fact]
    public void SavedSettingsRedirectToSignIn()
    {
        Server.Respond(HttpMethod.Post, "/api/setup", HttpStatusCode.NoContent);

        var cut = RenderSettingsStep();

        EnterSettings(cut);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
                             {
                                 var navigation = Navigation.History.First();

                                 Assert.Equal("account/login?returnUrl=%2F", navigation.Uri);
                                 Assert.True(navigation.Options.ForceLoad);
                             });

        var request = Server.Requests.Last(entry => entry.Path == "/api/setup" && entry.Method == HttpMethod.Post);
        var settings = JsonSerializer.Deserialize<SetupRequest>(request.Body ?? string.Empty, JsonSerializerOptions.Web);

        Assert.Equal(Token, request.Headers[ApiHeaders.SetupToken]);
        Assert.NotNull(settings);
        Assert.Equal("https://auth.example.com/realms/tsundoku", settings.Authority);
        Assert.Equal("tsundoku-web", settings.ClientId);
        Assert.Equal("secret", settings.ClientSecret);
        Assert.Equal("https://app.example.com", settings.PublicBaseUrl);
    }

    /// <summary>
    /// Fills in the settings
    /// </summary>
    /// <param name="cut">Rendered wizard</param>
    private static void EnterSettings(IRenderedComponent<SetupPage> cut)
    {
        cut.Find("#setup-authority").Change("https://auth.example.com/realms/tsundoku");
        cut.Find("#setup-client-id").Change("tsundoku-web");
        cut.Find("#setup-client-secret").Change("secret");
    }

    /// <summary>
    /// Lets the server report an available setup
    /// </summary>
    private void StubStatus()
    {
        Server.Respond(HttpMethod.Get,
                       "/api/setup",
                       HttpStatusCode.OK,
                       new SetupStatusResponse
                       {
                           SuggestedPublicBaseUrl = "https://app.example.com"
                       });
    }

    /// <summary>
    /// Renders the wizard and enters a valid setup token
    /// </summary>
    /// <returns>The rendered wizard showing the settings</returns>
    private IRenderedComponent<SetupPage> RenderSettingsStep()
    {
        StubStatus();
        Server.Respond(HttpMethod.Post, "/api/setup/token", HttpStatusCode.NoContent);

        var cut = Render<SetupPage>();

        cut.WaitForElement("#setup-token").Change(Token);
        cut.Find("form").Submit();
        cut.WaitForElement("#setup-authority");

        return cut;
    }

    #endregion // Methods
}