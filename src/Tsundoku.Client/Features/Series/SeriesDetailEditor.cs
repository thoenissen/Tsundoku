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
    AddVolumes,

    /// <summary>
    /// Adds an edition to the series
    /// </summary>
    AddEdition,

    /// <summary>
    /// Changes the values of an edition
    /// </summary>
    EditEdition,

    /// <summary>
    /// Asks for confirmation before an edition is deleted
    /// </summary>
    DeleteEdition,

    /// <summary>
    /// Changes the values of the series
    /// </summary>
    EditSeries,

    /// <summary>
    /// Assigns, replaces or removes the cover of the series
    /// </summary>
    EditCover,

    /// <summary>
    /// Asks for confirmation before the series is deleted
    /// </summary>
    DeleteSeries
}