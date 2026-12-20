using System.Net;
using System.Net.Http.Json;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Answers HTTP requests of the client with configured responses and records the requests
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    #region Fields

    /// <summary>
    /// Responses by method and path
    /// </summary>
    private readonly Dictionary<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>> _responses = new(StringComparer.Ordinal);

    /// <summary>
    /// Recorded requests
    /// </summary>
    private readonly List<RecordedRequest> _requests = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Recorded requests in the order they were sent
    /// </summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Answers requests to an endpoint with a status code and an optional JSON body
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Absolute path of the endpoint</param>
    /// <param name="statusCode">Status code of the response</param>
    /// <param name="body">Body serialized as JSON, or <see langword="null"/> for an empty body</param>
    public void Respond(HttpMethod method, string path, HttpStatusCode statusCode, object? body = null)
    {
        Respond(method,
                path,
                _ =>
                {
                    var response = new HttpResponseMessage(statusCode);

                    if (body != null)
                    {
                        response.Content = JsonContent.Create(body, body.GetType());
                    }

                    return response;
                });
    }

    /// <summary>
    /// Answers requests to an endpoint with a response created per request
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Absolute path of the endpoint</param>
    /// <param name="response">Creates the response</param>
    public void Respond(HttpMethod method, string path, Func<HttpRequestMessage, HttpResponseMessage> response)
    {
        _responses[$"{method} {path}"] = request => Task.FromResult(response(request));
    }

    /// <summary>
    /// Answers requests to an endpoint with a response that may complete later, for example to observe a pending request
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Absolute path of the endpoint</param>
    /// <param name="response">Creates the response</param>
    public void RespondAsync(HttpMethod method, string path, Func<HttpRequestMessage, Task<HttpResponseMessage>> response)
    {
        _responses[$"{method} {path}"] = response;
    }

    /// <summary>
    /// Lets requests to an endpoint fail as if the server could not be reached
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Absolute path of the endpoint</param>
    public void Fail(HttpMethod method, string path)
    {
        Respond(method, path, _ => throw new HttpRequestException("The server cannot be reached."));
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content == null
                       ? null
                       : await request.Content.ReadAsStringAsync(cancellationToken);

        _requests.Add(new RecordedRequest
                      {
                          Method = request.Method,
                          Path = request.RequestUri?.AbsolutePath ?? string.Empty,
                          Headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase),
                          Body = body
                      });

        if (_responses.TryGetValue($"{request.Method} {request.RequestUri?.AbsolutePath}", out var response))
        {
            return await response(request);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    #endregion // HttpMessageHandler
}