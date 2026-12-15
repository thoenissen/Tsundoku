using Tsundoku.Shared.Features.Account;

namespace Tsundoku.Client.Features.Account;

/// <summary>
/// Result of loading the signed-in user
/// </summary>
public sealed class CurrentUserResult
{
    #region Properties

    /// <summary>
    /// Outcome of loading the user
    /// </summary>
    public required CurrentUserStatus Status { get; init; }

    /// <summary>
    /// Signed-in user if <see cref="Status"/> is <see cref="CurrentUserStatus.Authenticated"/>
    /// </summary>
    public CurrentUserResponse? User { get; init; }

    #endregion // Properties
}