using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Account;

/// <summary>
/// User as shown to all other users
/// </summary>
/// <remarks>
/// Every client receives all users, so the type only carries what the pages show about them and nothing else of the account.
/// </remarks>
public sealed record UserDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Name displayed in the application
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// Identifier of the image with the avatar, or <see langword="null"/> if there is none
    /// </summary>
    public Guid? AvatarImageId { get; init; }

    #endregion // Properties
}