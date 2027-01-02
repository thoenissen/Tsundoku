namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Passes requests on to a signed-in client unless the connection is interrupted
/// </summary>
public sealed class InterruptibleHandler : HttpMessageHandler
{
    #region Fields

    /// <summary>
    /// Client that sends the requests
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="InterruptibleHandler"/> class
    /// </summary>
    /// <param name="client">Client that sends the requests</param>
    public InterruptibleHandler(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Whether every request fails as if the server could not be reached
    /// </summary>
    public bool IsInterrupted { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates a client that uses this connection
    /// </summary>
    /// <returns>The client, which does not dispose the connection</returns>
    public HttpClient CreateClient()
    {
        return new HttpClient(this, false)
               {
                   BaseAddress = _client.BaseAddress
               };
    }

    #endregion // Methods

    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (IsInterrupted)
        {
            throw new HttpRequestException("The server cannot be reached.");
        }

        // A message can only be sent once, so the other client needs one of its own.
        using (var message = new HttpRequestMessage(request.Method, request.RequestUri))
        {
            if (request.Content != null)
            {
                message.Content = new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(cancellationToken));
                message.Content.Headers.ContentType = request.Content.Headers.ContentType;
            }

            return await _client.SendAsync(message, cancellationToken);
        }
    }

    #endregion // HttpMessageHandler
}