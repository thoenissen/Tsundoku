using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Icon of the status of a volume
/// </summary>
public partial class VolumeStatusIcon
{
    #region Properties

    /// <summary>
    /// Status
    /// </summary>
    [Parameter]
    public VolumeStatus Status { get; set; }

    /// <summary>
    /// Icon showing the status
    /// </summary>
    private IconName Name => Status switch
                             {
                                 VolumeStatus.Wishlist => IconName.Wishlist,
                                 VolumeStatus.Ordered => IconName.Orders,
                                 VolumeStatus.Received => IconName.Received,
                                 _ => IconName.NotOwned
                             };

    #endregion // Properties
}