using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Covers;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Shows all values of a volume and changes them
/// </summary>
/// <remarks>
/// The components of the page only raise events. The page sends all commands, so that it never sends new ones while others are unanswered.
/// </remarks>
public partial class VolumeDetailPage
{
    #region Fields

    /// <summary>
    /// Open form
    /// </summary>
    private VolumeDetailEditor _editor;

    /// <summary>
    /// ISBN scanned last in the open form, or <see langword="null"/> if there is none
    /// </summary>
    private string? _scannedIsbn;

    /// <summary>
    /// Reason why the last change did not succeed
    /// </summary>
    private VolumeDetailProblem _problem;

    /// <summary>
    /// Identifier of the series opened after the deletion, which can no longer be found through the deleted volume
    /// </summary>
    private Guid? _seriesIdOfDeletion;

    /// <summary>
    /// Identifier of the signed-in user, or <see langword="null"/> as long as it is not known
    /// </summary>
    private Guid? _userId;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Identifier of the volume
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    /// <summary>
    /// Client storing the covers
    /// </summary>
    [Inject]
    public required CoverClient CoverClient { get; set; }

    /// <summary>
    /// Decides whether the volume is pre-ordered
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Provides the signed-in user
    /// </summary>
    [Inject]
    public required AccountService AccountService { get; set; }

    /// <summary>
    /// Volume, or <see langword="null"/> if it is not part of the collection
    /// </summary>
    private VolumeDto? Volume => Store.FindVolume(Id);

    /// <summary>
    /// Whether the volume is pre-ordered, which is shown instead of its status
    /// </summary>
    private bool IsPreOrdered => Volume is { } volume && Calendar.IsPreOrdered(volume);

    /// <summary>
    /// Edition of the volume
    /// </summary>
    private EditionDto? Edition => Volume is { } volume
                                       ? Store.FindEdition(volume.EditionId)
                                       : null;

    /// <summary>
    /// Series of the volume
    /// </summary>
    private SeriesDto? Series => Edition is { } edition
                                     ? Store.FindSeries(edition.SeriesId)
                                     : null;

    /// <summary>
    /// Read state the signed-in user has set manually, or <see langword="null"/> if there is none
    /// </summary>
    private VolumeReadOverrideDto? ReadOverride => Store.GetVolumeReadOverrides()
                                                        .FirstOrDefault(readOverride => readOverride.UserId == _userId && readOverride.VolumeId == Id);

    /// <summary>
    /// Label of the volume, or a text with its number
    /// </summary>
    private string Title => string.IsNullOrWhiteSpace(Volume?.Label)
                                ? L["VolumeDetail.Title", FormatNumber(Volume?.Number)].Value
                                : Volume.Label;

    /// <summary>
    /// Local date on which the volume was received, or <see langword="null"/> if it is not received or the date is unknown
    /// </summary>
    private DateOnly? ReceivedOn => Volume?.ReceivedAt is { } receivedAt
                                        ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(receivedAt, TimeProvider.LocalTimeZone).DateTime)
                                        : null;

    /// <summary>
    /// Editable values with their names
    /// </summary>
    private IEnumerable<(string Label, string Value)> Values => [
                                                                    (L["VolumeFields.Number"], FormatNumber(Volume?.Number)),
                                                                    (L["VolumeFields.Label"], ValueText.GetTextOrPlaceholder(Volume?.Label)),
                                                                    (L["VolumeFields.Isbn"], ValueText.GetTextOrPlaceholder(Volume?.Isbn)),
                                                                    (L["VolumeFields.ReleaseDate"], ValueText.FormatDate(Volume?.ReleaseDate)),
                                                                    (L["VolumeFields.ListPrice"], ValueText.FormatPrice(Volume?.ListPrice))
                                                                ];

    /// <summary>
    /// Order items of the volume with their orders, starting with the newest order
    /// </summary>
    private IReadOnlyList<(OrderItemDto Item, OrderDto Order)> OrderHistory
    {
        get
        {
            var history = new List<(OrderItemDto Item, OrderDto Order)>();

            foreach (var item in Store.GetOrderItemsOfVolume(Id))
            {
                if (Store.FindOrder(item.OrderId) is { } order)
                {
                    history.Add((item, order));
                }
            }

            return history.OrderByDescending(entry => entry.Order.OrderDate)
                          .ThenByDescending(entry => entry.Order.Id)
                          .ToList();
        }
    }

    /// <summary>
    /// Text describing why the last change did not succeed, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    private string? ProblemText => _problem switch
                                   {
                                       VolumeDetailProblem.NotSaved => L["SeriesDetail.NotSaved"].Value,
                                       VolumeDetailProblem.Unconfirmed => L["SeriesDetail.Unconfirmed"].Value,
                                       VolumeDetailProblem.DuplicateIsbn => L["VolumeDetail.DuplicateIsbn"].Value,
                                       VolumeDetailProblem.CoverRefused => L["VolumeDetail.CoverRefused", CoverLimits.MaxImageMegabytes].Value,
                                       VolumeDetailProblem.CoverNotUploaded => L["VolumeDetail.CoverNotUploaded"].Value,
                                       _ => null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Formats a number
    /// </summary>
    /// <param name="number">Number</param>
    /// <returns>The formatted number, or a placeholder if it is missing</returns>
    private static string FormatNumber(decimal? number)
    {
        return number == null
                   ? ValueText.MissingValue
                   : VolumeText.FormatNumber(number.Value, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Opens a form
    /// </summary>
    /// <param name="editor">Form</param>
    private void OpenEditor(VolumeDetailEditor editor)
    {
        _editor = editor;
        _scannedIsbn = null;
        _problem = VolumeDetailProblem.None;
    }

    /// <summary>
    /// Closes the open form
    /// </summary>
    private void CloseEditor()
    {
        OpenEditor(VolumeDetailEditor.None);
    }

    /// <summary>
    /// Shows a scanned ISBN, which is only assigned after a confirmation: a wrong book in front of the camera must not replace an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void ShowScannedIsbn(string isbn)
    {
        _scannedIsbn = isbn;

        if (_problem == VolumeDetailProblem.DuplicateIsbn)
        {
            _problem = VolumeDetailProblem.None;
        }
    }

    /// <summary>
    /// Sets, changes or removes the manual read state of the signed-in user, unless the chosen one already applies
    /// </summary>
    /// <param name="volume">Volume shown to the user</param>
    /// <param name="isRead">Whether the user has read the volume, or <see langword="null"/> to use the progress on AniList again</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SetReadOverrideAsync(VolumeDto volume, bool? isRead)
    {
        var current = ReadOverride;

        return _userId is { } userId && current?.IsRead != isRead
                   ? SubmitAsync([VolumeCommands.SetReadOverride(volume, userId, current, isRead)])
                   : Task.CompletedTask;
    }

    /// <summary>
    /// Deletes the volume
    /// </summary>
    /// <param name="volume">Volume shown to the user</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task DeleteAsync(VolumeDto volume)
    {
        _seriesIdOfDeletion = Edition?.SeriesId;

        return SubmitAsync([VolumeCommands.Delete(volume)]);
    }

    /// <summary>
    /// Uploads the chosen file and assigns it to the volume shown at this moment, even if the user leaves the page in the meantime
    /// </summary>
    /// <param name="arguments">Chosen files</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task UploadCoverAsync(InputFileChangeEventArgs arguments)
    {
        // Cancelling the file chooser also raises the event, but without a file.
        if (arguments.FileCount == 0 || Volume is not { } volume)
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
                                                   ? [VolumeCommands.SetCover(volume, coverImageId)]
                                                   : null;
                                    },
                                    () => _problem = status == CoverUploadStatus.Refused
                                                         ? VolumeDetailProblem.CoverRefused
                                                         : VolumeDetailProblem.CoverNotUploaded);
    }

    /// <summary>
    /// Opens the series if the volume was deleted, also if the answer was lost but the collection already shows the deletion
    /// </summary>
    /// <param name="commands">Commands of the change</param>
    /// <returns><see langword="true"/> if the series was opened, so there is nothing more to show</returns>
    private bool LeaveAfterDeletion(IReadOnlyList<SyncCommand> commands)
    {
        if (Volume != null
            || _seriesIdOfDeletion == null
            || commands.OfType<DeleteVolumeCommand>().Any() == false)
        {
            return false;
        }

        Navigation.NavigateTo($"series/{_seriesIdOfDeletion}");

        return true;
    }

    /// <summary>
    /// Shows the answer of the server
    /// </summary>
    /// <param name="results">Results of the commands</param>
    private void ShowResults(IReadOnlyList<SyncCommandResult> results)
    {
        if (results.Any(result => result.Error == SyncCommandError.DuplicateIsbn))
        {
            // The form stays open, so that the user can correct the ISBN.
            _problem = VolumeDetailProblem.DuplicateIsbn;

            return;
        }

        CloseEditor();

        if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
        {
            _problem = VolumeDetailProblem.NotSaved;
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        var result = await AccountService.GetCurrentUserAsync();

        _userId = result.User?.Id;
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (StartVisit(Id))
        {
            CloseEditor();
        }
    }

    #endregion // ComponentBase

    #region CollectionPage

    /// <inheritdoc/>
    /// <remarks>
    /// The number of users is part of it, because the list of their read states moves the buttons below it.
    /// </remarks>
    protected override object GetControls()
    {
        return (Id, Store.IsLoaded, Store.HasLoadFailed, Volume != null, _editor, _scannedIsbn, Volume?.CoverImageId != null, _problem, _userId != null, Store.GetUsers().Count);
    }

    /// <inheritdoc/>
    protected override void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        switch (outcome)
        {
            case SubmissionOutcome.Invalid:
                {
                    _problem = VolumeDetailProblem.NotSaved;
                }
                break;

            case SubmissionOutcome.Unanswered:
                {
                    if (LeaveAfterDeletion(commands) == false)
                    {
                        _problem = VolumeDetailProblem.Unconfirmed;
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
                    _problem = VolumeDetailProblem.None;
                }
                break;
        }
    }

    #endregion // CollectionPage
}