using System.Security.Claims;

using Microsoft.AspNetCore.Components.Authorization;

namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Provides the authentication state based on the signed-in user reported by the server
/// </summary>
/// <remarks>
/// The browser only holds an HttpOnly cookie, so the client cannot inspect the session itself and asks the server instead.
/// </remarks>
public sealed class ServerAuthenticationStateProvider : AuthenticationStateProvider
{
    #region Constants

    /// <summary>
    /// Authentication type of the identity of a signed-in user
    /// </summary>
    public const string AuthenticationType = "Tsundoku";

    /// <summary>
    /// Claim type of the user ID
    /// </summary>
    public const string UserIdClaimType = "tsundoku_user_id";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Accesses the account of the signed-in user
    /// </summary>
    private readonly AccountService _accountService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerAuthenticationStateProvider"/> class
    /// </summary>
    /// <param name="accountService">Accesses the account of the signed-in user</param>
    public ServerAuthenticationStateProvider(AccountService accountService)
    {
        _accountService = accountService;
    }

    #endregion // Constructor

    #region AuthenticationStateProvider

    /// <inheritdoc/>
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var result = await _accountService.GetCurrentUserAsync();

        if (result.User == null)
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }

        var identity = new ClaimsIdentity([
                                              new Claim(ClaimTypes.Name, result.User.DisplayName),
                                              new Claim(UserIdClaimType, result.User.Id.ToString())
                                          ],
                                          AuthenticationType);

        return new AuthenticationState(new ClaimsPrincipal(identity));
    }

    #endregion // AuthenticationStateProvider
}