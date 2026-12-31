using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Features.AniList.Protocol;
using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Client of the AniList authorization server
/// </summary>
/// <remarks>
/// A request is never repeated, because a code can be redeemed only once. Every failure is reported as <see cref="AniListException"/>
/// and logged without the code, the client secret and the body of the response.
/// </remarks>
public sealed class AniListOAuthClient
{
    #region Constants

    /// <summary>
    /// URL of the authorization server
    /// </summary>
    public const string BaseAddress = "https://anilist.co";

    /// <summary>
    /// Path of the page where a user grants the access
    /// </summary>
    private const string AuthorizationPath = "/api/v2/oauth/authorize";

    /// <summary>
    /// Path of the endpoint that issues the tokens
    /// </summary>
    private const string TokenPath = "/api/v2/oauth/token";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Timeout of a request
    /// </summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Lifetime of a token according to the documentation of AniList, used if the response does not contain one
    /// </summary>
    private static readonly TimeSpan _defaultLifetime = TimeSpan.FromDays(365);

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Settings of the API client
    /// </summary>
    private readonly IOptionsMonitor<AniListOptions> _options;

    /// <summary>
    /// Logger of the client
    /// </summary>
    private readonly ILogger<AniListOAuthClient> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListOAuthClient"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    /// <param name="options">Settings of the API client</param>
    /// <param name="logger">Logger of the client</param>
    public AniListOAuthClient(HttpClient client, IOptionsMonitor<AniListOptions> options, ILogger<AniListOAuthClient> logger)
    {
        _client = client;
        _options = options;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates the address of the page where a user grants the access
    /// </summary>
    /// <param name="clientId">Client ID of the API client</param>
    /// <param name="redirectUrl">Redirect URL registered for the API client</param>
    /// <param name="state">Value AniList returns together with the code</param>
    /// <returns>The absolute URL</returns>
    public static string CreateAuthorizationUrl(string clientId, string redirectUrl, string state)
    {
        return QueryHelpers.AddQueryString(BaseAddress + AuthorizationPath,
                                           new Dictionary<string, string?>
                                           {
                                               ["client_id"] = clientId,
                                               ["redirect_uri"] = redirectUrl,
                                               ["response_type"] = "code",
                                               ["state"] = state
                                           });
    }

    /// <summary>
    /// Exchanges an authorization code for an access token
    /// </summary>
    /// <param name="code">Authorization code</param>
    /// <param name="redirectUrl">Redirect URL the code was issued for</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The access token</returns>
    /// <exception cref="AniListException">No API client is configured, or AniList did not issue a token</exception>
    public async Task<AniListAccessToken> RedeemCodeAsync(string code, string redirectUrl, CancellationToken cancellationToken)
    {
        try
        {
            return await RequestTokenAsync(code, redirectUrl, cancellationToken);
        }
        catch (AniListException exception)
        {
            _logger.LogWarning(exception, "The authorization code of AniList could not be redeemed.");

            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException
                                          || (exception is OperationCanceledException && cancellationToken.IsCancellationRequested == false))
        {
            _logger.LogWarning(exception, "The authorization code of AniList could not be redeemed.");

            throw new AniListException("The authorization code of AniList could not be redeemed.", exception);
        }
    }

    /// <summary>
    /// Reads the access token of a response
    /// </summary>
    /// <param name="response">Response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The access token</returns>
    /// <exception cref="AniListException">The response is not successful or contains no token</exception>
    private static async Task<AniListAccessToken> ReadTokenAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode == false)
        {
            throw new AniListException($"AniList answered with status code {(int)response.StatusCode}.");
        }

        await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
        {
            var token = await JsonSerializer.DeserializeAsync<AniListTokenResponse>(content, JsonSerializerOptions.Web, cancellationToken);

            if (string.IsNullOrWhiteSpace(token?.AccessToken))
            {
                throw new AniListException("The response of AniList does not contain an access token.");
            }

            return new AniListAccessToken
                   {
                       Value = token.AccessToken,
                       Lifetime = token.ExpiresIn > 0
                                      ? TimeSpan.FromSeconds(token.ExpiresIn.Value)
                                      : _defaultLifetime
                   };
        }
    }

    /// <summary>
    /// Sends the request for an access token
    /// </summary>
    /// <param name="code">Authorization code</param>
    /// <param name="redirectUrl">Redirect URL the code was issued for</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The access token</returns>
    private async Task<AniListAccessToken> RequestTokenAsync(string code, string redirectUrl, CancellationToken cancellationToken)
    {
        var options = _options.CurrentValue;

        if (options.ClientId is not { } clientId
            || options.ClientSecret is not { } clientSecret
            || options.IsConfigured == false)
        {
            throw new AniListException("No AniList API client is configured.");
        }

        var body = new AniListTokenRequest
                   {
                       GrantType = "authorization_code",
                       ClientId = clientId,
                       ClientSecret = clientSecret,
                       RedirectUrl = redirectUrl,
                       Code = code
                   };

        using (var request = new HttpRequestMessage(HttpMethod.Post, TokenPath))
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

            using (var response = await _client.SendAsync(request, cancellationToken))
            {
                return await ReadTokenAsync(response, cancellationToken);
            }
        }
    }

    #endregion // Methods
}