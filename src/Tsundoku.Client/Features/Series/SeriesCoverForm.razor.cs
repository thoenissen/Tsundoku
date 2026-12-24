using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

using Tsundoku.Client.Infrastructure.Connectivity;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Offers the ways to change the cover of a series
/// </summary>
public partial class SeriesCoverForm : IDisposable
{
    #region Properties

    /// <summary>
    /// Knows whether the device is online, which the cover from AniList needs
    /// </summary>
    [Inject]
    public required ConnectivityService Connectivity { get; set; }

    /// <summary>
    /// Whether the series has a cover, which can be replaced and removed
    /// </summary>
    [Parameter]
    public bool HasCover { get; set; }

    /// <summary>
    /// Whether commands are locked for a moment, so that a double tap does not trigger a button that has just appeared
    /// </summary>
    [Parameter]
    public bool IsLocked { get; set; }

    /// <summary>
    /// Raised when the user has chosen a file or cancelled the file chooser
    /// </summary>
    [Parameter]
    public EventCallback<InputFileChangeEventArgs> OnFileChosen { get; set; }

    /// <summary>
    /// Raised when the user takes the cover from AniList
    /// </summary>
    [Parameter]
    public EventCallback OnAniListSelected { get; set; }

    /// <summary>
    /// Raised when the user removes the cover
    /// </summary>
    [Parameter]
    public EventCallback OnRemoved { get; set; }

    /// <summary>
    /// Raised when the user closes the form without a change
    /// </summary>
    [Parameter]
    public EventCallback OnCancelled { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Renders the form after the connection was lost or has returned
    /// </summary>
    private void OnConnectivityChanged()
    {
        InvokeAsync(StateHasChanged);
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        Connectivity.Changed += OnConnectivityChanged;
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Connectivity.Changed -= OnConnectivityChanged;

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}