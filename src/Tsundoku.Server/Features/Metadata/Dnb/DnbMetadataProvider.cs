using System.Xml;
using System.Xml.Linq;

using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata.Dnb;

/// <summary>
/// Asks the SRU interface of the Deutsche Nationalbibliothek (DNB), the best source for German editions
/// </summary>
public sealed class DnbMetadataProvider : IMetadataProvider
{
    #region Constants

    /// <summary>
    /// URL of the DNB
    /// </summary>
    public const string BaseAddress = "https://services.dnb.de";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// XML namespace of the answer around the records
    /// </summary>
    private static readonly XNamespace _namespace = "http://www.loc.gov/zing/srw/";

    /// <summary>
    /// HTTP client
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DnbMetadataProvider"/> class
    /// </summary>
    /// <param name="client">HTTP client</param>
    public DnbMetadataProvider(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Loads the answer without resolving anything outside the document
    /// </summary>
    /// <param name="content">Body of the response</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The document</returns>
    /// <exception cref="InvalidDataException">The DNB reports an error, or the document is no answer to a search</exception>
    private static async Task<XDocument> LoadAsync(Stream content, CancellationToken cancellationToken)
    {
        var settings = new XmlReaderSettings
                       {
                           Async = true,
                           DtdProcessing = DtdProcessing.Prohibit,
                           XmlResolver = null
                       };

        using (var reader = XmlReader.Create(content, settings))
        {
            var document = await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken);

            if (document.Root?.Name != _namespace + "searchRetrieveResponse")
            {
                throw new InvalidDataException("The DNB did not return an answer to the search.");
            }

            // The DNB reports an error with the status code 200.
            if (document.Root.Element(_namespace + "diagnostics") is { } diagnostics)
            {
                throw new InvalidDataException($"The DNB rejected the search: {diagnostics.Value}");
            }

            return document;
        }
    }

    #endregion // Methods

    #region IMetadataProvider

    /// <inheritdoc/>
    public MetadataSource Source => MetadataSource.Dnb;

    /// <inheritdoc/>
    public bool HasLargeCovers => false;

    /// <inheritdoc/>
    public async Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        using (var response = await _client.GetAsync($"/sru/dnb?version=1.1&operation=searchRetrieve&query=num%3D{isbn}&recordSchema=MARC21-xml", cancellationToken))
        {
            response.EnsureSuccessStatusCode();

            await using (var content = await response.Content.ReadAsStreamAsync(cancellationToken))
            {
                var document = await LoadAsync(content, cancellationToken);

                return DnbRecordMapper.Map(isbn, MarcRecord.GetRecords(document));
            }
        }
    }

    #endregion // IMetadataProvider
}