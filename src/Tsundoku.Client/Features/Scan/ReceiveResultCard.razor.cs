using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Shows the result of the last scan in the mode <see cref="ScanMode.Receive"/>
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
                                      { Outcome: ReceiveOutcome.AlreadyReceived } => L["Scan.AlreadyReceived"],
                                      _ => L["Scan.Received"]
                                  };

    #endregion // Properties
}