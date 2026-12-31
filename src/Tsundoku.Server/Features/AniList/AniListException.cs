namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// AniList did not answer a request successfully
/// </summary>
public sealed class AniListException : Exception
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListException"/> class
    /// </summary>
    /// <param name="message">Description of the failure</param>
    /// <param name="innerException">Cause of the failure</param>
    public AniListException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Time to wait before the next request, or <see langword="null"/> if the failure was not caused by the rate limit
    /// </summary>
    public TimeSpan? RetryAfter { get; init; }

    /// <summary>
    /// Whether AniList did not accept the access token, so only linking the account again helps
    /// </summary>
    public bool IsTokenInvalid { get; init; }

    #endregion // Properties
}