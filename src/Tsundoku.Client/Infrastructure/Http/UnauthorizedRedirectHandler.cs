using System.Net;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Account;

namespace Tsundoku.Client.Infrastructure.Http;

/// <summary>
/// Sends the user to the sign-in when the server rejects an API request because the session has expired
/// </summary>
/// <remarks>
/// The setup API is excluded, because it never requires a session. A request can handle a <c>401</c> response itself by setting
/// <see cref="SuppressRedirect"/>, as the startup request of the signed-in user does.
/// </remarks>
public sealed class UnauthorizedRedirectHandler : DelegatingHandler
{
    #region Constants

    /// <summary>
    /// Path prefix of the API
    /// </summary>
    private const string ApiPathPrefix = "/api/";

    /// <summary>
    /// Path of the setup API
    /// </summary>
    private const string SetupPath = "/api/setup";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Option of a request that handles a <c>401</c> response itself instead of redirecting to the sign-in
    /// </summary>
    public static readonly HttpRequestOptionsKey<bool> SuppressRedirect = new("Tsundoku.SuppressUnauthorizedRedirect");

    /// <summary>
    /// Navigates to the sign-in
    /// </summary>
    private readonly NavigationManager _navigation;

    /// <summary>
    /// Whether the navigation to the sign-in has already been started
    /// </summary>
    private bool _isRedirecting;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnauthorizedRedirectHandler"/> class
    /// </summary>
    /// <param name="navigation">Navigates to the sign-in</param>
    public UnauthorizedRedirectHandler(NavigationManager navigation)
    {
        _navigation = navigation;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Checks whether a rejected request requires a new sign-in
    /// </summary>
    /// <param name="request">Rejected request</param>
    /// <returns><see langword="true"/> if the request is an API request outside of the setup API that does not handle the rejection itself</returns>
    private static bool RequiresSignIn(HttpRequestMessage request)
    {
        if (request.Options.TryGetValue(SuppressRedirect, out var isSuppressed)
            && isSuppressed)
        {
            return false;
        }

        if (request.RequestUri == null
            || request.RequestUri.IsAbsoluteUri == false)
        {
            return false;
        }

        var path = request.RequestUri.AbsolutePath;

        if (path.StartsWith(ApiPathPrefix, StringComparison.OrdinalIgnoreCase) == false)
        {
            return false;
        }

        return path.Equals(SetupPath, StringComparison.OrdinalIgnoreCase) == false
               && path.StartsWith(SetupPath + "/", StringComparison.OrdinalIgnoreCase) == false;
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized
            && _isRedirecting == false
            && RequiresSignIn(request))
        {
            _isRedirecting = true;

            var returnUrl = "/" + _navigation.ToBaseRelativePath(_navigation.Uri);

            _navigation.NavigateTo(AccountService.GetLoginUrl(returnUrl), true);
        }

        return response;
    }

    #endregion // HttpMessageHandler
}