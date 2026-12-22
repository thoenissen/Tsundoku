namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Limits of the values of an edition, shared by the validation and the database
/// </summary>
public static class EditionLimits
{
    #region Constants

    /// <summary>
    /// Maximum length of the name
    /// </summary>
    public const int NameLength = 200;

    /// <summary>
    /// Maximum length of the publisher
    /// </summary>
    public const int PublisherLength = 200;

    #endregion // Constants
}