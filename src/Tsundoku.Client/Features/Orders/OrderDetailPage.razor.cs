using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Shows an order with its items and changes them
/// </summary>
/// <remarks>
/// The components of the page only raise events. The page sends all commands, so that it never sends new ones while others are unanswered.
/// </remarks>
public partial class OrderDetailPage
{
    #region Fields

    /// <summary>
    /// Open form
    /// </summary>
    private OrderDetailEditor _editor;

    /// <summary>
    /// Identifier of the item the open form belongs to, or <see langword="null"/> if it belongs to the order or no form is open
    /// </summary>
    private Guid? _editorItemId;

    /// <summary>
    /// Volumes chosen in the form that adds them; empty while another form or none is open
    /// </summary>
    private OrderItemsDraft _itemsDraft = new();

    /// <summary>
    /// Whether the errors of the volumes to add are shown
    /// </summary>
    private bool _isValidated;

    /// <summary>
    /// Reason why the last change did not succeed
    /// </summary>
    private OrderDetailProblem _problem;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Identifier of the order
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    /// <summary>
    /// Provides the current date, which decides about the default of the expected delivery date
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Order, or <see langword="null"/> if it does not exist
    /// </summary>
    private OrderDto? Order => Store.FindOrder(Id);

    /// <summary>
    /// Items of the order in the order of their creation
    /// </summary>
    private IReadOnlyList<OrderItemDto> Items => Store.GetOrderItems(Id);

    /// <summary>
    /// Text describing why the last change did not succeed, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    /// <remarks>
    /// The problem comes first, so that a volume that becomes unavailable does not hide the button that repeats unanswered commands.
    /// </remarks>
    private string? ProblemText => _problem switch
                                   {
                                       OrderDetailProblem.NotSaved => L["SeriesDetail.NotSaved"].Value,
                                       OrderDetailProblem.ItemsNotAdded => L["OrderDetail.ItemsNotAdded"].Value,
                                       OrderDetailProblem.Unconfirmed => L["SeriesDetail.Unconfirmed"].Value,
                                       _ => _isValidated && _itemsDraft.IsValid(Store) == false
                                                ? L["CreateOrder.InputInvalid"].Value
                                                : null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Checks whether the delivery of an item is outstanding
    /// </summary>
    /// <param name="item">Item</param>
    /// <returns><see langword="true"/> if the item is neither cancelled nor delivered</returns>
    private static bool IsOpen(OrderItemDto item)
    {
        return OrderItemRules.IsOpen(item.IsCancelled, item.DeliveredAt);
    }

    /// <summary>
    /// Gets the values of the order with their names
    /// </summary>
    /// <param name="entry">Order with the values derived from its items</param>
    /// <returns>The names and values</returns>
    private IEnumerable<(string Label, string Value)> GetValues(OrderOverviewEntry entry)
    {
        var state = entry.IsCompleted
                        ? OrderState.Completed
                        : OrderState.Open;
        var delivered = L["Orders.Delivered", entry.DeliveredCount, entry.ItemCount].Value;

        return [
                   (L["OrderFields.OrderDate"], ValueText.FormatDate(entry.Order.OrderDate)),
                   (L["OrderFields.OrderNumber"], ValueText.GetTextOrPlaceholder(entry.Order.OrderNumber)),
                   (L["Orders.State"], L[$"OrderState.{state}"]),
                   (L["OrderFields.Total"], OrderText.FormatTotal(entry, L)),
                   (L["OrderFields.Items"], entry.CancelledCount > 0 ? $"{delivered}, {L["Orders.Cancelled", entry.CancelledCount]}" : delivered)
               ];
    }

    /// <summary>
    /// Gets the open form
    /// </summary>
    /// <returns>The form; the form of an item that no longer exists counts as closed, as does the confirmation if the item can no longer be cancelled</returns>
    private OrderDetailEditor GetOpenEditor()
    {
        if (_editorItemId == null)
        {
            return _editor;
        }

        var item = Items.FirstOrDefault(entry => entry.Id == _editorItemId);

        return item == null || (_editor == OrderDetailEditor.CancelItem && IsOpen(item) == false)
                   ? OrderDetailEditor.None
                   : _editor;
    }

    /// <summary>
    /// Gets the volumes the search does not offer, because they have an open item in this order
    /// </summary>
    /// <returns>The identifiers of the volumes, without the chosen ones: their items are already part of the collection while the request runs</returns>
    private IReadOnlySet<Guid> GetExcludedVolumeIds()
    {
        return Items.Where(IsOpen)
                    .Select(item => item.VolumeId)
                    .Except(_itemsDraft.Items.Select(item => item.Volume.Id))
                    .ToHashSet();
    }

    /// <summary>
    /// Opens a form; the volumes chosen before are discarded
    /// </summary>
    /// <param name="editor">Form</param>
    /// <param name="itemId">Identifier of the item the form belongs to, or <see langword="null"/> if it belongs to the order</param>
    private void OpenEditor(OrderDetailEditor editor, Guid? itemId)
    {
        _editor = editor;
        _editorItemId = itemId;
        _itemsDraft = new OrderItemsDraft();
        _isValidated = false;
        _problem = OrderDetailProblem.None;
    }

    /// <summary>
    /// Closes the open form
    /// </summary>
    private void CloseEditor()
    {
        OpenEditor(OrderDetailEditor.None, null);
    }

    /// <summary>
    /// Chooses a volume to be added, or removes it if it is already chosen
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <remarks>
    /// The lock is not regarded, so that several volumes can be picked in a row.
    /// </remarks>
    private void ToggleVolume(Guid volumeId)
    {
        if (CanSubmit && _itemsDraft.Remove(volumeId) == false)
        {
            _itemsDraft.Add(Store, volumeId, Calendar.Today, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// Removes a chosen volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    private void RemoveDraftItem(Guid volumeId)
    {
        // The second tap of a double tap can arrive before the button of the next volume, which has moved up, is rendered as disabled.
        if (CanSubmit && IsLocked == false)
        {
            _itemsDraft.Remove(volumeId);
        }
    }

    /// <summary>
    /// Checks the entered values and adds the chosen volumes to the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AddItemsAsync()
    {
        if (CanSubmit == false || IsLocked || Order is not { } order)
        {
            return;
        }

        if (_itemsDraft.IsValid(Store) == false)
        {
            _isValidated = true;
            _problem = OrderDetailProblem.None;

            return;
        }

        // Nothing that is part of the controls may change before this call. It would look like replaced controls, so the volumes would not be sent.
        await SubmitAsync(OrderCommands.AddItems(order, _itemsDraft.Items, TimeProvider.GetUtcNow()));
    }

    /// <summary>
    /// Opens the list of the orders if the order was deleted, also if the answer was lost but the collection already shows the deletion
    /// </summary>
    /// <param name="commands">Commands of the change</param>
    /// <returns><see langword="true"/> if the list was opened, so there is nothing more to show</returns>
    private bool LeaveAfterDeletion(IReadOnlyList<SyncCommand> commands)
    {
        if (Order != null
            || commands.OfType<DeleteOrderCommand>().Any() == false)
        {
            return false;
        }

        Navigation.NavigateTo("orders");

        return true;
    }

    /// <summary>
    /// Closes the open form and shows the answer of the server
    /// </summary>
    /// <param name="commands">Commands of the change</param>
    /// <param name="results">Results of the commands</param>
    private void ShowResults(IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        CloseEditor();

        if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
        {
            // Every volume is added on its own, so the others are part of the order.
            _problem = commands.OfType<AddOrderItemCommand>().Any()
                           ? OrderDetailProblem.ItemsNotAdded
                           : OrderDetailProblem.NotSaved;
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (StartVisit(Id))
        {
            CloseEditor();
        }
    }

    #endregion // ComponentBase

    #region CollectionPage

    /// <inheritdoc/>
    /// <remarks>
    /// The items are part of it, because an item that is added, removed, delivered or cancelled moves the buttons of the others.
    /// For the same reason, the volumes chosen to be added are part of it, and the errors of the first invalid submission. The errors that
    /// follow are not, so that the volumes can be added right after the last correction.
    /// </remarks>
    protected override object GetControls()
    {
        var items = string.Join(';', Items.Select(item => $"{item.Id}:{IsOpen(item)}"));
        var draftItems = string.Join(';', _itemsDraft.Items.Select(item => $"{item.Volume.Id}:{item.IsAvailable(Store)}"));

        return (Id, Store.IsLoaded, Store.HasLoadFailed, Order != null, Order?.Url != null, GetOpenEditor(), _editorItemId, _problem, items, _isValidated, draftItems);
    }

    /// <inheritdoc/>
    protected override void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        switch (outcome)
        {
            case SubmissionOutcome.Invalid:
                {
                    _problem = OrderDetailProblem.NotSaved;
                }
                break;

            case SubmissionOutcome.Unanswered:
                {
                    if (LeaveAfterDeletion(commands) == false)
                    {
                        _problem = OrderDetailProblem.Unconfirmed;
                    }
                }
                break;

            case SubmissionOutcome.Answered:
                {
                    if (LeaveAfterDeletion(commands) == false)
                    {
                        ShowResults(commands, results);
                    }
                }
                break;

            default:
                {
                    _problem = OrderDetailProblem.None;
                }
                break;
        }
    }

    #endregion // CollectionPage
}