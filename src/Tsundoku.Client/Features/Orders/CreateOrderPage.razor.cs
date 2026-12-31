using System.Globalization;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Creates an order with volumes of any series
/// </summary>
/// <remarks>
/// The volumes selected on the page of a series are passed as <see cref="OrderSelection"/>.
/// </remarks>
public partial class CreateOrderPage
{
    #region Fields

    /// <summary>
    /// Whether the errors of the entered values are shown
    /// </summary>
    private bool _isValidated;

    /// <summary>
    /// Reason why the order could not be created
    /// </summary>
    private CreateOrderProblem _problem;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Provides the date of the order
    /// </summary>
    [Inject]
    public required CollectionCalendar Calendar { get; set; }

    /// <summary>
    /// Entered order, which is created on the first access after the collection was loaded, or <see langword="null"/> before
    /// </summary>
    /// <remarks>
    /// The volumes and the time zone are unknown before the load, so a draft created earlier would lose the selected volumes and could
    /// have the wrong date.
    /// </remarks>
    private OrderDraft? Draft
    {
        get
        {
            if (field == null && Store.IsLoaded)
            {
                field = OrderDraft.Create(Store, OrderSelection.Read(Navigation.HistoryEntryState), Calendar.Today, CultureInfo.CurrentCulture);
            }

            return field;
        }
    }

    /// <summary>
    /// Shops of the existing orders, starting with the one used last
    /// </summary>
    private IReadOnlyList<string> Shops => Store.GetOrders()
                                                .OrderByDescending(order => order.OrderDate)
                                                .ThenByDescending(order => order.Id)
                                                .Select(order => order.Shop)
                                                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                                                .ToList();

    /// <summary>
    /// Text describing why the order could not be created, or <see langword="null"/> if there is nothing to describe
    /// </summary>
    /// <remarks>
    /// The problem comes first, so that a volume that becomes unavailable does not hide the button that repeats an unanswered order.
    /// </remarks>
    private string? ProblemText => _problem switch
                                   {
                                       CreateOrderProblem.NotCreated => L["CreateOrder.NotCreated"].Value,
                                       CreateOrderProblem.Unconfirmed => L["SeriesDetail.Unconfirmed"].Value,
                                       _ => _isValidated && Draft?.IsValid(Store) == false
                                                ? L["CreateOrder.InputInvalid"].Value
                                                : null
                                   };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Adds a volume, or removes it if it is already part of the order
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    /// <remarks>
    /// The lock is not regarded, so that several volumes can be picked in a row.
    /// </remarks>
    private void ToggleVolume(Guid volumeId)
    {
        if (CanSubmit && Draft is { } draft && draft.Remove(volumeId) == false)
        {
            draft.Add(Store, volumeId, Calendar.Today, CultureInfo.CurrentCulture);
        }
    }

    /// <summary>
    /// Removes a volume
    /// </summary>
    /// <param name="volumeId">Identifier of the volume</param>
    private void RemoveItem(Guid volumeId)
    {
        // The second tap of a double tap can arrive before the button of the next item, which has moved up, is rendered as disabled.
        if (CanSubmit && IsLocked == false)
        {
            Draft?.Remove(volumeId);
        }
    }

    /// <summary>
    /// Checks the entered values and creates the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task CreateAsync()
    {
        if (CanSubmit == false || IsLocked || Draft is not { } draft)
        {
            return;
        }

        if (draft.IsValid(Store) == false)
        {
            _isValidated = true;
            _problem = CreateOrderProblem.None;

            return;
        }

        // Nothing that is part of the controls may change before this call. It would look like replaced controls, so the order would not be sent.
        await SubmitAsync([OrderCommands.Create(draft.Input, draft.Items, TimeProvider.GetUtcNow())]);
    }

    /// <summary>
    /// Opens the created order, so that going back does not return to the completed form
    /// </summary>
    /// <param name="orderId">Identifier of the order</param>
    private void OpenOrder(Guid orderId)
    {
        Navigation.NavigateTo($"orders/{orderId}",
                              new NavigationOptions
                              {
                                  ReplaceHistoryEntry = true
                              });
    }

    #endregion // Methods

    #region CollectionPage

    /// <inheritdoc/>
    /// <remarks>
    /// The items are part of it, because adding, removing or marking one moves the buttons below it, as do the errors of the first
    /// invalid submission. The errors that follow are not, so that an order can be created right after the last correction.
    /// </remarks>
    protected override object GetControls()
    {
        var items = string.Join(';', (Draft?.Items ?? []).Select(item => $"{item.Volume.Id}:{item.IsAvailable(Store)}"));

        return (Store.IsLoaded, Store.HasLoadFailed, _problem, _isValidated, items);
    }

    /// <inheritdoc/>
    protected override void ShowOutcome(SubmissionOutcome outcome, IReadOnlyList<SyncCommand> commands, IReadOnlyList<SyncCommandResult> results)
    {
        switch (outcome)
        {
            case SubmissionOutcome.Invalid:
                {
                    _problem = CreateOrderProblem.NotCreated;
                }
                break;

            case SubmissionOutcome.Unanswered:
                {
                    // The order is only part of the collection if the server has stored it before the answer was lost.
                    if (Store.FindOrder(commands[0].EntityId) is { } order)
                    {
                        OpenOrder(order.Id);
                    }
                    else
                    {
                        _problem = CreateOrderProblem.Unconfirmed;
                    }
                }
                break;

            case SubmissionOutcome.Answered:
                {
                    if (results.Any(result => result.Status == SyncCommandStatus.Rejected))
                    {
                        _problem = CreateOrderProblem.NotCreated;
                    }
                    else
                    {
                        OpenOrder(commands[0].EntityId);
                    }
                }
                break;

            default:
                {
                    _problem = CreateOrderProblem.None;
                }
                break;
        }
    }

    #endregion // CollectionPage
}