using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Result of loading or saving the system settings
/// </summary>
public sealed class SystemSettingsResult
{
    #region Properties

    /// <summary>
    /// Outcome of the request
    /// </summary>
    public required SystemSettingsResultStatus Status { get; init; }

    /// <summary>
    /// Settings in effect if <see cref="Status"/> is <see cref="SystemSettingsResultStatus.Succeeded"/>
    /// </summary>
    public SystemSettingsResponse? Settings { get; init; }

    /// <summary>
    /// Reason of the rejection if <see cref="Status"/> is <see cref="SystemSettingsResultStatus.Rejected"/>
    /// </summary>
    public SystemSettingsError? Error { get; init; }

    #endregion // Properties
}