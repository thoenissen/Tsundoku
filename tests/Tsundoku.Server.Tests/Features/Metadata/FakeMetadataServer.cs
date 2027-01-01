using System.Text;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.Metadata.Dnb;
using Tsundoku.Server.Features.Metadata.GoogleBooks;
using Tsundoku.Server.Features.Metadata.OpenLibrary;
using Tsundoku.Shared.Features.Metadata;

using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;
using WireMock.Util;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// The sources of the metadata stubbed with WireMock.Net
/// </summary>
/// <remarks>
/// The sources share one server, because their paths differ. A source without a response does not know any ISBN.
/// </remarks>
public sealed class FakeMetadataServer : IDisposable
{
    #region Constants

    /// <summary>
    /// Answer of Google Books to a search without a match
    /// </summary>
    public const string GoogleBooksEmptyAnswer = """{ "kind": "books#volumes", "totalItems": 0 }""";

    /// <summary>
    /// Answer of Google Books written by hand from the documentation of the API, because Google rejects requests without an API key
    /// </summary>
    public const string GoogleBooksHandwrittenAnswer = """
                                                       {
                                                         "kind": "books#volumes",
                                                         "totalItems": 2,
                                                         "items": [
                                                           {
                                                             "volumeInfo": {
                                                               "title": "Another book",
                                                               "industryIdentifiers": [{ "type": "ISBN_13", "identifier": "9781421582696" }]
                                                             }
                                                           },
                                                           {
                                                             "volumeInfo": {
                                                               "title": "Demon Slayer, Vol. 1",
                                                               "publisher": "VIZ Media LLC",
                                                               "publishedDate": "2018-07-03",
                                                               "industryIdentifiers": [
                                                                 { "type": "ISBN_10", "identifier": "1974700526" },
                                                                 { "type": "ISBN_13", "identifier": "9781974700523" }
                                                               ],
                                                               "imageLinks": {
                                                                 "smallThumbnail": "http://books.google.com/books/content?id=abc&zoom=5",
                                                                 "thumbnail": "http://books.google.com/books/content?id=abc&zoom=1"
                                                               }
                                                             }
                                                           }
                                                         ]
                                                       }
                                                       """;

    /// <summary>
    /// Path of the edition Open Library redirects to
    /// </summary>
    private const string EditionPath = "/books/OL1M.json";

    /// <summary>
    /// Real time in seconds after which waiting for a request fails
    /// </summary>
    private const int WaitTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Server stubbing the sources
    /// </summary>
    private readonly WireMockServer _server;

    /// <summary>
    /// Lock protecting the responses and requests
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Responses of the sources
    /// </summary>
    private readonly Dictionary<MetadataSource, (int StatusCode, byte[] Body)> _responses = [];

    /// <summary>
    /// Sources whose responses are held back
    /// </summary>
    private readonly HashSet<MetadataSource> _heldSources = [];

    /// <summary>
    /// Received requests without those following a redirect
    /// </summary>
    private readonly List<(MetadataSource Source, IRequestMessage Message)> _requests = [];

    /// <summary>
    /// Counts the requests no test has waited for yet
    /// </summary>
    private readonly SemaphoreSlim _arrivals = new(0);

    /// <summary>
    /// Ends the responses that are held back
    /// </summary>
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="FakeMetadataServer"/> class and starts the server
    /// </summary>
    public FakeMetadataServer()
    {
        RespondRecording(MetadataSource.Dnb, "dnb-9781974700523.xml");
        Respond(MetadataSource.GoogleBooks, 200, GoogleBooksEmptyAnswer);
        Respond(MetadataSource.OpenLibrary, 404, string.Empty);

        _server = WireMockServer.Start();
        _server.Given(Request.Create())
               .RespondWith(Response.Create().WithCallback(AnswerAsync));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// URL of the server
    /// </summary>
    private Uri Url => new(_server.Url ?? throw new InvalidOperationException("The server is not running."));

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Reads a recorded response
    /// </summary>
    /// <param name="fileName">File name of the recording</param>
    /// <returns>The body</returns>
    public static byte[] ReadRecording(string fileName)
    {
        return File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Features", "Metadata", "Recordings", fileName));
    }

    /// <summary>
    /// Lets the registered providers send their requests to this server
    /// </summary>
    /// <param name="services">Service collection</param>
    public void ConfigureClients(IServiceCollection services)
    {
        services.AddHttpClient<DnbMetadataProvider>(client => client.BaseAddress = Url);
        services.AddHttpClient<GoogleBooksMetadataProvider>(client => client.BaseAddress = Url);
        services.AddHttpClient<OpenLibraryMetadataProvider>(client => client.BaseAddress = Url);
    }

    /// <summary>
    /// Sets the response of a source
    /// </summary>
    /// <param name="source">Source</param>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    public void Respond(MetadataSource source, int statusCode, string body)
    {
        Respond(source, statusCode, Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// Lets a source answer with a recorded response
    /// </summary>
    /// <param name="source">Source</param>
    /// <param name="fileName">File name of the recording</param>
    public void RespondRecording(MetadataSource source, string fileName)
    {
        Respond(source, 200, ReadRecording(fileName));
    }

    /// <summary>
    /// Holds the responses of a source back until the server is disposed
    /// </summary>
    /// <param name="source">Source</param>
    public void HoldResponse(MetadataSource source)
    {
        lock (_lock)
        {
            _heldSources.Add(source);
        }
    }

    /// <summary>
    /// Gets the requests received from a provider, without those following a redirect
    /// </summary>
    /// <param name="source">Source the provider asks</param>
    /// <returns>The requests</returns>
    public IReadOnlyList<IRequestMessage> GetRequests(MetadataSource source)
    {
        lock (_lock)
        {
            return _requests.Where(request => request.Source == source)
                            .Select(request => request.Message)
                            .ToList();
        }
    }

    /// <summary>
    /// Waits until the next request has arrived
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task WaitForRequestAsync()
    {
        Assert.True(await _arrivals.WaitAsync(TimeSpan.FromSeconds(WaitTimeoutSeconds), TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Gets the source a path belongs to
    /// </summary>
    /// <param name="path">Path of a request</param>
    /// <returns>The source</returns>
    private static MetadataSource GetSource(string path)
    {
        if (path.StartsWith("/sru/", StringComparison.Ordinal))
        {
            return MetadataSource.Dnb;
        }

        return path.StartsWith("/books/v1/", StringComparison.Ordinal)
                   ? MetadataSource.GoogleBooks
                   : MetadataSource.OpenLibrary;
    }

    /// <summary>
    /// Sets the response of a source
    /// </summary>
    /// <param name="source">Source</param>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    private void Respond(MetadataSource source, int statusCode, byte[] body)
    {
        lock (_lock)
        {
            _responses[source] = (statusCode, body);
        }
    }

    /// <summary>
    /// Records a request and answers it with the response of its source
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>The response</returns>
    private async Task<IResponseMessage> AnswerAsync(IRequestMessage request)
    {
        var source = GetSource(request.Path);
        var isRedirected = request.Path == EditionPath;
        (int StatusCode, byte[] Body) response;
        bool isHeld;

        lock (_lock)
        {
            if (isRedirected == false)
            {
                _requests.Add((source, request));
            }

            response = _responses[source];
            isHeld = _heldSources.Contains(source);
        }

        _arrivals.Release();

        if (isHeld)
        {
            await _release.Task;
        }

        var message = new ResponseMessage
                      {
                          StatusCode = response.StatusCode,
                          BodyData = new BodyData
                                     {
                                         BodyAsBytes = response.Body,
                                         DetectedBodyType = BodyType.Bytes
                                     }
                      };

        // Like the real one, the server redirects a known ISBN to its edition.
        if (source == MetadataSource.OpenLibrary
            && isRedirected == false
            && response.StatusCode == 200)
        {
            message.StatusCode = 302;
            message.AddHeader("Location", EditionPath);
        }

        return message;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _release.TrySetResult();
        _server.Stop();
        _server.Dispose();
        _arrivals.Dispose();
    }

    #endregion // IDisposable
}