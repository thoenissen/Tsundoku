namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Outcome of loading or saving the system settings
/// </summary>
public enum SystemSettingsResultStatus
{
    /// <summary>
    /// The request succeeded
    /// </summary>
    Succeeded,

    /// <summary>
    /// The server rejected the settings and reported the reason
    /// </summary>
    Rejected,

    /// <summary>
    /// The server cannot be reached or returned an unexpected response
    /// </summary>
    Failed
}