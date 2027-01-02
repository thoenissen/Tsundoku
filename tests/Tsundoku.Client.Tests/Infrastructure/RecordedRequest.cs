namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// HTTP request sent by the client under test
/// </summary>
public sealed class RecordedRequest
{
    #region Properties

    /// <summary>
    /// HTTP method
    /// </summary>
    public required HttpMethod Method { get; init; }

    /// <summary>
    /// Absolute path of the request
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Query string of the request with the question mark, or an empty string if it has none
    /// </summary>
    public required string Query { get; init; }

    /// <summary>
    /// Headers of the request
    /// </summary>
    public required IReadOnlyDictionary<string, string> Headers { get; init; }

    /// <summary>
    /// Body of the request, or <see langword="null"/> if the request has no body
    /// </summary>
    public string? Body { get; init; }

    /// <summary>
    /// Bytes of the body, or <see langword="null"/> if the request has no body
    /// </summary>
    public IReadOnlyList<byte>? Content { get; init; }

    /// <summary>
    /// Content type of the body, or <see langword="null"/> if the request has none
    /// </summary>
    public string? ContentType { get; init; }

    #endregion // Properties
}