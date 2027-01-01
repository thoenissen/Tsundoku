using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Options;

using Tsundoku.Server.Features.Metadata.GoogleBooks.Protocol;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata.GoogleBooks;

/// <summary>
/// Asks Google Books, with the API key of the system settings if there is one
/// </summary>
public sealed class GoogleBooksMetadataProvider : IMetadataProvider
{
    #region Constants

    /// <summary>
    /// URL of the Google APIs
    /// </summary>
    public const string BaseAddress = "https://www.googleapis.com";

    /// <summary>
    /// Header with the API key, which would end up in logs and exceptions as part of the address
    /// </summary>
    public const string ApiKeyHeader = "X-goog-api-key";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Settings with the API key
    /// </summary>
    private readonly IOptionsMonitor<MetadataOptions> _options;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="GoogleBooksMetadataProvider"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    /// <param name="options">Settings with the API key</param>
    public GoogleBooksMetadataProvider(HttpClient client, IOptionsMonitor<MetadataOptions> options)
    {
        _client = client;
        _options = options;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Maps the books found to the metadata
    /// </summary>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="volumes">Books found, of which the search can return some with another ISBN</param>
    /// <returns>The metadata, or <see langword="null"/> if no book with a title has the ISBN</returns>
    private static IsbnMetadataResponse? Map(string isbn, GoogleBooksVolumes volumes)
    {
        foreach (var info in volumes.Items?.Select(item => item?.VolumeInfo) ?? [])
        {
            if (info == null
                || string.IsNullOrWhiteSpace(info.Title)
                || info.IndustryIdentifiers?.Any(identifier => identifier?.Identifier == isbn) != true)
            {
                continue;
            }

            var volume = VolumeTitleParser.Parse(info.Title, info.Subtitle);

            return new IsbnMetadataResponse
                   {
                       Isbn = isbn,
                       Source = MetadataSource.GoogleBooks,
                       Title = info.Title,
                       SeriesTitle = volume?.SeriesTitle,
                       VolumeNumber = volume?.VolumeNumber,
                       Publisher = info.Publisher,
                       ReleaseDate = MetadataReleaseDateParser.Parse(info.PublishedDate),
                       CoverImageUrl = CreateCoverUrl(info.ImageLinks?.Thumbnail),
                       FallbackCoverImageUrl = null
                   };
        }

        return null;
    }

    /// <summary>
    /// Creates the address of a cover
    /// </summary>
    /// <param name="address">Address of the response, which usually uses <c>http</c></param>
    /// <returns>The address with <c>https</c>, or <see langword="null"/> if there is no valid one</returns>
    private static string? CreateCoverUrl(string? address)
    {
        const string insecurePrefix = "http://";

        if (address == null)
        {
            return null;
        }

        var url = address.StartsWith(insecurePrefix, StringComparison.OrdinalIgnoreCase)
                      ? $"https://{address[insecurePrefix.Length..]}"
                      : address;

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
                   ? url
                   : null;
    }

    #endregion // Methods

    #region IMetadataProvider

    /// <inheritdoc/>
    public MetadataSource Source => MetadataSource.GoogleBooks;

    /// <inheritdoc/>
    public bool HasLargeCovers => false;

    /// <inheritdoc/>
    public async Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        var apiKey = _options.CurrentValue.GoogleBooksApiKey;
        var hasApiKey = string.IsNullOrWhiteSpace(apiKey) == false;

        using (var request = new HttpRequestMessage(HttpMethod.Get, $"/books/v1/volumes?q=isbn:{isbn}"))
        {
            if (hasApiKey)
            {
                request.Headers.TryAddWithoutValidation(ApiKeyHeader, apiKey);
            }

            using (var response = await _client.SendAsync(request, cancellationToken))
            {
                // Google does not grant a quota for requests without a key. This state is permanent, so it is not a failure that another lookup could overcome.
                if (response.StatusCode == HttpStatusCode.TooManyRequests
                    && hasApiKey == false)
                {
                    return null;
                }

                response.EnsureSuccessStatusCode();

                await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
                {
                    var volumes = await JsonSerializer.DeserializeAsync<GoogleBooksVolumes>(content, JsonSerializerOptions.Web, cancellationToken)
                                      ?? throw new InvalidDataException("The answer of Google Books is empty.");

                    return Map(isbn, volumes);
                }
            }
        }
    }

    #endregion // IMetadataProvider
}