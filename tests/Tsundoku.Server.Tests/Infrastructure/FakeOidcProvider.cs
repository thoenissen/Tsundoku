using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Tsundoku.Server.Infrastructure.Settings;

using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// OpenID Connect provider stubbed with WireMock.Net, which mimics a Keycloak realm
/// </summary>
public sealed class FakeOidcProvider : IDisposable
{
    #region Constants

    /// <summary>
    /// Client ID registered at the provider
    /// </summary>
    public const string ClientId = "tsundoku-web";

    /// <summary>
    /// Client secret registered at the provider
    /// </summary>
    public const string ClientSecret = "client-secret-0123456789";

    /// <summary>
    /// Path of the realm
    /// </summary>
    private const string RealmPath = "/realms/tsundoku";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Server stubbing the provider
    /// </summary>
    private readonly WireMockServer _server;

    /// <summary>
    /// Key pair signing the ID tokens
    /// </summary>
    private readonly RSA _rsa;

    /// <summary>
    /// Key signing the ID tokens
    /// </summary>
    private readonly RsaSecurityKey _signingKey;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="FakeOidcProvider"/> class and starts the provider
    /// </summary>
    public FakeOidcProvider()
    {
        _server = WireMockServer.Start();
        _rsa = RSA.Create(2048);
        _signingKey = new RsaSecurityKey(_rsa)
                      {
                          KeyId = "test-key"
                      };

        StubDiscoveryDocument(Authority);
        StubSigningKeys();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Authority (issuer) of the realm
    /// </summary>
    public string Authority => _server.Url + RealmPath;

    /// <summary>
    /// Authorization endpoint of the realm
    /// </summary>
    public string AuthorizationEndpoint => Authority + "/protocol/openid-connect/auth";

    /// <summary>
    /// End session endpoint of the realm
    /// </summary>
    public string EndSessionEndpoint => Authority + "/protocol/openid-connect/logout";

    /// <summary>
    /// Base URL of the server stubbing the provider
    /// </summary>
    public string ServerUrl => _server.Url ?? throw new InvalidOperationException("The provider is not running.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates configuration values that configure the server to sign in through this provider
    /// </summary>
    /// <returns>The configuration values</returns>
    public Dictionary<string, string> CreateSettings()
    {
        return new Dictionary<string, string>
               {
                   [SystemSettingKeys.OidcAuthority] = Authority,
                   [SystemSettingKeys.OidcClientId] = ClientId,
                   [SystemSettingKeys.OidcClientSecret] = ClientSecret,
                   [$"{OidcOptions.SectionName}:{nameof(OidcOptions.RequireHttpsMetadata)}"] = "false"
               };
    }

    /// <summary>
    /// Lets the token endpoint issue an ID token for a user
    /// </summary>
    /// <param name="nonce">Nonce of the authorization request</param>
    /// <param name="subject">Subject of the user</param>
    /// <param name="name">Display name of the user</param>
    public void IssueTokens(string nonce, string subject, string name)
    {
        var descriptor = new SecurityTokenDescriptor
                         {
                             Issuer = Authority,
                             Audience = ClientId,
                             IssuedAt = DateTime.UtcNow,
                             NotBefore = DateTime.UtcNow,
                             Expires = DateTime.UtcNow.AddMinutes(5),
                             Claims = new Dictionary<string, object>
                                      {
                                          ["sub"] = subject,
                                          ["name"] = name,
                                          ["preferred_username"] = subject,
                                          ["nonce"] = nonce
                                      },
                             SigningCredentials = new SigningCredentials(_signingKey, SecurityAlgorithms.RsaSha256)
                         };

        var idToken = new JsonWebTokenHandler().CreateToken(descriptor);
        var body = new
                   {
                       access_token = "access-token",
                       token_type = "Bearer",
                       expires_in = 300,
                       id_token = idToken
                   };

        _server.Given(Request.Create().WithPath(RealmPath + "/protocol/openid-connect/token").UsingPost())
               .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(JsonSerializer.Serialize(body)));
    }

    /// <summary>
    /// Gets the bodies of all requests sent to the token endpoint
    /// </summary>
    /// <returns>The form-encoded bodies</returns>
    public IReadOnlyList<string> GetTokenRequestBodies()
    {
        return _server.LogEntries
                      .Where(entry => entry.RequestMessage?.Path == RealmPath + "/protocol/openid-connect/token")
                      .Select(entry => entry.RequestMessage?.Body ?? string.Empty)
                      .ToList();
    }

    /// <summary>
    /// Serves a discovery document under a path of the provider
    /// </summary>
    /// <param name="issuer">Issuer reported by the document</param>
    /// <param name="realmPath">Path of the realm serving the document</param>
    /// <param name="delay">Time the provider waits before it responds</param>
    public void StubDiscoveryDocument(string issuer, string realmPath = RealmPath, TimeSpan? delay = null)
    {
        var document = new Dictionary<string, object>
                       {
                           ["issuer"] = issuer,
                           ["authorization_endpoint"] = AuthorizationEndpoint,
                           ["token_endpoint"] = Authority + "/protocol/openid-connect/token",
                           ["jwks_uri"] = Authority + "/protocol/openid-connect/certs",
                           ["end_session_endpoint"] = EndSessionEndpoint,
                           ["response_types_supported"] = new[] { "code" },
                           ["subject_types_supported"] = new[] { "public" },
                           ["id_token_signing_alg_values_supported"] = new[] { "RS256" }
                       };

        var response = Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(JsonSerializer.Serialize(document));

        if (delay != null)
        {
            response = response.WithDelay(delay.Value);
        }

        _server.Given(Request.Create().WithPath(realmPath + "/.well-known/openid-configuration").UsingGet())
               .RespondWith(response);
    }

    /// <summary>
    /// Serves an arbitrary response under a path of the provider
    /// </summary>
    /// <param name="path">Path</param>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body of the response</param>
    public void StubResponse(string path, int statusCode, string body)
    {
        _server.Given(Request.Create().WithPath(path).UsingGet())
               .RespondWith(Response.Create().WithStatusCode(statusCode).WithBody(body));
    }

    /// <summary>
    /// Serves a redirect under a path of the provider
    /// </summary>
    /// <param name="path">Path</param>
    /// <param name="location">Target of the redirect</param>
    public void StubRedirect(string path, string location)
    {
        _server.Given(Request.Create().WithPath(path).UsingGet())
               .RespondWith(Response.Create().WithStatusCode(302).WithHeader("Location", location));
    }

    /// <summary>
    /// Serves the public signing key of the realm
    /// </summary>
    private void StubSigningKeys()
    {
        var parameters = _rsa.ExportParameters(false);
        var keys = new
                   {
                       keys = new[]
                              {
                                  new
                                  {
                                      kty = "RSA",
                                      use = "sig",
                                      alg = "RS256",
                                      kid = _signingKey.KeyId,
                                      n = Base64UrlEncoder.Encode(parameters.Modulus),
                                      e = Base64UrlEncoder.Encode(parameters.Exponent)
                                  }
                              }
                   };

        _server.Given(Request.Create().WithPath(RealmPath + "/protocol/openid-connect/certs").UsingGet())
               .RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/json").WithBody(JsonSerializer.Serialize(keys)));
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _server.Stop();
        _server.Dispose();
        _rsa.Dispose();
    }

    #endregion // IDisposable
}