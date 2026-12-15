namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Settings of the metadata providers
/// </summary>
public sealed class MetadataOptions
{
    #region Constants

    /// <summary>
    /// Configuration section of the options
    /// </summary>
    public const string SectionName = "Metadata";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Optional API key of Google Books
    /// </summary>
    public string? GoogleBooksApiKey { get; set; }

    #endregion // Properties
}