using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Deletes a series with its editions and volumes
/// </summary>
public sealed record DeleteSeriesCommand : SyncCommand;