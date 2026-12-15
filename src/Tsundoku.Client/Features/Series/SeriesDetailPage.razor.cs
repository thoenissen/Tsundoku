using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Editions of a series with their volumes
/// </summary>
public partial class SeriesDetailPage
{
    #region Properties

    /// <summary>
    /// Identifier of the series
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    #endregion // Properties
}