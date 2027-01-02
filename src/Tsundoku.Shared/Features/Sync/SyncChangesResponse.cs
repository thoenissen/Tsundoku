using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Shared.Features.Sync;

/// <summary>
/// Entities changed since a cursor, including deleted ones, and the configured time zone
/// </summary>
public sealed record SyncChangesResponse
{
    #region Properties

    /// <summary>
    /// Changed series
    /// </summary>
    public required IReadOnlyList<SeriesDto> Series { get; init; }

    /// <summary>
    /// Changed editions
    /// </summary>
    public required IReadOnlyList<EditionDto> Editions { get; init; }

    /// <summary>
    /// Changed volumes
    /// </summary>
    public required IReadOnlyList<VolumeDto> Volumes { get; init; }

    /// <summary>
    /// Changed orders
    /// </summary>
    public required IReadOnlyList<OrderDto> Orders { get; init; }

    /// <summary>
    /// Changed order items
    /// </summary>
    public required IReadOnlyList<OrderItemDto> OrderItems { get; init; }

    /// <summary>
    /// Changed reading progress of all users
    /// </summary>
    public required IReadOnlyList<ReadingProgressDto> ReadingProgress { get; init; }

    /// <summary>
    /// Changed manual read states of all users
    /// </summary>
    public required IReadOnlyList<VolumeReadOverrideDto> VolumeReadOverrides { get; init; }

    /// <summary>
    /// Changed unresolved scans of all users, including resolved ones
    /// </summary>
    public required IReadOnlyList<UnresolvedScanDto> UnresolvedScans { get; init; }

    /// <summary>
    /// Changed users
    /// </summary>
    public required IReadOnlyList<UserDto> Users { get; init; }

    /// <summary>
    /// Cursor of the next request, which then returns only later changes
    /// </summary>
    public required long Cursor { get; init; }

    /// <summary>
    /// Identifier of the database the cursor belongs to, which the next request returns to the server
    /// </summary>
    /// <remarks>
    /// It differs after a backup was restored, so that the server notices a cursor of the time before.
    /// </remarks>
    public required string DatabaseId { get; init; }

    /// <summary>
    /// Whether the response contains the whole collection, which then replaces the one of the client
    /// </summary>
    public required bool IsComplete { get; init; }

    /// <summary>
    /// IANA identifier of the configured time zone, which decides about the current date of the collection
    /// </summary>
    /// <remarks>
    /// It is the only setting returned to clients. Every response contains it, because a changed setting does not move the cursor.
    /// </remarks>
    public required string TimeZone { get; init; }

    #endregion // Properties
}