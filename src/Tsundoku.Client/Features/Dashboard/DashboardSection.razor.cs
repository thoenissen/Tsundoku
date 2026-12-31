using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Dashboard;

/// <summary>
/// Section of the dashboard with a heading and any content
/// </summary>
public partial class DashboardSection
{
    #region Properties

    /// <summary>
    /// Heading
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string Title { get; set; }

    /// <summary>
    /// Content below the heading
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required RenderFragment ChildContent { get; set; }

    #endregion // Properties
}