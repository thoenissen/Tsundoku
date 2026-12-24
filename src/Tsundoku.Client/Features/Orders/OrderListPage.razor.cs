using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// List of all orders with a filter, which only works on the data already loaded
/// </summary>
public partial class OrderListPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Entries of all orders, regardless of the filter
    /// </summary>
    private IReadOnlyList<OrderOverviewEntry> _entries = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection containing the orders
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Filter, which outlives the page
    /// </summary>
    [Inject]
    public required OrderFilter Filter { get; set; }

    /// <summary>
    /// Loads the application again
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the total price of an order
    /// </summary>
    /// <param name="entry">Entry of the order</param>
    /// <returns>The formatted price, which is marked if the price of an item is missing</returns>
    private string GetTotal(OrderOverviewEntry entry)
    {
        var price = ValueText.FormatPrice(entry.TotalPrice);

        return entry.HasMissingPrice
                   ? L["Orders.IncompleteTotal", price]
                   : price;
    }

    /// <summary>
    /// Loads the application again, which repeats the failed load of the collection
    /// </summary>
    private void Reload()
    {
        Navigation.Refresh(true);
    }

    /// <summary>
    /// Shows the changed collection
    /// </summary>
    private void OnStoreChanged()
    {
        InvokeAsync(() =>
                    {
                        _entries = OrderOverview.Create(Store);

                        StateHasChanged();
                    });
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _entries = OrderOverview.Create(Store);

        Store.Changed += OnStoreChanged;
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnStoreChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}