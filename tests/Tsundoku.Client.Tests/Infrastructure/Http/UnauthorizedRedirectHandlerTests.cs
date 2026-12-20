using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Infrastructure.Http;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Infrastructure.Http;

/// <summary>
/// Tests that an expired session on an API request sends the user to the sign-in
/// </summary>
public sealed class UnauthorizedRedirectHandlerTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// A rejected API request sends the user to the sign-in and returns to the current page afterwards
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedApiRequestRedirectsToSignIn()
    {
        Server.Respond(HttpMethod.Put, "/api/account/culture", HttpStatusCode.Unauthorized);
        Navigation.NavigateTo("series?type=manga");

        using (var response = await SendAsync(HttpMethod.Put, "api/account/culture"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var navigation = Navigation.History.First();

        Assert.Equal("account/login?returnUrl=%2Fseries%3Ftype%3Dmanga", navigation.Uri);
        Assert.True(navigation.Options.ForceLoad);
    }

    /// <summary>
    /// Several rejected requests navigate to the sign-in only once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedRequestsRedirectOnce()
    {
        Server.Respond(HttpMethod.Get, "/api/series", HttpStatusCode.Unauthorized);

        using (await SendAsync(HttpMethod.Get, "api/series"))
        {
        }

        using (await SendAsync(HttpMethod.Get, "api/series"))
        {
        }

        Assert.Single(Navigation.History, entry => entry.Uri.StartsWith("account/login", StringComparison.Ordinal));
    }

    /// <summary>
    /// Requests that are not rejected, are not API requests or belong to the setup API do not navigate
    /// </summary>
    /// <param name="path">Path of the request</param>
    /// <param name="statusCode">Status code of the response</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("api/series", HttpStatusCode.OK)]
    [InlineData("api/series", HttpStatusCode.Forbidden)]
    [InlineData("api/setup", HttpStatusCode.Unauthorized)]
    [InlineData("api/setup/token", HttpStatusCode.Unauthorized)]
    [InlineData("account/login", HttpStatusCode.Unauthorized)]
    public async Task OtherResponsesDoNotRedirect(string path, HttpStatusCode statusCode)
    {
        Server.Respond(HttpMethod.Post, "/" + path, statusCode);

        using (await SendAsync(HttpMethod.Post, path))
        {
        }

        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// A request handling the rejection itself does not navigate
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SuppressedRedirectDoesNotNavigate()
    {
        Server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.Unauthorized);

        using (await SendAsync(HttpMethod.Get, "api/account/me", true))
        {
        }

        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// Sends a request through the client of the application
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Path relative to the base address</param>
    /// <param name="suppressRedirect">Whether the request handles a rejection itself</param>
    /// <returns>The response</returns>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, bool suppressRedirect = false)
    {
        using (var request = new HttpRequestMessage(method, path))
        {
            if (suppressRedirect)
            {
                request.Options.Set(UnauthorizedRedirectHandler.SuppressRedirect, true);
            }

            return await Services.GetRequiredService<HttpClient>().SendAsync(request, Xunit.TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods
}