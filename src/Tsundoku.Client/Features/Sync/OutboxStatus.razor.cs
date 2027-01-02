using Microsoft.AspNetCore.Components;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Shows how many changes the server has not answered yet, and nothing if there are none
/// </summary>
/// <remarks>
/// The style sheet delays the first appearance, so that it does not flicker with every change made online.
/// </remarks>
public partial class OutboxStatus : IDisposable
{
    #region Properties

    /// <summary>
    /// Collection with the waiting changes
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Renders the number after it may have changed
    /// </summary>
    private void OnCollectionChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Store.Changed += OnCollectionChanged;
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnCollectionChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}