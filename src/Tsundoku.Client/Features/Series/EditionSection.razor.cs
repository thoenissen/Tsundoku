using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Edition of a series with its volumes and actions
/// </summary>
/// <remarks>
/// The section only raises events; the page sends the commands.
/// </remarks>
public partial class EditionSection
{
    #region Properties

    /// <summary>
    /// Edition to show
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required EditionDto Edition { get; set; }

    /// <summary>
    /// Volumes of the edition in the order in which they are shown
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<VolumeDto> Volumes { get; set; }

    /// <summary>
    /// Read states of the volumes
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required VolumeReadStates ReadStates { get; set; }

    /// <summary>
    /// Open form of this edition
    /// </summary>
    [Parameter]
    public SeriesDetailEditor Editor { get; set; }

    /// <summary>
    /// Number of order items deleted with the edition, which is only set while the deletion is being confirmed
    /// </summary>
    [Parameter]
    public int OrderItemCount { get; set; }

    /// <summary>
    /// Whether the actions are offered, which is not the case while a form of the page is open
    /// </summary>
    [Parameter]
    public bool HasActions { get; set; }

    /// <summary>
    /// Whether a tap on a volume selects it
    /// </summary>
    [Parameter]
    public bool IsSelecting { get; set; }

    /// <summary>
    /// Identifiers of the selected volumes of all editions
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlySet<Guid> SelectedVolumeIds { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the identifier of a volume the user selects or deselects
    /// </summary>
    [Parameter]
    public EventCallback<Guid> OnVolumeToggled { get; set; }

    /// <summary>
    /// Raised when the user selects all volumes of the edition
    /// </summary>
    [Parameter]
    public EventCallback OnAllSelected { get; set; }

    /// <summary>
    /// Raised with the form the user opens
    /// </summary>
    [Parameter]
    public EventCallback<SeriesDetailEditor> OnEditorOpened { get; set; }

    /// <summary>
    /// Raised when the user closes the open form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnEditorClosed { get; set; }

    /// <summary>
    /// Raised with the commands of a change
    /// </summary>
    [Parameter]
    public EventCallback<IReadOnlyList<SyncCommand>> OnSubmitted { get; set; }

    /// <summary>
    /// Language, publisher and kind of the edition
    /// </summary>
    private string Detail
    {
        get
        {
            var details = new List<string>
                          {
                              L[$"EditionLanguage.{Edition.Language}"]
                          };

            if (string.IsNullOrWhiteSpace(Edition.Publisher) == false)
            {
                details.Add(Edition.Publisher);
            }

            if (Edition.IsSpecialEdition)
            {
                details.Add(L["EditionFields.SpecialEdition"]);
            }

            return string.Join(" · ", details);
        }
    }

    /// <summary>
    /// Number of the volume that is added with one tap
    /// </summary>
    private decimal NextNumber => EditionCommands.GetNextNumber(Volumes);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Submits the commands that add volumes to the edition
    /// </summary>
    /// <param name="numbers">Numbers of the volumes</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task AddVolumesAsync(IReadOnlyList<decimal> numbers)
    {
        return OnSubmitted.InvokeAsync(EditionCommands.CreateVolumes(Edition.Id, numbers));
    }

    #endregion // Methods
}