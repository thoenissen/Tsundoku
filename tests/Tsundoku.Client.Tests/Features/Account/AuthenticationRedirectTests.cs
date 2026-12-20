using System.Net;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Api;

namespace Tsundoku.Client.Tests.Features.Account;

/// <summary>
/// Tests the redirect shown instead of pages the user is not authorized for
/// </summary>
public sealed class AuthenticationRedirectTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// An unauthenticated user is sent to the sign-in of the server and returns to the current page afterwards
    /// </summary>
    [Fact]
    public void UnauthenticatedUserIsSentToSignIn()
    {
        Server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.Unauthorized);
        Navigation.NavigateTo("series?type=manga");

        var cut = Render<AuthenticationRedirect>();

        cut.WaitForAssertion(() =>
                             {
                                 var navigation = Navigation.History.First();

                                 Assert.Equal("account/login?returnUrl=%2Fseries%3Ftype%3Dmanga", navigation.Uri);
                                 Assert.True(navigation.Options.ForceLoad);
                             });

        Assert.Single(Navigation.History, entry => entry.Uri.StartsWith(AccountService.LoginPath, StringComparison.Ordinal));
    }

    /// <summary>
    /// A server in setup mode opens the setup wizard
    /// </summary>
    [Fact]
    public void SetupModeOpensSetup()
    {
        Server.Respond(HttpMethod.Get,
                       "/api/account/me",
                       _ =>
                       {
                           var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

                           response.Headers.Add(ApiHeaders.SetupRequired, "true");

                           return response;
                       });

        var cut = Render<AuthenticationRedirect>();

        cut.WaitForAssertion(() => Assert.Equal("setup", Navigation.History.FirstOrDefault()?.Uri));
    }

    /// <summary>
    /// An unreachable server is reported with a retry button that reloads the application
    /// </summary>
    [Fact]
    public void UnreachableServerIsReported()
    {
        Server.Fail(HttpMethod.Get, "/api/account/me");

        var cut = Render<AuthenticationRedirect>();

        cut.WaitForAssertion(() => cut.Find("p").MarkupMatches("<p>The server cannot be reached.</p>"));

        cut.Find("button").Click();

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    #endregion // Methods
}