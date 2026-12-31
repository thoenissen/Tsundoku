using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Avatars of the users who have read a volume, followed by the ones who are currently reading it
/// </summary>
/// <remarks>
/// The row is hidden from assistive technologies, so the component using it has to name the users.
/// </remarks>
public partial class VolumeReaders
{
    #region Properties

    /// <summary>
    /// Read states of the volume, of which the unread ones are not shown
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<VolumeReadState> ReadStates { get; set; }

    #endregion // Properties
}