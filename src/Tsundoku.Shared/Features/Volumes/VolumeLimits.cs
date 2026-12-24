namespace Tsundoku.Shared.Features.Volumes;

/// <summary>
/// Limits of the values of a volume, shared by the validation and the database
/// </summary>
public static class VolumeLimits
{
    #region Constants

    /// <summary>
    /// Maximum length of the label
    /// </summary>
    public const int LabelLength = 200;

    /// <summary>
    /// Number of digits of an ISBN-13
    /// </summary>
    public const int IsbnLength = 13;

    /// <summary>
    /// Maximum number of digits of the list price and of the price of an order item, including the decimals
    /// </summary>
    public const int ListPricePrecision = 10;

    /// <summary>
    /// Maximum number of decimals of the list price and of the price of an order item
    /// </summary>
    public const int ListPriceScale = 2;

    /// <summary>
    /// Highest list price and price of an order item allowed by <see cref="ListPricePrecision"/> and <see cref="ListPriceScale"/>
    /// </summary>
    public const decimal MaxListPrice = 99_999_999.99m;

    #endregion // Constants
}