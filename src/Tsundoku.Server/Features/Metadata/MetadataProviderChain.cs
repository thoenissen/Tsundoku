using System.Text.Json;
using System.Xml;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Asks the metadata providers one after another until one returns a result
/// </summary>
/// <remarks>
/// A failed provider is skipped like one without a result. Nothing is retried: the next provider is the answer to a failure, and the user is waiting.
/// </remarks>
public sealed class MetadataProviderChain
{
    #region Fields

    /// <summary>
    /// Providers in the order they are asked
    /// </summary>
    private readonly IEnumerable<IMetadataProvider> _providers;

    /// <summary>
    /// Logger of the chain
    /// </summary>
    private readonly ILogger<MetadataProviderChain> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataProviderChain"/> class
    /// </summary>
    /// <param name="providers">Providers in the order they are asked</param>
    /// <param name="logger">Logger of the chain</param>
    public MetadataProviderChain(IEnumerable<IMetadataProvider> providers, ILogger<MetadataProviderChain> logger)
    {
        _providers = providers;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Asks the providers for the metadata of an ISBN
    /// </summary>
    /// <param name="isbn">Valid ISBN-13 without separators</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The first result, and whether a provider asked before has failed</returns>
    public async Task<MetadataLookupResult> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        var hasFailures = false;

        foreach (var provider in _providers)
        {
            try
            {
                if (await provider.FindAsync(isbn, cancellationToken) is { } metadata)
                {
                    return new MetadataLookupResult
                           {
                               Metadata = metadata,
                               HasFailures = hasFailures
                           };
                }
            }
            catch (Exception exception) when (IsProviderFailure(exception, cancellationToken))
            {
                hasFailures = true;

                _logger.LogWarning(exception, "The metadata provider {Source} failed for the ISBN {Isbn}.", provider.Source, isbn);
            }
        }

        return new MetadataLookupResult
               {
                   HasFailures = hasFailures
               };
    }

    /// <summary>
    /// Checks whether an exception is a failure of the provider
    /// </summary>
    /// <param name="exception">Exception</param>
    /// <param name="cancellationToken">Token of the caller</param>
    /// <returns><see langword="true"/> if the source could not be reached in time or its answer could not be read; <see langword="false"/> for anything else, such as the cancellation of the caller</returns>
    private static bool IsProviderFailure(Exception exception, CancellationToken cancellationToken)
    {
        return exception is HttpRequestException or JsonException or XmlException or InvalidDataException
               || (exception is OperationCanceledException && cancellationToken.IsCancellationRequested == false);
    }

    #endregion // Methods
}