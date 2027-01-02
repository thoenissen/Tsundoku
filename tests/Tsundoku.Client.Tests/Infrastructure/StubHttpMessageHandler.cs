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
    /// Responses by method and start of the path, used if <see cref="_responses"/> has none for the exact path
    /// </summary>
    private readonly Dictionary<string, Func<HttpRequestMessage, Task<HttpResponseMessage>>> _prefixResponses = new(StringComparer.Ordinal);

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
    /// Answers requests to all paths with a common start, for example because the client generates the rest of the path
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="pathPrefix">Start of the absolute path; the response to an exact path takes precedence</param>
    /// <param name="response">Creates the response</param>
    public void RespondToPrefix(HttpMethod method, string pathPrefix, Func<HttpRequestMessage, HttpResponseMessage> response)
    {
        RespondToPrefixAsync(method, pathPrefix, request => Task.FromResult(response(request)));
    }

    /// <summary>
    /// Answers requests to all paths with a common start with a response that may complete later
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="pathPrefix">Start of the absolute path; the response to an exact path takes precedence</param>
    /// <param name="response">Creates the response</param>
    public void RespondToPrefixAsync(HttpMethod method, string pathPrefix, Func<HttpRequestMessage, Task<HttpResponseMessage>> response)
    {
        _prefixResponses[$"{method} {pathPrefix}"] = response;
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
        var content = request.Content == null
                          ? null
                          : await request.Content.ReadAsByteArrayAsync(cancellationToken);

        _requests.Add(new RecordedRequest
                      {
                          Method = request.Method,
                          Path = request.RequestUri?.AbsolutePath ?? string.Empty,
                          Query = request.RequestUri?.Query ?? string.Empty,
                          Headers = request.Headers.ToDictionary(header => header.Key, header => string.Join(",", header.Value), StringComparer.OrdinalIgnoreCase),
                          Body = body,
                          Content = content,
                          ContentType = request.Content?.Headers.ContentType?.ToString()
                      });

        var endpoint = $"{request.Method} {request.RequestUri?.AbsolutePath}";

        if (_responses.TryGetValue(endpoint, out var response))
        {
            return await response(request);
        }

        var prefix = _prefixResponses.Keys.FirstOrDefault(key => endpoint.StartsWith(key, StringComparison.Ordinal));

        if (prefix != null)
        {
            return await _prefixResponses[prefix](request);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    #endregion // HttpMessageHandler
}