namespace Tsundoku.Data.Entities;

/// <summary>
/// Order of one or more volumes, possibly of different series
/// </summary>
public class Order : EntityBase
{
    #region Properties

    /// <summary>
    /// Name of the shop
    /// </summary>
    public required string Shop { get; set; }

    /// <summary>
    /// Date of the order
    /// </summary>
    public required DateOnly OrderDate { get; set; }

    /// <summary>
    /// Address of the order in the shop (<c>http</c> or <c>https</c>), or <see langword="null"/> if it is unknown
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    /// Order number of the shop, or <see langword="null"/> if it is unknown
    /// </summary>
    public string? OrderNumber { get; set; }

    #endregion // Properties
}