using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Details of an order with its items
/// </summary>
public partial class OrderDetailPage
{
    #region Properties

    /// <summary>
    /// Identifier of the order
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    #endregion // Properties
}