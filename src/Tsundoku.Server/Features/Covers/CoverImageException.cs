namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// An image cannot be used as cover
/// </summary>
public sealed class CoverImageException : Exception
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverImageException"/> class
    /// </summary>
    /// <param name="error">Reason</param>
    /// <param name="message">Description of the failure</param>
    /// <param name="innerException">Cause of the failure</param>
    public CoverImageException(CoverImageError error, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Reason why the image cannot be used
    /// </summary>
    public CoverImageError Error { get; }

    #endregion // Properties
}