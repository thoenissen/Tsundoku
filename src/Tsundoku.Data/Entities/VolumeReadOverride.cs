namespace Tsundoku.Data.Entities;

/// <summary>
/// Read state of a volume a user has set manually, which takes precedence over the <see cref="ReadingProgress"/>
/// </summary>
public class VolumeReadOverride : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the <see cref="AppUser"/>
    /// </summary>
    public required Guid UserId { get; set; }

    /// <summary>
    /// Identifier of the <see cref="Volume"/>
    /// </summary>
    public required Guid VolumeId { get; set; }

    /// <summary>
    /// Whether the user has read the volume
    /// </summary>
    public required bool IsRead { get; set; }

    #endregion // Properties
}