namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Status of a volume in the shared collection
/// </summary>
public enum VolumeStatus
{
    /// <summary>
    /// The volume is known, but neither wanted, ordered nor owned
    /// </summary>
    NotOwned,

    /// <summary>
    /// The volume is wanted
    /// </summary>
    Wishlist,

    /// <summary>
    /// The volume is ordered, but not delivered yet
    /// </summary>
    Ordered,

    /// <summary>
    /// The volume is part of the collection
    /// </summary>
    Received
}