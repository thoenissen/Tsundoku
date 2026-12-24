using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Fields for the values of an edition, shared by the forms that create and edit one
/// </summary>
public partial class EditionFields
{
    #region Properties

    /// <summary>
    /// Values shown and changed by the fields
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required EditionInput Input { get; set; }

    /// <summary>
    /// Start of the identifiers of the fields, which are unique on the page
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required string IdPrefix { get; set; }

    /// <summary>
    /// Whether invalid values are reported
    /// </summary>
    [Parameter]
    public bool ShowErrors { get; set; }

    /// <summary>
    /// Whether the number of volumes can be entered
    /// </summary>
    [Parameter]
    public bool HasVolumeCount { get; set; }

    #endregion // Properties
}