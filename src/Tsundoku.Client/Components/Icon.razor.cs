using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Components;

/// <summary>
/// Decorative line icon
/// </summary>
public partial class Icon
{
    #region Properties

    /// <summary>
    /// Icon to show
    /// </summary>
    [Parameter]
    public IconName Name { get; set; }

    #endregion // Properties
}