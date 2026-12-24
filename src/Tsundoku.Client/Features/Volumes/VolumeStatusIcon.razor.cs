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
    /// Whether the volume is pre-ordered, which is shown instead of its status
    /// </summary>
    [Parameter]
    public bool IsPreOrdered { get; set; }

    /// <summary>
    /// Icon showing the status
    /// </summary>
    private IconName Name => IsPreOrdered
                                 ? IconName.PreOrdered
                                 : StatusName;

    /// <summary>
    /// Icon of <see cref="Status"/>
    /// </summary>
    private IconName StatusName => Status switch
                                   {
                                       VolumeStatus.Wishlist => IconName.Wishlist,
                                       VolumeStatus.Ordered => IconName.Orders,
                                       VolumeStatus.Received => IconName.Received,
                                       _ => IconName.NotOwned
                                   };

    #endregion // Properties
}