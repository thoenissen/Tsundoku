using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Order of one or more volumes, possibly of different series
/// </summary>
public sealed record OrderDto : SyncEntityDto
{
    #region Properties

    /// <summary>
    /// Name of the shop
    /// </summary>
    public required string Shop { get; init; }

    /// <summary>
    /// Date of the order
    /// </summary>
    public required DateOnly OrderDate { get; init; }

    /// <summary>
    /// Address of the order in the shop (<c>http</c> or <c>https</c>), or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Url { get; init; }

    /// <summary>
    /// Order number of the shop, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? OrderNumber { get; init; }

    #endregion // Properties
}