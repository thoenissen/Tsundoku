using Microsoft.Extensions.DependencyInjection.Extensions;

using Tsundoku.Server.Features.Metadata.Dnb;
using Tsundoku.Server.Features.Metadata.GoogleBooks;
using Tsundoku.Server.Features.Metadata.OpenLibrary;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Extension methods to register the metadata lookup
/// </summary>
public static class MetadataExtensions
{
    #region Constants

    /// <summary>
    /// Maximum size of a response in bytes
    /// </summary>
    public const int MaxResponseSize = 1024 * 1024;

    /// <summary>
    /// Maximum number of redirects of a provider that uses them
    /// </summary>
    public const int MaxRedirects = 3;

    /// <summary>
    /// Value of the header <c>User-Agent</c>
    /// </summary>
    private const string UserAgent = "Tsundoku";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time within which a provider has to answer completely
    /// </summary>
    public static readonly TimeSpan ProviderTimeout = TimeSpan.FromSeconds(10);

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Registers the metadata providers, their order, and the lookup with its cache
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <returns>The service collection</returns>
    public static IServiceCollection AddTsundokuMetadata(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddHttpClient<DnbMetadataProvider>(client => ConfigureClient(client, DnbMetadataProvider.BaseAddress))
                .ConfigurePrimaryHttpMessageHandler(() => CreateHandler(false));
        services.AddHttpClient<GoogleBooksMetadataProvider>(client => ConfigureClient(client, GoogleBooksMetadataProvider.BaseAddress))
                .ConfigurePrimaryHttpMessageHandler(() => CreateHandler(false));

        // Open Library redirects an ISBN to the address of the edition.
        services.AddHttpClient<OpenLibraryMetadataProvider>(client => ConfigureClient(client, OpenLibraryMetadataProvider.BaseAddress))
                .ConfigurePrimaryHttpMessageHandler(() => CreateHandler(true));

        // The chain asks the providers in the order of these registrations.
        services.AddTransient<IMetadataProvider>(provider => provider.GetRequiredService<DnbMetadataProvider>());
        services.AddTransient<IMetadataProvider>(provider => provider.GetRequiredService<GoogleBooksMetadataProvider>());
        services.AddTransient<IMetadataProvider>(provider => provider.GetRequiredService<OpenLibraryMetadataProvider>());

        services.AddTransient<MetadataProviderChain>();
        services.AddScoped<MetadataCache>();
        services.AddScoped<MetadataLookupService>();

        return services;
    }

    /// <summary>
    /// Configures the client of a provider
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="baseAddress">URL of the source</param>
    private static void ConfigureClient(HttpClient client, string baseAddress)
    {
        client.BaseAddress = new Uri(baseAddress);
        client.Timeout = ProviderTimeout;
        client.MaxResponseContentBufferSize = MaxResponseSize;
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
    }

    /// <summary>
    /// Creates the handler sending the requests of a provider
    /// </summary>
    /// <param name="followsRedirects">Whether redirects are followed</param>
    /// <returns>The handler</returns>
    private static SocketsHttpHandler CreateHandler(bool followsRedirects)
    {
        return new SocketsHttpHandler
               {
                   AllowAutoRedirect = followsRedirects,
                   MaxAutomaticRedirections = MaxRedirects
               };
    }

    #endregion // Methods
}