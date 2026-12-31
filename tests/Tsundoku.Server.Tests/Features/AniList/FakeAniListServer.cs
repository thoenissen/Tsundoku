using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.AniList;

using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;
using WireMock.Util;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// AniList stubbed with WireMock.Net
/// </summary>
public sealed class FakeAniListServer : IDisposable
{
    #region Constants

    /// <summary>
    /// Search result without matches
    /// </summary>
    public const string EmptyResult = """{ "data": { "Page": { "media": [] } } }""";

    /// <summary>
    /// Search result with a manga, a light novel and a one-shot
    /// </summary>
    public const string SearchResult = """
                                       {
                                         "data": {
                                           "Page": {
                                             "media": [
                                               {
                                                 "id": 1,
                                                 "title": { "romaji": "Romaji 1", "english": "English 1", "native": "Native 1" },
                                                 "format": "MANGA",
                                                 "status": "FINISHED",
                                                 "volumes": 12,
                                                 "coverImage": { "extraLarge": "https://s4.anilist.co/file/anilistcdn/media/manga/cover/large/bx1-AbC123.jpg", "large": "https://s4.anilist.co/file/anilistcdn/media/manga/cover/medium/bx1-AbC123.jpg" }
                                               },
                                               {
                                                 "id": 2,
                                                 "title": { "romaji": "Romaji 2", "english": null, "native": null },
                                                 "format": "NOVEL",
                                                 "status": "RELEASING",
                                                 "volumes": null,
                                                 "coverImage": { "extraLarge": null, "large": "https://s4.anilist.co/file/anilistcdn/media/manga/cover/medium/2.png" }
                                               },
                                               {
                                                 "id": 3,
                                                 "title": { "romaji": null, "english": null, "native": "Native 3" },
                                                 "format": "ONE_SHOT",
                                                 "status": "FINISHED",
                                                 "volumes": 1,
                                                 "coverImage": null
                                               }
                                             ]
                                           }
                                         }
                                       }
                                       """;

    /// <summary>
    /// Real time in seconds after which waiting for a request fails
    /// </summary>
    private const int WaitTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Server stubbing AniList
    /// </summary>
    private readonly WireMockServer _server;

    /// <summary>
    /// Lock protecting the responses and requests
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Responses to the next requests; the last one is repeated
    /// </summary>
    private readonly Queue<Func<Task<IResponseMessage>>> _responses = new();

    /// <summary>
    /// Received requests
    /// </summary>
    private readonly List<IRequestMessage> _requests = [];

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
    /// Initializes a new instance of the <see cref="FakeAniListServer"/> class and starts the server
    /// </summary>
    public FakeAniListServer()
    {
        _server = WireMockServer.Start();
        _server.Given(Request.Create())
               .RespondWith(Response.Create().WithCallback(AnswerAsync));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Requests received so far
    /// </summary>
    public IReadOnlyList<IRequestMessage> Requests
    {
        get
        {
            lock (_lock)
            {
                return _requests.ToList();
            }
        }
    }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the answer to a request for a manga list
    /// </summary>
    /// <param name="hasNextChunk">Whether the list has another chunk</param>
    /// <param name="entries">Entries of the only list as JSON objects</param>
    /// <returns>The body of the response</returns>
    public static string CreateListResult(bool hasNextChunk, params string[] entries)
    {
        return $$"""{ "data": { "MediaListCollection": { "hasNextChunk": {{(hasNextChunk ? "true" : "false")}}, "lists": [{ "entries": [{{string.Join(", ", entries)}}] }] } } }""";
    }

    /// <summary>
    /// Creates an entry of a manga list
    /// </summary>
    /// <param name="mediaId">Identifier of the medium</param>
    /// <param name="volumes">Number of volumes read</param>
    /// <param name="chapters">Number of chapters read</param>
    /// <param name="status">Status at AniList</param>
    /// <returns>The JSON object</returns>
    public static string CreateListEntry(int mediaId, int volumes = 1, int chapters = 10, string status = "CURRENT")
    {
        return $$"""{ "mediaId": {{mediaId}}, "status": "{{status}}", "progress": {{chapters}}, "progressVolumes": {{volumes}} }""";
    }

    /// <summary>
    /// Lets the registered AniList client send its requests to this server
    /// </summary>
    /// <param name="services">Service collection</param>
    public void ConfigureClient(IServiceCollection services)
    {
        var url = _server.Url ?? throw new InvalidOperationException("The server is not running.");

        services.AddHttpClient<AniListClient>(client => client.BaseAddress = new Uri(url));
    }

    /// <summary>
    /// Lets the registered client of the authorization server send its requests to this server
    /// </summary>
    /// <param name="services">Service collection</param>
    public void ConfigureOAuthClient(IServiceCollection services)
    {
        var url = _server.Url ?? throw new InvalidOperationException("The server is not running.");

        services.AddHttpClient<AniListOAuthClient>(client => client.BaseAddress = new Uri(url));
    }

    /// <summary>
    /// Adds a response, which is repeated if it is the last one
    /// </summary>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    /// <param name="headers">Headers</param>
    public void Respond(int statusCode, string body, params (string Name, string Value)[] headers)
    {
        AddResponse(() => Task.FromResult(CreateResponse(statusCode, body, headers)));
    }

    /// <summary>
    /// Adds a response with the status code 429, which is repeated if it is the last one
    /// </summary>
    /// <param name="retryAfter">Value of the header <c>Retry-After</c>, or <see langword="null"/> to omit it</param>
    public void RespondTooManyRequests(string? retryAfter)
    {
        if (retryAfter == null)
        {
            Respond(429, string.Empty);
        }
        else
        {
            Respond(429, string.Empty, ("Retry-After", retryAfter));
        }
    }

    /// <summary>
    /// Adds a response with a complete manga list, which is repeated if it is the last one
    /// </summary>
    /// <param name="entries">Entries created by <see cref="CreateListEntry"/></param>
    public void RespondList(params string[] entries)
    {
        Respond(200, CreateListResult(false, entries));
    }

    /// <summary>
    /// Adds a response that is held back until it is released or the server is disposed
    /// </summary>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    /// <returns>Source whose completion releases the response</returns>
    public TaskCompletionSource HoldResponse(int statusCode, string body)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        AddResponse(async () =>
                    {
                        await Task.WhenAny(release.Task, _release.Task);

                        return CreateResponse(statusCode, body, []);
                    });

        return release;
    }

    /// <summary>
    /// Adds a response that is held back until the server is disposed
    /// </summary>
    public void HoldResponse()
    {
        AddResponse(async () =>
                    {
                        await _release.Task;

                        return CreateResponse(200, EmptyResult, []);
                    });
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
    /// Stops the server, so connections to it fail
    /// </summary>
    public void Stop()
    {
        _server.Stop();
    }

    /// <summary>
    /// Creates a response
    /// </summary>
    /// <param name="statusCode">Status code</param>
    /// <param name="body">Body</param>
    /// <param name="headers">Headers</param>
    /// <returns>The response</returns>
    private static IResponseMessage CreateResponse(int statusCode, string body, IEnumerable<(string Name, string Value)> headers)
    {
        var response = new ResponseMessage
                       {
                           StatusCode = statusCode,
                           BodyData = new BodyData
                                      {
                                          BodyAsString = body,
                                          DetectedBodyType = BodyType.String
                                      }
                       };

        response.AddHeader("Content-Type", "application/json");

        foreach (var (name, value) in headers)
        {
            response.AddHeader(name, value);
        }

        return response;
    }

    /// <summary>
    /// Adds a response
    /// </summary>
    /// <param name="response">Creates the response</param>
    private void AddResponse(Func<Task<IResponseMessage>> response)
    {
        lock (_lock)
        {
            _responses.Enqueue(response);
        }
    }

    /// <summary>
    /// Records a request and answers it with the next response
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>The response</returns>
    private Task<IResponseMessage> AnswerAsync(IRequestMessage request)
    {
        Func<Task<IResponseMessage>> response;

        lock (_lock)
        {
            _requests.Add(request);

            response = _responses.Count > 1
                           ? _responses.Dequeue()
                           : _responses.Peek();
        }

        _arrivals.Release();

        return response();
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