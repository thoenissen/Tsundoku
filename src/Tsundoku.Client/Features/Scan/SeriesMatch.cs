namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// How well the title of a series matches the title found by a lookup, starting with the best match
/// </summary>
public enum SeriesMatch
{
    /// <summary>
    /// The titles are equal
    /// </summary>
    Equal,

    /// <summary>
    /// One title contains all words of the other
    /// </summary>
    Contained,

    /// <summary>
    /// The titles share at least one long word
    /// </summary>
    SharedWord,

    /// <summary>
    /// The titles have nothing in common
    /// </summary>
    None
}