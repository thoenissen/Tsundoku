using System.Net;

using Tsundoku.Server.Infrastructure.Hosting;
using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Hosting;

/// <summary>
/// Tests that every response carries the security headers
/// </summary>
[Trait("Category", "Integration")]
public sealed class SecurityHeadersTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SecurityHeadersTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SecurityHeadersTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Pages, static files, API responses, redirects and the health endpoint carry the security headers
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/")]
    [InlineData("/setup")]
    [InlineData("/css/app.css")]
    [InlineData("/_framework/blazor.webassembly.js")]
    [InlineData("/api/setup")]
    [InlineData("/health")]
    public async Task ResponseCarriesSecurityHeaders(string path)
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var response = await client.GetAsync(path, TestContext.Current.CancellationToken))
            {
                AssertSecurityHeaders(response);
            }
        }
    }

    /// <summary>
    /// The 503 of the API in setup mode carries the security headers
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SetupRequiredResponseCarriesSecurityHeaders()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, "/api/account/me"))
            {
                using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

                    AssertSecurityHeaders(response);
                }
            }
        }
    }

    /// <summary>
    /// Error responses of the API carry the security headers once the sign-in is configured
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <param name="statusCode">Expected status code</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/api/account/me", HttpStatusCode.Unauthorized)]
    [InlineData("/api/unknown", HttpStatusCode.NotFound)]
    public async Task ErrorResponseCarriesSecurityHeaders(string path, HttpStatusCode statusCode)
    {
        using (var provider = new FakeOidcProvider())
        {
            await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), provider.CreateSettings()))
            {
                using (var client = factory.CreateBrowserClient())
                {
                    using (var request = TsundokuApplicationFactory.CreateApiRequest(HttpMethod.Get, path))
                    {
                        using (var response = await client.SendAsync(request, TestContext.Current.CancellationToken))
                        {
                            Assert.Equal(statusCode, response.StatusCode);

                            AssertSecurityHeaders(response);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// The Content Security Policy allows the WebAssembly runtime and the camera is allowed for the application itself
    /// </summary>
    [Fact]
    public void PoliciesAllowWebAssemblyAndCamera()
    {
        Assert.Contains("'wasm-unsafe-eval'", SecurityHeadersMiddleware.ContentSecurityPolicy, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", SecurityHeadersMiddleware.ContentSecurityPolicy, StringComparison.Ordinal);
        Assert.Contains("camera=(self)", SecurityHeadersMiddleware.PermissionsPolicy, StringComparison.Ordinal);
    }

    /// <summary>
    /// Asserts that a response carries all security headers
    /// </summary>
    /// <param name="response">Response</param>
    private static void AssertSecurityHeaders(HttpResponseMessage response)
    {
        Assert.Equal(SecurityHeadersMiddleware.ContentSecurityPolicy, GetHeader(response, "Content-Security-Policy"));
        Assert.Equal("DENY", GetHeader(response, "X-Frame-Options"));
        Assert.Equal("nosniff", GetHeader(response, "X-Content-Type-Options"));
        Assert.Equal(SecurityHeadersMiddleware.ReferrerPolicy, GetHeader(response, "Referrer-Policy"));
        Assert.Equal(SecurityHeadersMiddleware.PermissionsPolicy, GetHeader(response, "Permissions-Policy"));
    }

    /// <summary>
    /// Gets a single header of a response
    /// </summary>
    /// <param name="response">Response</param>
    /// <param name="name">Name of the header</param>
    /// <returns>The value of the header</returns>
    private static string? GetHeader(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values)
            || response.Content.Headers.TryGetValues(name, out values))
        {
            return values.Single();
        }

        return null;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync());
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }
    }

    #endregion // IAsyncDisposable
}