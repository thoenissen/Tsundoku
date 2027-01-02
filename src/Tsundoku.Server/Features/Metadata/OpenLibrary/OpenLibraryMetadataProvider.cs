using System.Net;
using System.Text.Json;

using Tsundoku.Server.Features.Metadata.OpenLibrary.Protocol;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata.OpenLibrary;

/// <summary>
/// Asks Open Library
/// </summary>
public sealed class OpenLibraryMetadataProvider : IMetadataProvider
{
    #region Constants

    /// <summary>
    /// URL of Open Library
    /// </summary>
    public const string BaseAddress = "https://openlibrary.org";

    /// <summary>
    /// URL of the covers
    /// </summary>
    private const string CoverBaseAddress = "https://covers.openlibrary.org";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenLibraryMetadataProvider"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    public OpenLibraryMetadataProvider(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Maps an edition to the metadata
    /// </summary>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="edition">Edition</param>
    /// <returns>The metadata, or <see langword="null"/> if the edition has no title</returns>
    private static IsbnMetadataResponse? Map(string isbn, OpenLibraryEdition edition)
    {
        if (string.IsNullOrWhiteSpace(edition.Title))
        {
            return null;
        }

        var volume = VolumeTitleParser.Parse(edition.Title, edition.Subtitle);

        // The address of a missing cover returns an empty image instead of an error.
        var hasCover = edition.Covers?.Any(cover => cover > 0) == true;

        return new IsbnMetadataResponse
               {
                   Isbn = isbn,
                   Source = MetadataSource.OpenLibrary,
                   Title = edition.Title,
                   SeriesTitle = volume?.SeriesTitle,
                   VolumeNumber = volume?.VolumeNumber,
                   Publisher = edition.Publishers?.FirstOrDefault(publisher => string.IsNullOrWhiteSpace(publisher) == false),
                   ReleaseDate = MetadataReleaseDateParser.Parse(edition.PublishDate),
                   CoverImageUrl = hasCover
                                       ? $"{CoverBaseAddress}/b/isbn/{isbn}-L.jpg"
                                       : null,
                   FallbackCoverImageUrl = null
               };
    }

    #endregion // Methods

    #region IMetadataProvider

    /// <inheritdoc/>
    public MetadataSource Source => MetadataSource.OpenLibrary;

    /// <inheritdoc/>
    public bool HasLargeCovers => true;

    /// <inheritdoc/>
    public async Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        using (var response = await _client.GetAsync($"/isbn/{isbn}.json", cancellationToken))
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();

            await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
            {
                var edition = await JsonSerializer.DeserializeAsync<OpenLibraryEdition>(content, JsonSerializerOptions.Web, cancellationToken)
                                  ?? throw new InvalidDataException("The answer of Open Library is empty.");

                return Map(isbn, edition);
            }
        }
    }

    #endregion // IMetadataProvider
}