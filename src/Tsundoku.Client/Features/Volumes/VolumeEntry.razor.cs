using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Entry of a list that shows a volume with its cover and opens a page
/// </summary>
public partial class VolumeEntry
{
    #region Properties

    /// <summary>
    /// Volume to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeDto Volume { get; set; }

    /// <summary>
    /// Address of the page the entry opens
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Href { get; set; }

    /// <summary>
    /// Lines below the title and the edition, for example why the volume is listed
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required RenderFragment ChildContent { get; set; }

    /// <summary>
    /// Collection containing the edition and the series of the volume
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Edition of the volume
    /// </summary>
    private EditionDto? Edition => Store.FindEdition(Volume.EditionId);

    /// <summary>
    /// Series of the volume
    /// </summary>
    private SeriesDto? Series => Edition is { } edition
                                     ? Store.FindSeries(edition.SeriesId)
                                     : null;

    #endregion // Properties
}