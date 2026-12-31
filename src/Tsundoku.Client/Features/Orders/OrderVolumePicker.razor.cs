using System.Collections.Frozen;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Searches the volumes of all series that can be ordered and lets the user select them
/// </summary>
/// <remarks>
/// The list of the editions is kept, so that a key press only filters it. It has to be rendered after the collection was loaded.
/// </remarks>
public partial class OrderVolumePicker : IDisposable
{
    #region Constants

    /// <summary>
    /// Maximum number of editions shown for a search, because a single letter could otherwise show the whole collection
    /// </summary>
    private const int MaxEditionCount = 10;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Editions with volumes that can be ordered, regardless of the search
    /// </summary>
    private IReadOnlyList<OrderableEdition> _editions = [];

    /// <summary>
    /// Entered search
    /// </summary>
    private string? _search;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Identifiers of the selected volumes
    /// </summary>
    [Parameter]
    [EditorRequired]
    public required IReadOnlySet<Guid> SelectedVolumeIds { get; set; }

    /// <summary>
    /// Identifiers of volumes that are not offered, although they can be ordered
    /// </summary>
    [Parameter]
    public IReadOnlySet<Guid> ExcludedVolumeIds { get; set; } = FrozenSet<Guid>.Empty;

    /// <summary>
    /// Raised with the identifier of a volume when the user selects or deselects it
    /// </summary>
    [Parameter]
    public EventCallback<Guid> OnVolumeToggled { get; set; }

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Finds the editions matching the search
    /// </summary>
    /// <returns>The editions with at least one offered volume, at most one more than are shown</returns>
    private IReadOnlyList<OrderableEdition> FindMatches()
    {
        return _editions.Where(entry => TitleSearch.Matches(_search, entry.Series.TitleRomaji, entry.Series.TitleEnglish, entry.Series.TitleNative, entry.Edition.Name))
                        .Select(entry => entry with
                                               {
                                                   Volumes = entry.Volumes.Where(volume => ExcludedVolumeIds.Contains(volume.Id) == false).ToList()
                                               })
                        .Where(entry => entry.Volumes.Count > 0)
                        .Take(MaxEditionCount + 1)
                        .ToList();
    }

    /// <summary>
    /// Shows the changed collection
    /// </summary>
    private void OnStoreChanged()
    {
        InvokeAsync(() =>
                    {
                        _editions = OrderableEditions.Create(Store);

                        StateHasChanged();
                    });
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _editions = OrderableEditions.Create(Store);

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