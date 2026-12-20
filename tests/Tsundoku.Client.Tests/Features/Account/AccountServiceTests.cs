using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Account;

namespace Tsundoku.Client.Tests.Features.Account;

/// <summary>
/// Tests how <see cref="AccountService"/> interprets the responses of the server
/// </summary>
public sealed class AccountServiceTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// A signed-in user is returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SignedInUserIsReturned()
    {
        var user = new CurrentUserResponse
                   {
                       Id = Guid.CreateVersion7(),
                       DisplayName = "Alice",
                       Culture = "de"
                   };

        Server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.OK, user);

        var result = await GetService().GetCurrentUserAsync();

        Assert.Equal(CurrentUserStatus.Authenticated, result.Status);
        Assert.Equal("Alice", result.User?.DisplayName);
        Assert.Equal(ApiHeaders.CsrfValue, Assert.Single(Server.Requests).Headers[ApiHeaders.Csrf]);
    }

    /// <summary>
    /// The responses of the server are mapped to the status of the user
    /// </summary>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="setupRequired">Whether the response carries the setup header</param>
    /// <param name="expected">Expected status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false, CurrentUserStatus.Unauthenticated)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true, CurrentUserStatus.SetupRequired)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false, CurrentUserStatus.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, false, CurrentUserStatus.Unavailable)]
    public async Task ResponseIsMappedToStatus(HttpStatusCode statusCode, bool setupRequired, CurrentUserStatus expected)
    {
        Server.Respond(HttpMethod.Get,
                       "/api/account/me",
                       _ =>
                       {
                           var response = new HttpResponseMessage(statusCode);

                           if (setupRequired)
                           {
                               response.Headers.Add(ApiHeaders.SetupRequired, "true");
                           }

                           return response;
                       });

        var result = await GetService().GetCurrentUserAsync();

        Assert.Equal(expected, result.Status);
        Assert.Null(result.User);
        Assert.Empty(Navigation.History);
    }

    /// <summary>
    /// An unreachable server is reported as unavailable
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableServerIsUnavailable()
    {
        Server.Fail(HttpMethod.Get, "/api/account/me");

        Assert.Equal(CurrentUserStatus.Unavailable, (await GetService().GetCurrentUserAsync()).Status);
    }

    /// <summary>
    /// The user is loaded once until the cache is reset
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UserIsCachedUntilReset()
    {
        Server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.Unauthorized);

        var service = GetService();

        await service.GetCurrentUserAsync();
        await service.GetCurrentUserAsync();

        Assert.Single(Server.Requests);

        service.Reset();

        await service.GetCurrentUserAsync();

        Assert.Equal(2, Server.Requests.Count);
    }

    /// <summary>
    /// Changing the culture sends the culture to the server
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CultureIsSentToServer()
    {
        Server.Respond(HttpMethod.Put, "/api/account/culture", HttpStatusCode.NoContent);

        Assert.True(await GetService().UpdateCultureAsync("de"));
        Assert.Contains("\"de\"", Assert.Single(Server.Requests).Body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The sign-in URL carries the escaped return URL
    /// </summary>
    [Fact]
    public void LoginUrlCarriesReturnUrl()
    {
        Assert.Equal("account/login?returnUrl=%2Fseries%3Ftype%3Dmanga", AccountService.GetLoginUrl("/series?type=manga"));
    }

    /// <summary>
    /// Gets the account service
    /// </summary>
    /// <returns>The account service</returns>
    private AccountService GetService()
    {
        return Services.GetRequiredService<AccountService>();
    }

    #endregion // Methods
}