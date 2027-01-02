using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Dashboard;

/// <summary>
/// Start page showing what needs attention, computed from the data already loaded
/// </summary>
public partial class DashboardPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Ordered volumes that are released this week
    /// </summary>
    private IReadOnlyList<VolumeDto> _releases = [];

    /// <summary>
    /// Open order items whose expected delivery date has passed, with their order and their volume
    /// </summary>
    private IReadOnlyList<(OrderItemDto Item, OrderDto Order, VolumeDto Volume)> _overdueDeliveries = [];

    /// <summary>
    /// Scanned ISBNs that still have to be assigned or dismissed
    /// </summary>
    private IReadOnlyList<UnresolvedScanOverviewEntry> _unresolvedScans = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection containing the volumes and orders
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Local state of the unresolved scans
    /// </summary>
    [Inject]
    public required UnresolvedScanTracker Tracker { get; set; }

    /// <summary>
    /// Provides the time zone of the device
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Provides the current date of the collection
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Loads the application again
    /// </summary>
    [Inject]
    public required NavigationManager Navigation { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Loads the application again, which repeats the failed load of the collection
    /// </summary>
    private void Reload()
    {
        Navigation.Refresh(true);
    }

    /// <summary>
    /// Selects the entries of all sections
    /// </summary>
    private void UpdateSections()
    {
        var today = Calendar.Today;

        _releases = DashboardOverview.GetReleases(Store, today);
        _overdueDeliveries = DashboardOverview.GetOverdueDeliveries(Store, today);
        _unresolvedScans = UnresolvedScanOverview.Create(Store, Tracker);
    }

    /// <summary>
    /// Shows the changed collection or the changed state of the unresolved scans
    /// </summary>
    private void OnChanged()
    {
        InvokeAsync(() =>
                    {
                        UpdateSections();

                        StateHasChanged();
                    });
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        UpdateSections();

        Store.Changed += OnChanged;
        Tracker.Changed += OnChanged;
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnChanged;
        Tracker.Changed -= OnChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}