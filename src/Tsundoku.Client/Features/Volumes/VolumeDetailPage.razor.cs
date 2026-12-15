using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Details of a volume
/// </summary>
public partial class VolumeDetailPage
{
    #region Properties

    /// <summary>
    /// Identifier of the volume
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    #endregion // Properties
}