using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Shows the result of the last scan or assignment in the mode <see cref="ScanMode.Receive"/>
/// </summary>
public partial class ReceiveResultCard
{
    #region Properties

    /// <summary>
    /// Result to show
    /// </summary>
    /// <remarks>
    /// Its volume is shown instead of the one of the collection, which may have been deleted in the meantime.
    /// </remarks>
    [Parameter]
    [EditorRequired]
    public required ReceiveResult Result { get; set; }

    /// <summary>
    /// Collection containing the stored scans
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Local state of the scans
    /// </summary>
    [Inject]
    public required UnresolvedScanQueue Queue { get; set; }

    /// <summary>
    /// Unresolved scan of the ISBN, or <see langword="null"/> if there is none
    /// </summary>
    private UnresolvedScanOverviewEntry? Entry => UnresolvedScanOverview.Find(Store, Queue, Result.Isbn);

    /// <summary>
    /// State to show, or <see langword="null"/> if there is none or it tells nothing: that a scan was stored is only of interest as long as
    /// no volume has the ISBN
    /// </summary>
    private UnresolvedScanState? State => Entry?.State is { } state
                                          && (state != UnresolvedScanState.Stored || Store.FindVolumeByIsbn(Result.Isbn) == null)
                                              ? state
                                              : null;

    /// <summary>
    /// Problem to show, except for a rejected assignment, whose reason <see cref="IsbnAssignment"/> shows at its form
    /// </summary>
    private UnresolvedScanProblem Problem => Queue.Find(Result.Isbn)?.Problem is { } problem and not UnresolvedScanProblem.AssignmentRejected
                                                 ? problem
                                                 : UnresolvedScanProblem.None;

    /// <summary>
    /// Text about an ISBN no volume had at the scan
    /// </summary>
    /// <remarks>
    /// It follows the collection, because a volume can have the ISBN by now.
    /// </remarks>
    private string UnknownText
    {
        get
        {
            // The collection is no evidence as long as the assignment is not answered.
            if (Entry?.State is UnresolvedScanState.Assigning or UnresolvedScanState.Unconfirmed)
            {
                return L["Scan.Isbn", Result.Isbn];
            }

            return Store.FindVolumeByIsbn(Result.Isbn) == null
                       ? L["Scan.UnknownIsbn", Result.Isbn]
                       : L["Scan.KnownIsbn", Result.Isbn];
        }
    }

    /// <summary>
    /// Whether the receipt was not saved or not confirmed, so the outcome at the scan must not be shown
    /// </summary>
    private bool HasProblem => Result.Receipt is { Problem: not ScanReceiptProblem.None };

    /// <summary>
    /// Text of the problem, or of the outcome if there is no problem
    /// </summary>
    private string OutcomeText => Result switch
                                  {
                                      { Receipt.Problem: ScanReceiptProblem.NotSaved } => L["SeriesDetail.NotSaved"],
                                      { Receipt.Problem: ScanReceiptProblem.Unconfirmed } => L["SeriesDetail.Unconfirmed"],
                                      { Outcome: ReceiveOutcome.AlreadyReceived, IsAssigned: true } => L["Scan.IsbnAssigned"],
                                      { Outcome: ReceiveOutcome.AlreadyReceived } => L["Scan.AlreadyReceived"],
                                      _ => L["Scan.Received"]
                                  };

    #endregion // Properties
}