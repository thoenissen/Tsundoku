namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Creates a volume of an edition, which starts as <see cref="VolumeStatus.NotOwned"/>
/// </summary>
public sealed record CreateVolumeCommand : VolumeDataCommand
{
    #region Properties

    /// <summary>
    /// Identifier of the edition the volume belongs to, which cannot be changed later
    /// </summary>
    public required Guid EditionId { get; init; }

    #endregion // Properties
}