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

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="TsundokuApplicationFactory"/> class
    /// </summary>
    /// <param name="connectionString">Connection string of the application database</param>
    public TsundokuApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    #endregion // Constructor

    #region WebApplicationFactory

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting($"ConnectionStrings:{DatabaseServiceCollectionExtensions.ConnectionStringName}", _connectionString);
    }

    #endregion // WebApplicationFactory
}