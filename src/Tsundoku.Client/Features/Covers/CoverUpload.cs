namespace Tsundoku.Client.Features.Covers;

/// <summary>
/// Image that is ready to be uploaded as cover
/// </summary>
public sealed class CoverUpload
{
    #region Properties

    /// <summary>
    /// Identifier (UUID v7) under which the server stores the image
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Content type of the image
    /// </summary>
    public required string ContentType { get; init; }

    /// <summary>
    /// Image
    /// </summary>
    public required byte[] Data { get; init; }

    #endregion // Properties
}