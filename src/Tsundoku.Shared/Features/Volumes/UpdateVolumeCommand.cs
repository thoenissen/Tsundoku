namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Replaces all editable values of a volume except its status
/// </summary>
public sealed record UpdateVolumeCommand : VolumeDataCommand;