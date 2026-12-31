namespace Tsundoku.Shared.Features.Progress;

/// <summary>
/// Read state of a volume for one user
/// </summary>
/// <remarks>
/// The state is derived by the <see cref="ReadStateResolver"/> and neither stored nor sent.
/// </remarks>
public enum ReadState
{
    /// <summary>
    /// The user has not read the volume
    /// </summary>
    Unread,

    /// <summary>
    /// The volume is the next one of a series the user is reading
    /// </summary>
    CurrentlyReading,

    /// <summary>
    /// The user has read the volume
    /// </summary>
    Read
}