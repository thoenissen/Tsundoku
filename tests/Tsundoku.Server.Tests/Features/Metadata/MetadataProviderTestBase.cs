using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure.Logging;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Base class of the tests of the providers, which use the registrations of the application and stubbed sources
/// </summary>
public abstract class MetadataProviderTestBase : IDisposable
{
    #region Constants

    /// <summary>
    /// API key of Google Books
    /// </summary>
    protected const string ApiKey = "google-books-api-key";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Service providers created by the test
    /// </summary>
    private readonly List<ServiceProvider> _services = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Stubbed sources
    /// </summary>
    protected FakeMetadataServer Server { get; } = new();

    /// <summary>
    /// Log entries of all levels
    /// </summary>
    protected CapturingLoggerProvider Logs { get; } = new();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates a service with the registrations of the application
    /// </summary>
    /// <typeparam name="TService">Type of the service</typeparam>
    /// <param name="apiKey">API key of Google Books</param>
    /// <param name="configure">Changes the registrations</param>
    /// <returns>The service</returns>
    protected TService CreateService<TService>(string? apiKey = null, Action<IServiceCollection>? configure = null)
        where TService : notnull
    {
        var services = new ServiceCollection();

        services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
        services.Configure<MetadataOptions>(options => options.GoogleBooksApiKey = apiKey);
        services.AddTsundokuMetadata();
        Server.ConfigureClients(services);
        configure?.Invoke(services);

        var provider = services.BuildServiceProvider();

        _services.Add(provider);

        return provider.GetRequiredService<TService>();
    }

    /// <summary>
    /// Releases the resources
    /// </summary>
    /// <param name="disposing">Whether the managed resources are released</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Server.Dispose();

            foreach (var provider in _services)
            {
                provider.Dispose();
            }

            Logs.Dispose();
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}