using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Covers;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Shows a series and its editions with their volumes, changes them and deletes the series
/// </summary>
/// <remarks>
/// The components of the page only raise events. The page sends all commands, so that it never sends new ones while others are unanswered.
/// </remarks>
public partial class SeriesDetailPage
{
    #region Fields

    /// <summary>
    /// Identifiers of the selected volumes, which may include volumes deleted in the meantime
    /// </summary>
    private readonly HashSet<Guid> _selectedVolumeIds = [];

    /// <summary>
    /// Whether a tap on a volume selects it
    /// </summary>
    private bool _isSelecting;

    /// <summary>
    /// Last opened form
    /// </summary>
    private SeriesDetailEditor _editor;

    /// <summary>
    /// Identifier of the edition the form belongs to, or <see langword="null"/> if it belongs to the series
    /// </summary>
    private Guid? _editorEditionId;

    /// <summary>
    /// Reason why the last change did not succeed
    /// </summary>
    private SeriesDetailProblem _problem;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Identifier of the series
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    /// <summary>
    /// Client storing uploaded covers
    /// </summary>
    [Inject]
    public required CoverClient CoverClient { get; set; }

    /// <summary>
    /// Client storing covers from AniList
    /// </summary>
    [Inject]
    public required AniListSearchClient AniListClient { get; set; }

    /// <summary>
    /// Series, or <see langword="null"/> if it is not part of the collection
    /// </summary>
    private SeriesDto? Series => Store.FindSeries(Id);

    /// <summary>
    /// Titles shown in addition to the main title
    /// </summary>
    private IEnumerable<string> OtherTitles => new[] { Series?.TitleEnglish, Series?.TitleNative }.OfType<string>()
                                                                                                  .Where(title => string.IsNullOrWhiteSpace(title) == false && title != Series?.TitleRomaji)
                                                                                                  .Distinct(StringComparer.Ordinal);

    /// <summary>
    /// Editions of the series
    /// </summary>
    private IReadOnlyList<EditionDto> Editions => Store.GetEditions(Id);

    /// <summary>
    /// Volumes of all editions
    /// </summary>
    private IReadOnlyList<VolumeDto> Volumes => Editions.SelectMany(edition => Store.GetVolumes(edition.Id)).ToList();

    /// <summary>
    /// Selected volumes that still exist
    /// </summary>
    private IReadOnlyList<VolumeDto> SelectedVolumes => Volumes.Where(volume => _selectedVolumeIds.Contains(volume.Id)).ToList();

    /// <summary>
    /// Text describing why the last change did not succeed, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    private string? ProblemText => _problem switch
                                   {
                                       SeriesDetailProblem.NotSaved => L["SeriesDetail.NotSaved"].Value,
                                       SeriesDetailProblem.Unconfirmed => L["SeriesDetail.Unconfirmed"].Value,
                                       SeriesDetailProblem.Incomplete => L["SeriesDetail.Incomplete"].Value,
                                       SeriesDetailProblem.CoverRefused => L["VolumeDetail.CoverRefused", CoverLimits.MaxImageMegabytes].Value,
                                       SeriesDetailProblem.CoverNotUploaded => L["VolumeDetail.CoverNotUploaded"].Value,
                                       SeriesDetailProblem.CoverUnavailable => L["SeriesDetail.CoverUnavailable"].Value,
                                       SeriesDetailProblem.CoverNotLoaded => L["SeriesDetail.CoverNotLoaded"].Value,
                                       _ => null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the open form
    /// </summary>
    /// <returns>The form; the form of an edition another user has deleted counts as closed</returns>
    private SeriesDetailEditor GetOpenEditor()
    {
        return _editorEditionId is { } editionId && Store.FindEdition(editionId) == null
                   ? SeriesDetailEditor.None
                   : _editor;
    }

    /// <summary>
    /// Gets the open form of an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <returns>The form, or <see cref="SeriesDetailEditor.None"/> if the open form does not belong to the edition</returns>
    private SeriesDetailEditor GetEditor(EditionDto edition)
    {
        return _editorEditionId == edition.Id
                   ? GetOpenEditor()
                   : SeriesDetailEditor.None;
    }

    /// <summary>
    /// Counts the order items of volumes
    /// </summary>
    /// <param name="volumes">Volumes</param>
    /// <returns>The number of items in every state</returns>
    private int CountOrderItems(IReadOnlyList<VolumeDto> volumes)
    {
        // Every query of the store reads the items of all orders, so they are queried once instead of once per volume.
        var volumeIds = volumes.Select(volume => volume.Id).ToHashSet();

        return Store.GetOrderItems().Count(item => volumeIds.Contains(item.VolumeId));
    }

    /// <summary>
    /// Counts the order items deleted with an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <returns>The number of items, or 0 if the deletion of the edition is not being confirmed, so that the items are only read when the number is shown</returns>
    private int CountOrderItemsToDelete(EditionDto edition)
    {
        return GetEditor(edition) == SeriesDetailEditor.DeleteEdition
                   ? CountOrderItems(Store.GetVolumes(edition.Id))
                   : 0;
    }

    /// <summary>
    /// Checks whether the actions of the page and its editions are offered
    /// </summary>
    /// <returns><see langword="true"/> if no volumes are being selected and no form is open</returns>
    private bool HasActions()
    {
        return _isSelecting == false && GetOpenEditor() == SeriesDetailEditor.None;
    }

    /// <summary>
    /// Opens a form
    /// </summary>
    /// <param name="editor">Form</param>
    /// <param name="editionId">Identifier of the edition the form belongs to, or <see langword="null"/> if it belongs to the series</param>
    private void OpenEditor(SeriesDetailEditor editor, Guid? editionId)
    {
        _editor = editor;
        _editorEditionId = editionId;
        _problem = SeriesDetailProblem.None;
    }

    /// <summary>
    /// Closes the open form
    /// </summary>
    private void CloseEditor()
    {
        OpenEditor(SeriesDetailEditor.None, null);
    }

    /// <summary>
    /// Lets a tap on a volume select it
    /// </summary>
    private void StartSelection()
    {
        _isSelecting = true;
        _problem = SeriesDetailProblem.None;
    }

    /// <summary>
    /// Lets a tap on a volume open it again
    /// </summary>
    private void EndSelection()
    {
        _isSelecting = false;
        _selectedVolumeIds.Clear();
    }

    /// <summary>
    /// Selects a volume, or deselects it if it is selected
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    private void ToggleVolume(Guid volumeId)
    {
        if (_selectedVolumeIds.Add(volumeId) == false)
        {
            _selectedVolumeIds.Remove(volumeId);
        }
    }

    /// <summary>
    /// Selects all volumes of an edition in addition to the selected ones
    /// </summary>
    /// <param name="edition">Edition</param>
    private void SelectAll(EditionDto edition)
    {
        _selectedVolumeIds.UnionWith(Store.GetVolumes(edition.Id).Select(volume => volume.Id));
    }

    /// <summary>
    /// Changes the status of the selected volumes
    /// </summary>
    /// <param name="status">New status</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SetStatusAsync(VolumeStatus status)
    {
        // Volumes that already have the status are included, because another user may have changed them without the change being received yet.
        return SubmitAsync(SelectedVolumes.Select(volume => new SetVolumeStatusCommand
                                                            {
                                                                EntityId = volume.Id,
                                                                BaseVersion = volume.Version,
                                                                Status = status
                                                            })
                                          .ToList());
    }

    /// <summary>
    /// Opens the page that creates an order with the selected volumes, which leaves out the received ones and says so
    /// </summary>
    private void OrderSelectedVolumes()
    {
        Navigation.NavigateTo("orders/new",
                              new NavigationOptions
                              {
                                  HistoryEntryState = OrderSelection.Create(SelectedVolumes.Select(volume => volume.Id))
                              });
    }

    /// <summary>
    /// Uploads the chosen file and assigns it to the series shown at this moment, even if the user leaves the page in the meantime
    /// </summary>
    /// <param name="arguments">Chosen files</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UploadCoverAsync(InputFileChangeEventArgs arguments)
    {
        // Cancelling the file chooser also raises the event, but without a file.
        if (arguments.FileCount == 0 || Series is not { } series)
        {
            return;
        }

        var file = arguments.File;
        var coverImageId = Guid.CreateVersion7();
        var status = CoverUploadStatus.Failed;

        await PrepareAndSubmitAsync(async () =>
                                    {
                                        status = await CoverClient.UploadAsync(coverImageId, file);

                                        return status == CoverUploadStatus.Stored
                                                   ? [SeriesCommands.SetCover(series, coverImageId)]
                                                   : null;
                                    },
                                    () => _problem = status == CoverUploadStatus.Refused
                                                         ? SeriesDetailProblem.CoverRefused
                                                         : SeriesDetailProblem.CoverNotUploaded);
    }

    /// <summary>
    /// Assigns the cover AniList currently has to the series shown at this moment, even if the user leaves the page in the meantime
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UseAniListCoverAsync()
    {
        // A second tap can arrive before the button is rendered as disabled, and the preparation does not regard the lock.
        if (IsLocked || Series is not { } series)
        {
            return;
        }

        var coverImageId = Guid.CreateVersion7();
        var status = CoverStoreStatus.Failed;

        await PrepareAndSubmitAsync(async () =>
                                    {
                                        status = await AniListClient.StoreCoverOfMediaAsync(series.AniListMediaId, coverImageId);

                                        return status == CoverStoreStatus.Stored
                                                   ? [SeriesCommands.SetCover(series, coverImageId)]
                                                   : null;
                                    },
                                    () => _problem = status == CoverStoreStatus.Unavailable
                                                         ? SeriesDetailProblem.CoverUnavailable
                                                         : SeriesDetailProblem.CoverNotLoaded);
    }

    /// <summary>
    /// Opens the collection if the series was deleted, also if the answer was lost but the collection already shows the deletion
    /// </summary>
    /// <param name="commands">Commands of the change</param>
    /// <returns><see langword="true"/> if the collection was opened, so there is nothing more to show</returns>
    private bool LeaveAfterDeletion(IReadOnlyList<SyncCommand> commands)
    {
        if (Series != null
            || commands.OfType<DeleteSeriesCommand>().Any() == false)
        {
            return false;
        }

        Navigation.NavigateTo("series");

        return true;
    }

    /// <summary>
    /// Shows the answer of the server
    /// </summary>
    /// <param name="results">Results of the commands</param>
    private void ShowResults(IReadOnlyList<SyncCommandResult> results)
    {
        CloseEditor();
        EndSelection();

        if (results.Any(result => result.Error == SyncCommandError.CoverNotFound))
        {
            _problem = SeriesDetailProblem.NotSaved;
        }
        else if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
        {
            _problem = SeriesDetailProblem.Incomplete;
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (StartVisit(Id))
        {
            CloseEditor();
            EndSelection();
        }
    }

    #endregion // ComponentBase

    #region CollectionPage

    /// <inheritdoc/>
    /// <remarks>
    /// The volumes are not part of it, so that several volumes can be added with one tap each.
    /// </remarks>
    protected override object GetControls()
    {
        return (Id, Store.IsLoaded, Store.HasLoadFailed, Series != null, GetOpenEditor(), _editorEditionId, Series?.CoverImageId != null, _isSelecting, _problem);
    }

    /// <inheritdoc/>
    protected override void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        switch (outcome)
        {
            case SubmissionOutcome.Invalid:
                {
                    _problem = SeriesDetailProblem.NotSaved;
                }
                break;

            case SubmissionOutcome.Unanswered:
                {
                    if (LeaveAfterDeletion(commands) == false)
                    {
                        _problem = SeriesDetailProblem.Unconfirmed;
                    }
                }
                break;

            case SubmissionOutcome.Answered:
                {
                    if (LeaveAfterDeletion(commands) == false)
                    {
                        ShowResults(results);
                    }
                }
                break;

            default:
                {
                    _problem = SeriesDetailProblem.None;
                }
                break;
        }
    }

    #endregion // CollectionPage
}