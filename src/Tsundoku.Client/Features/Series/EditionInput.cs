using System.Globalization;

using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Values entered to create an edition with its volumes or to edit one
/// </summary>
public sealed class EditionInput
{
    #region Constants

    /// <summary>
    /// Maximum number of volumes created at once, which protects against typing errors
    /// </summary>
    public const int MaxVolumeCount = 500;

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Name of the edition
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Language of the edition
    /// </summary>
    public EditionLanguage Language { get; set; }

    /// <summary>
    /// Publisher of the edition, or blank if it is unknown
    /// </summary>
    public string? Publisher { get; set; }

    /// <summary>
    /// Whether the edition is a special edition
    /// </summary>
    public bool IsSpecialEdition { get; set; }

    /// <summary>
    /// Entered number of volumes, or blank to create none
    /// </summary>
    /// <remarks>
    /// The text is kept as entered, so that a text that is no number is reported instead of replaced by the previous number.
    /// </remarks>
    public string? VolumeCount { get; set; }

    /// <summary>
    /// Whether <see cref="Name"/> is present and not too long
    /// </summary>
    public bool IsNameValid => string.IsNullOrWhiteSpace(Name) == false && Name.Trim().Length <= EditionLimits.NameLength;

    /// <summary>
    /// Whether <see cref="Publisher"/> is not too long
    /// </summary>
    public bool IsPublisherValid => (Publisher?.Trim().Length ?? 0) <= EditionLimits.PublisherLength;

    /// <summary>
    /// Whether <see cref="VolumeCount"/> is blank or an allowed number
    /// </summary>
    public bool IsVolumeCountValid => ParseVolumeCount() != null;

    /// <summary>
    /// Whether all values are valid
    /// </summary>
    public bool IsValid => IsNameValid && IsPublisherValid && IsVolumeCountValid;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the input for a new edition, which is assumed to be in the language of the user interface
    /// </summary>
    /// <param name="culture">Culture of the user interface</param>
    /// <returns>The input</returns>
    public static EditionInput FromCulture(string culture)
    {
        return new EditionInput
               {
                   Language = culture == SupportedCultures.German
                                  ? EditionLanguage.De
                                  : EditionLanguage.En
               };
    }

    /// <summary>
    /// Creates the input for editing an edition
    /// </summary>
    /// <param name="edition">Edition</param>
    /// <returns>The input with the values of the edition</returns>
    public static EditionInput FromEdition(EditionDto edition)
    {
        return new EditionInput
               {
                   Name = edition.Name,
                   Language = edition.Language,
                   Publisher = edition.Publisher,
                   IsSpecialEdition = edition.IsSpecialEdition
               };
    }

    /// <summary>
    /// Converts <see cref="VolumeCount"/> to a number
    /// </summary>
    /// <returns>The number of volumes to create, or <see langword="null"/> if the text is no allowed number</returns>
    public int? ParseVolumeCount()
    {
        if (string.IsNullOrWhiteSpace(VolumeCount))
        {
            return 0;
        }

        return int.TryParse(VolumeCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count)
               && count is >= 0 and <= MaxVolumeCount
                   ? count
                   : null;
    }

    #endregion // Methods
}