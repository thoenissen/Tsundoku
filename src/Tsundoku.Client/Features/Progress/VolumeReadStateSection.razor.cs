using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Read state of a volume for every user, and the buttons with which the signed-in user sets the own one
/// </summary>
/// <remarks>
/// The section only raises an event; the page sends the command.
/// </remarks>
public partial class VolumeReadStateSection
{
    #region Properties

    /// <summary>
    /// Read states of all users
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlyList<VolumeReadState> ReadStates { get; set; }

    /// <summary>
    /// Whether the read state can be set, for which the signed-in user has to be known
    /// </summary>
    [Parameter]
    public bool CanOverride { get; set; }

    /// <summary>
    /// Read state the signed-in user has set, or <see langword="null"/> if the one from AniList applies
    /// </summary>
    [Parameter]
    public bool? Override { get; set; }

    /// <summary>
    /// Whether the buttons are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised with the chosen read state, or <see langword="null"/> for the one from AniList; it can be the current one
    /// </summary>
    [Parameter]
    public EventCallback<bool?> OnOverrideSelected { get; set; }

    /// <summary>
    /// Values the user can choose with their texts
    /// </summary>
    private IEnumerable<(bool? IsRead, string Text)> Options => [
                                                                    (null, L["ReadState.FromAniList"]),
                                                                    (true, L["ReadState.Read"]),
                                                                    (false, L["ReadState.Unread"])
                                                                ];

    #endregion // Properties
}