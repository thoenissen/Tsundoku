using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Shows the missing volumes of the series of a scanned volume
/// </summary>
public partial class MissingVolumeList
{
    #region Properties

    /// <summary>
    /// Editions with their missing volumes
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<(EditionDto Edition, IReadOnlyList<VolumeDto> Volumes)> Editions { get; set; }

    #endregion // Properties
}