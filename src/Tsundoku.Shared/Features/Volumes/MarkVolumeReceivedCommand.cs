using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Marks a volume as received, with or without an order
/// </summary>
/// <remarks>
/// The effect is the same as setting the status to <see cref="VolumeStatus.Received"/> with <see cref="SetVolumeStatusCommand"/>.
/// </remarks>
public sealed record MarkVolumeReceivedCommand : SyncCommand;