using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Components;

/// <summary>
/// Content of a page that is not implemented yet
/// </summary>
public partial class PlaceholderPage
{
    #region Properties

    /// <summary>
    /// Localized title of the page
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    #endregion // Properties
}