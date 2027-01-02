using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Infrastructure.Controls;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Notice of the layout about changes that were not saved and that no page has shown, and about a device that cannot store the waiting changes
/// </summary>
public partial class OutboxNotice : IDisposable
{
    #region Fields

    /// <summary>
    /// Locks the button for a moment after the notice has appeared or changed, because it can appear under the finger
    /// </summary>
    private readonly ControlLock _controlLock = new();

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Collection with the refusals
    /// </summary>
    [Inject]
    public required CollectionStore Store { get; set; }

    /// <summary>
    /// Removes the refusals
    /// </summary>
    [Inject]
    public required CommandDispatcher Dispatcher { get; set; }

    /// <summary>
    /// Measures the lock
    /// </summary>
    [Inject]
    public required TimeProvider TimeProvider { get; set; }

    /// <summary>
    /// Whether the button is locked
    /// </summary>
    private bool IsLocked => _controlLock.IsLocked(GetControls());

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the state that decides where the button is shown
    /// </summary>
    /// <returns>The state, which can be compared with another one</returns>
    private object GetControls()
    {
        return (Store.IsOutboxStored, string.Join(',', Store.Refusals.Select(refusal => refusal.CommandId)));
    }

    /// <summary>
    /// Gets the texts of refusals, each of them only once: several changes of the same entry are often refused for the same reason
    /// </summary>
    /// <param name="refusals">Refusals</param>
    /// <returns>The name and the address of the entry and the reason</returns>
    private IEnumerable<(string Title, string? Href, string Reason)> GetEntries(IReadOnlyList<OutboxRefusal> refusals)
    {
        return refusals.Select(refusal =>
                               {
                                   var (title, href) = OutboxText.GetSubject(refusal, Store, L);

                                   return (title, href, OutboxText.GetReason(refusal.Reason, L));
                               })
                       .Distinct();
    }

    /// <summary>
    /// Removes the shown refusals unless the button is locked
    /// </summary>
    /// <param name="refusals">Refusals that were rendered; one that has arrived since then stays</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task DismissAsync(IReadOnlyList<OutboxRefusal> refusals)
    {
        // A tap can arrive before the button is rendered as disabled.
        if (IsLocked == false)
        {
            await Dispatcher.DismissRefusalsAsync(refusals);
        }
    }

    /// <summary>
    /// Renders the notice after the refusals may have changed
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

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (await _controlLock.StartAsync(GetControls(), TimeProvider))
        {
            StateHasChanged();
        }
    }

    #endregion // ComponentBase

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        Store.Changed -= OnCollectionChanged;

        _controlLock.Dispose();

        GC.SuppressFinalize(this);
    }

    #endregion // IDisposable
}