namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Volume proposed within an edition
/// </summary>
public sealed record VolumeProposal
{
    #region Properties

    /// <summary>
    /// Identifier of the proposed volume, or <see langword="null"/> if none is proposed or a new one should be created
    /// </summary>
    public Guid? VolumeId { get; init; }

    /// <summary>
    /// Whether the edition does not contain the volume yet, so a new one is proposed
    /// </summary>
    public bool IsNewVolume { get; init; }

    /// <summary>
    /// Whether a volume with the number has another ISBN
    /// </summary>
    public bool HasOtherIsbn { get; init; }

    #endregion // Properties
}