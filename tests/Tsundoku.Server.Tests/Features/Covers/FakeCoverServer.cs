using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Servers covers are downloaded from, stubbed as message handler because the downloader only accepts <c>https</c>
/// </summary>
public sealed class FakeCoverServer : HttpMessageHandler
{
    #region Constants

    /// <summary>
    /// Real time in seconds after which waiting for a request fails
    /// </summary>
    private const int WaitTimeoutSeconds = 30;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Lock protecting the responses and requests
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    /// Responses by URL
    /// </summary>
    private readonly Dictionary<string, Func<HttpResponseMessage>> _responses = [];

    /// <summary>
    /// Received requests
    /// </summary>
    private readonly List<string> _requests = [];

    /// <summary>
    /// Counts the requests no test has waited for yet
    /// </summary>
    private readonly SemaphoreSlim _arrivals = new(0);

    /// <summary>
    /// Releases the responses that are held back, or <see langword="null"/> if responses are sent at once
    /// </summary>
    private TaskCompletionSource? _release;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// URLs requested so far
    /// </summary>
    public IReadOnlyList<string> Requests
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
    /// Lets the registered cover downloader send its requests to this server
    /// </summary>
    /// <param name="services">Service collection</param>
    public void ConfigureClient(IServiceCollection services)
    {
        services.AddHttpClient<CoverImageDownloader>()
                .ConfigurePrimaryHttpMessageHandler(() => this);
    }

    /// <summary>
    /// Sets the response of a URL
    /// </summary>
    /// <param name="url">URL</param>
    /// <param name="contentType">Value of the header <c>Content-Type</c>, or <see langword="null"/> to omit it</param>
    /// <param name="data">Body</param>
    /// <param name="sendLength">Whether the response declares its length</param>
    public void Respond(string url, string? contentType, byte[] data, bool sendLength = true)
    {
        SetResponse(url,
                    () =>
                    {
                        HttpContent content = sendLength
                                                  ? new ByteArrayContent(data)
                                                  : new StreamContent(PipeReader.Create(new MemoryStream(data)).AsStream());

                        if (contentType != null)
                        {
                            content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
                        }

                        return new HttpResponseMessage(HttpStatusCode.OK)
                               {
                                   Content = content
                               };
                    });
    }

    /// <summary>
    /// Sets a response without an image
    /// </summary>
    /// <param name="url">URL</param>
    /// <param name="statusCode">Status code</param>
    /// <param name="location">Value of the header <c>Location</c>, or <see langword="null"/> to omit it</param>
    public void RespondStatus(string url, HttpStatusCode statusCode, string? location = null)
    {
        SetResponse(url,
                    () =>
                    {
                        var response = new HttpResponseMessage(statusCode);

                        if (location != null)
                        {
                            response.Headers.Location = new Uri(location);
                        }

                        return response;
                    });
    }

    /// <summary>
    /// Lets connections for a URL fail
    /// </summary>
    /// <param name="url">URL</param>
    public void FailConnection(string url)
    {
        SetResponse(url, () => throw new HttpRequestException(HttpRequestError.ConnectionError));
    }

    /// <summary>
    /// Holds back all responses until <see cref="ReleaseResponses"/> is called
    /// </summary>
    public void HoldResponses()
    {
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>
    /// Sends the responses held back since <see cref="HoldResponses"/>
    /// </summary>
    public void ReleaseResponses()
    {
        _release?.TrySetResult();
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
    /// Sets the response of a URL
    /// </summary>
    /// <param name="url">URL</param>
    /// <param name="response">Creates the response</param>
    private void SetResponse(string url, Func<HttpResponseMessage> response)
    {
        lock (_lock)
        {
            _responses[url] = response;
        }
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri?.AbsoluteUri ?? throw new InvalidOperationException("The request has no URL.");

        Func<HttpResponseMessage>? response;

        lock (_lock)
        {
            _requests.Add(url);
            _responses.TryGetValue(url, out response);
        }

        _arrivals.Release();

        if (_release != null)
        {
            await _release.Task.WaitAsync(cancellationToken);
        }

        return response == null
                   ? new HttpResponseMessage(HttpStatusCode.NotFound)
                   : response();
    }

    #endregion // HttpMessageHandler
}