namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Forms of the page of a series, of which at most one is open
/// </summary>
public enum SeriesDetailEditor
{
    /// <summary>
    /// No form is open
    /// </summary>
    None,

    /// <summary>
    /// Adds several volumes to an edition
    /// </summary>
    AddVolumes
}