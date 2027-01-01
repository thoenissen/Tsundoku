using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Scan;

/// <summary>
/// Deletes an unresolved scan without assigning its ISBN
/// </summary>
public sealed record DismissUnresolvedScanCommand : SyncCommand;