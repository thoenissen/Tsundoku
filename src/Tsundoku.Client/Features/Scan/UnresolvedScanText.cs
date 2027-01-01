using Microsoft.Extensions.Localization;

using Tsundoku.Client.Components;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Formats the values of an unresolved scan, which several pages show
/// </summary>
public static class UnresolvedScanText
{
    #region Methods

    /// <summary>
    /// Gets the text of a state
    /// </summary>
    /// <param name="state">State</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The text</returns>
    public static string GetState(UnresolvedScanState state, IStringLocalizer<SharedResources> localizer)
    {
        return state == UnresolvedScanState.Unconfirmed
                   ? localizer["SeriesDetail.Unconfirmed"]
                   : localizer[$"Scan.{state}"];
    }

    /// <summary>
    /// Gets the text of a problem
    /// </summary>
    /// <param name="problem">Problem</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The text, or <see langword="null"/> if there is no problem</returns>
    public static string? GetProblem(UnresolvedScanProblem problem, IStringLocalizer<SharedResources> localizer)
    {
        return problem switch
               {
                   UnresolvedScanProblem.DismissFailed => localizer["Scan.DismissFailed"].Value,
                   UnresolvedScanProblem.ResolveFailed => localizer["Scan.ResolveFailed"].Value,
                   UnresolvedScanProblem.AssignmentRejected => localizer["SeriesDetail.NotSaved"].Value,
                   UnresolvedScanProblem.DuplicateIsbn => localizer["VolumeDetail.DuplicateIsbn"].Value,
                   _ => null
               };
    }

    /// <summary>
    /// Gets the text with the local date of a scan
    /// </summary>
    /// <param name="scannedAt">Point in time of the scan</param>
    /// <param name="timeZone">Time zone of the device</param>
    /// <param name="localizer">Provides the localized texts</param>
    /// <returns>The text</returns>
    public static string GetScannedOn(DateTimeOffset scannedAt, TimeZoneInfo timeZone, IStringLocalizer<SharedResources> localizer)
    {
        var scannedOn = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(scannedAt, timeZone).DateTime);

        return localizer["Scan.ScannedOn", ValueText.FormatDate(scannedOn)];
    }

    #endregion // Methods
}