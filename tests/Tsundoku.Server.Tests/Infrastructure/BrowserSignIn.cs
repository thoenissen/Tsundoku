using System.Net;

using Microsoft.AspNetCore.WebUtilities;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Performs the OpenID Connect sign-in like a browser
/// </summary>
public static class BrowserSignIn
{
    #region Methods

    /// <summary>
    /// Starts the sign-in at the server and returns the redirect to the provider
    /// </summary>
    /// <param name="client">Client keeping the cookies of the browser</param>
    /// <param name="returnUrl">Local URL to return to after signing in</param>
    /// <returns>The URL of the authorization request</returns>
    public static async Task<Uri> StartAsync(HttpClient client, string returnUrl = "/")
    {
        using (var response = await client.GetAsync($"/account/login?returnUrl={Uri.EscapeDataString(returnUrl)}", TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            return response.Headers.Location ?? throw new InvalidOperationException("The sign-in did not redirect.");
        }
    }

    /// <summary>
    /// Signs in a user through the provider
    /// </summary>
    /// <param name="client">Client keeping the cookies of the browser</param>
    /// <param name="provider">Provider issuing the tokens</param>
    /// <param name="subject">Subject of the user</param>
    /// <param name="name">Display name of the user</param>
    /// <param name="returnUrl">Local URL to return to after signing in</param>
    /// <param name="acceptLanguage">Value of the <c>Accept-Language</c> header of the browser</param>
    /// <returns>The URL the server redirects to after the sign-in</returns>
    public static async Task<Uri?> SignInAsync(HttpClient client, FakeOidcProvider provider, string subject, string name, string returnUrl = "/", string? acceptLanguage = null)
    {
        var authorizationRequest = await StartAsync(client, returnUrl);

        Assert.StartsWith(provider.AuthorizationEndpoint, authorizationRequest.AbsoluteUri, StringComparison.Ordinal);

        var query = QueryHelpers.ParseQuery(authorizationRequest.Query);

        provider.IssueTokens(query["nonce"].ToString(), subject, name);

        using (var callback = new HttpRequestMessage(HttpMethod.Post, "/signin-oidc"))
        {
            callback.Content = new FormUrlEncodedContent(new Dictionary<string, string>
                                                         {
                                                             ["code"] = "authorization-code",
                                                             ["state"] = query["state"].ToString()
                                                         });

            if (acceptLanguage != null)
            {
                callback.Headers.Add("Accept-Language", acceptLanguage);
            }

            using (var response = await client.SendAsync(callback, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

                return response.Headers.Location;
            }
        }
    }

    #endregion // Methods
}