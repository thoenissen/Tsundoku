namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Limits of the values of an order, shared by the validation and the database
/// </summary>
/// <remarks>
/// The price of an order item is the price of a volume and has the limits of <see cref="Volumes.VolumeLimits"/>.
/// </remarks>
public static class OrderLimits
{
    #region Constants

    /// <summary>
    /// Maximum length of the name of the shop
    /// </summary>
    public const int ShopLength = 200;

    /// <summary>
    /// Maximum length of the address
    /// </summary>
    public const int UrlLength = 2048;

    /// <summary>
    /// Maximum length of the order number
    /// </summary>
    public const int OrderNumberLength = 100;

    #endregion // Constants
}