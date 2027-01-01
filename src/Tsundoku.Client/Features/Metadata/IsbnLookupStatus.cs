namespace Tsundoku.Client.Features.Metadata;

/// <summary>
/// Outcome of a metadata lookup
/// </summary>
public enum IsbnLookupStatus
{
    /// <summary>
    /// A source knows the ISBN
    /// </summary>
    Found,

    /// <summary>
    /// No source knows the ISBN
    /// </summary>
    Unknown,

    /// <summary>
    /// The server or a source cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}