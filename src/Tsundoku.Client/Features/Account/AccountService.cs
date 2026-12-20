using System.Net;
using System.Net.Http.Json;

using Tsundoku.Client.Infrastructure.Http;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Account;

namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Accesses the account of the signed-in user on the server
/// </summary>
public sealed class AccountService
{
    #region Constants

    /// <summary>
    /// Path of the sign-in endpoint of the server
    /// </summary>
    public const string LoginPath = "account/login";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Pending or completed request of the signed-in user
    /// </summary>
    private Task<CurrentUserResult>? _currentUser;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AccountService"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public AccountService(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Builds the URL of the sign-in endpoint
    /// </summary>
    /// <param name="returnUrl">Local URL to return to after signing in</param>
    /// <returns>The URL of the sign-in endpoint</returns>
    public static string GetLoginUrl(string returnUrl)
    {
        return $"{LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}";
    }

    /// <summary>
    /// Gets the signed-in user; the result is cached until <see cref="Reset"/> is called
    /// </summary>
    /// <returns>The result of loading the user</returns>
    public Task<CurrentUserResult> GetCurrentUserAsync()
    {
        return _currentUser ??= LoadCurrentUserAsync();
    }

    /// <summary>
    /// Discards the cached user, so the next request loads it again
    /// </summary>
    public void Reset()
    {
        _currentUser = null;
    }

    /// <summary>
    /// Changes the culture of the user interface of the signed-in user
    /// </summary>
    /// <param name="culture">New culture</param>
    /// <returns><see langword="true"/> if the culture was changed</returns>
    public async Task<bool> UpdateCultureAsync(string culture)
    {
        try
        {
            var request = new UpdateCultureRequest
                          {
                              Culture = culture
                          };

            using (var response = await _client.PutAsJsonAsync("api/account/culture", request))
            {
                return response.IsSuccessStatusCode;
            }
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <summary>
    /// Creates a result without a user
    /// </summary>
    /// <param name="status">Outcome of loading the user</param>
    /// <returns>The result</returns>
    private static CurrentUserResult Result(CurrentUserStatus status)
    {
        return new CurrentUserResult
               {
                   Status = status
               };
    }

    /// <summary>
    /// Interprets the response of the request of the signed-in user
    /// </summary>
    /// <param name="response">Response of the server</param>
    /// <returns>The result of loading the user</returns>
    private static async Task<CurrentUserResult> InterpretCurrentUserResponseAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var user = await response.Content.ReadFromJsonAsync<CurrentUserResponse>();

            return user == null
                       ? Result(CurrentUserStatus.Unavailable)
                       : new CurrentUserResult
                         {
                             Status = CurrentUserStatus.Authenticated,
                             User = user
                         };
        }

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            return Result(CurrentUserStatus.Unauthenticated);
        }

        if (response.StatusCode == HttpStatusCode.ServiceUnavailable
            && response.Headers.Contains(ApiHeaders.SetupRequired))
        {
            return Result(CurrentUserStatus.SetupRequired);
        }

        return Result(CurrentUserStatus.Unavailable);
    }

    /// <summary>
    /// Loads the signed-in user from the server
    /// </summary>
    /// <returns>The result of loading the user</returns>
    private async Task<CurrentUserResult> LoadCurrentUserAsync()
    {
        try
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, "api/account/me"))
            {
                // A missing session is handled by the authentication redirect, which also covers anonymous pages such as the setup.
                request.Options.Set(UnauthorizedRedirectHandler.SuppressRedirect, true);

                using (var response = await _client.SendAsync(request))
                {
                    return await InterpretCurrentUserResponseAsync(response);
                }
            }
        }
        catch (HttpRequestException)
        {
            return Result(CurrentUserStatus.Unavailable);
        }
    }

    #endregion // Methods
}