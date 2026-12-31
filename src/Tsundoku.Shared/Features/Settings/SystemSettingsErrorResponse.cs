namespace Tsundoku.Shared.Features.Settings;

/// <summary>
/// Response to rejected system settings
/// </summary>
public sealed class SystemSettingsErrorResponse
{
    #region Properties

    /// <summary>
    /// Reason of the rejection
    /// </summary>
    public required SystemSettingsError Error { get; init; }

    #endregion // Properties
}