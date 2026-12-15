using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

using Tsundoku.Server.Infrastructure.Database;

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

    #region WebApplicationFactory

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}", _connectionString);

        foreach (var (key, value) in _settings)
        {
            builder.UseSetting(key, value);
        }
    }

    #endregion // WebApplicationFactory
}