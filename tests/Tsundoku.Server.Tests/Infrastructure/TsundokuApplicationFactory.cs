using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Tests.Infrastructure.Logging;
using Tsundoku.Shared.Api;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Runs the server in memory against a given database
/// </summary>
public sealed class TsundokuApplicationFactory : WebApplicationFactory<Program>
{
    #region Fields

    /// <summary>
    /// Connection string of the application database
    /// </summary>
    private readonly string _connectionString;

    /// <summary>
    /// Additional configuration values of the server
    /// </summary>
    private readonly IReadOnlyDictionary<string, string> _settings;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuApplicationFactory"/> class
    /// </summary>
    /// <param name="connectionString">Connection string of the application database</param>
    public TsundokuApplicationFactory(string connectionString)
        : this(connectionString, new Dictionary<string, string>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuApplicationFactory"/> class
    /// </summary>
    /// <param name="connectionString">Connection string of the application database</param>
    /// <param name="settings">Additional configuration values of the server</param>
    public TsundokuApplicationFactory(string connectionString, IReadOnlyDictionary<string, string> settings)
    {
        _connectionString = connectionString;
        _settings = settings;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Log entries written by the server
    /// </summary>
    public CapturingLoggerProvider Logs { get; } = new();

    /// <summary>
    /// Whether the server synchronizes the reading progress at startup and every hour
    /// </summary>
    /// <remarks>
    /// The run at startup would otherwise compete with the tests that link an account.
    /// </remarks>
    public bool IsProgressSyncEnabled { get; init; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates an API request carrying the anti-CSRF header
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Path of the endpoint</param>
    /// <returns>The request</returns>
    public static HttpRequestMessage CreateApiRequest(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);

        request.Headers.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return request;
    }

    /// <summary>
    /// Creates a client that keeps cookies, does not follow redirects and uses HTTPS, so secure cookies are sent back
    /// </summary>
    /// <returns>The client</returns>
    public HttpClient CreateBrowserClient()
    {
        return CreateClient(new WebApplicationFactoryClientOptions
                            {
                                AllowAutoRedirect = false,
                                BaseAddress = new Uri("https://localhost"),
                                HandleCookies = true
                            });
    }

    /// <summary>
    /// Gets the setup token the server has written to the log
    /// </summary>
    /// <returns>The setup token, or <see langword="null"/> if no token was logged</returns>
    public string? GetLoggedSetupToken()
    {
        _ = Services;

        return Logs.Entries
                   .Where(entry => entry.Category == typeof(SetupService).FullName)
                   .Select(entry => entry.Properties.GetValueOrDefault("SetupToken") as string)
                   .LastOrDefault(token => token != null);
    }

    #endregion // Methods

    #region WebApplicationFactory

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}", _connectionString);

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureLogging(logging => logging.AddProvider(Logs));

        if (IsProgressSyncEnabled == false)
        {
            builder.ConfigureTestServices(services =>
                                          {
                                              var service = services.Single(descriptor => descriptor.ImplementationType == typeof(ReadingProgressBackgroundService));

                                              services.Remove(service);
                                          });
        }
    }

    #endregion // WebApplicationFactory
}