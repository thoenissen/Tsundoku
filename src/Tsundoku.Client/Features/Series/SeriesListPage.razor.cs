using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Overview of the shared collection with a search and filters, which only work on the data already loaded
/// </summary>
public partial class SeriesListPage : IDisposable
{
    #region Fields

    /// <summary>
    /// Entries of all series, regardless of the filter
    /// </summary>
    private IReadOnlyList<SeriesOverviewEntry> _entries = [];

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection shown by the page
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Search and filters, which outlive the page
    /// </summary>
    [Inject]
    public required SeriesFilter Filter { get; set; }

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
    /// Shows the changed collection
    /// </summary>
    private void OnStoreChanged()
    {
        InvokeAsync(() =>
                    {
                        _entries = SeriesOverview.Create(Store);

                        StateHasChanged();
                    });
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _entries = SeriesOverview.Create(Store);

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