using System.Globalization;

using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Values entered to edit a volume
/// </summary>
/// <remarks>
/// Numbers are kept as entered, so that a text that is no number is reported instead of replaced by the previous number.
/// </remarks>
public sealed class VolumeInput
{
    #region Properties

    /// <summary>
    /// Entered number
    /// </summary>
    public string? Number { get; set; }

    /// <summary>
    /// Entered label, or blank to display the number
    /// </summary>
    public string? Label { get; set; }

    /// <summary>
    /// Entered ISBN, which can contain hyphens and spaces, or blank if it is unknown
    /// </summary>
    public string? Isbn { get; set; }

    /// <summary>
    /// Release date, or <see langword="null"/> if it is unknown
    /// </summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>
    /// Entered list price, or blank if it is unknown
    /// </summary>
    public string? ListPrice { get; set; }

    /// <summary>
    /// Whether <see cref="Number"/> is a number of 0 or more
    /// </summary>
    public bool IsNumberValid => ParseNumber() != null;

    /// <summary>
    /// Whether <see cref="Label"/> is not too long
    /// </summary>
    public bool IsLabelValid => (ParseLabel()?.Length ?? 0) <= VolumeLimits.LabelLength;

    /// <summary>
    /// Whether <see cref="Isbn"/> is blank or a valid ISBN-13
    /// </summary>
    public bool IsIsbnValid => ParseIsbn() is not { } isbn || Isbn13.IsValid(isbn);

    /// <summary>
    /// Whether <see cref="ListPrice"/> is blank or an allowed amount
    /// </summary>
    public bool IsListPriceValid => string.IsNullOrWhiteSpace(ListPrice) || ParseListPrice() != null;

    /// <summary>
    /// Whether all values are valid
    /// </summary>
    public bool IsValid => IsNumberValid && IsLabelValid && IsIsbnValid && IsListPriceValid;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the input for editing a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="culture">Culture deciding about the decimal separator</param>
    /// <returns>The input with the values of the volume</returns>
    public static VolumeInput FromVolume(VolumeDto volume, CultureInfo culture)
    {
        return new VolumeInput
               {
                   Number = VolumeText.FormatNumber(volume.Number, culture),
                   Label = volume.Label,
                   Isbn = volume.Isbn,
                   ReleaseDate = volume.ReleaseDate,
                   ListPrice = volume.ListPrice?.ToString("0.00", culture)
               };
    }

    /// <summary>
    /// Converts <see cref="Number"/>
    /// </summary>
    /// <returns>The number, or <see langword="null"/> if the text is no number of 0 or more</returns>
    public decimal? ParseNumber()
    {
        return ParseDecimal(Number);
    }

    /// <summary>
    /// Gets the label to store
    /// </summary>
    /// <returns>The label without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    public string? ParseLabel()
    {
        return string.IsNullOrWhiteSpace(Label)
                   ? null
                   : Label.Trim();
    }

    /// <summary>
    /// Gets the ISBN to store
    /// </summary>
    /// <returns>The ISBN without whitespace and hyphens, or <see langword="null"/> if nothing else was entered</returns>
    public string? ParseIsbn()
    {
        // A copied ISBN can contain other characters than the hyphen of the keyboard, for example non-breaking hyphens.
        var characters = (Isbn ?? string.Empty).Where(character => char.IsWhiteSpace(character) == false
                                                                   && char.GetUnicodeCategory(character) != UnicodeCategory.DashPunctuation);
        var isbn = string.Concat(characters);

        return isbn.Length == 0
                   ? null
                   : isbn;
    }

    /// <summary>
    /// Converts <see cref="ListPrice"/>
    /// </summary>
    /// <returns>The amount, or <see langword="null"/> if the text is blank or no allowed amount</returns>
    /// <remarks>
    /// The entered decimals are counted, including zeros, so that a thousands separator is reported: <c>1.000</c> would otherwise be
    /// stored as 1.
    /// </remarks>
    public decimal? ParseListPrice()
    {
        return ParseDecimal(ListPrice) is { Scale: <= VolumeLimits.ListPriceScale } amount
               && amount <= VolumeLimits.MaxListPrice
                   ? amount
                   : null;
    }

    /// <summary>
    /// Converts a text to a number
    /// </summary>
    /// <param name="text">Text</param>
    /// <returns>The number, or <see langword="null"/> if the text is no number of 0 or more</returns>
    /// <remarks>
    /// Comma and point are decimal separators in every language, and group separators are not accepted. The rules of the German culture
    /// would silently read <c>2.5</c> as 25.
    /// </remarks>
    private static decimal? ParseDecimal(string? text)
    {
        return decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
                   ? number
                   : null;
    }

    #endregion // Methods
}