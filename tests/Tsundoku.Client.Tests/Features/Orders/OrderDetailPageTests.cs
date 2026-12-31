using System.Globalization;

using AngleSharp.Dom;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the page showing and changing an order
/// </summary>
public sealed class OrderDetailPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Text shown if the server did not answer
    /// </summary>
    private const string UnconfirmedText = "It is not certain that everything was saved. Try again; nothing will be applied twice.";

    /// <summary>
    /// Text shown if a change was refused
    /// </summary>
    private const string NotSavedText = "The change could not be saved.";

    /// <summary>
    /// Text shown if the volumes to add are missing or invalid
    /// </summary>
    private const string InputInvalidText = "Check the marked entries.";

    /// <summary>
    /// Text shown if the server refused at least one of the added volumes
    /// </summary>
    private const string ItemsNotAddedText = "Not every volume could be added. Check the items of the order.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time for which commands are locked after the controls have been replaced
    /// </summary>
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Provides the time, which only passes when a test advances it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Server storing the collection
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Edition of the volumes
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Order shown by the page
    /// </summary>
    private readonly OrderDto _order = SyncTestData.CreateOrder() with
                                                                  {
                                                                      Version = 4
                                                                  };

    /// <summary>
    /// Ordered volume of the first item
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// First item of the order
    /// </summary>
    private readonly OrderItemDto _item;

    /// <summary>
    /// Second item of the order
    /// </summary>
    private readonly OrderItemDto _otherItem;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OrderDetailPageTests"/> class
    /// </summary>
    public OrderDetailPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        var series = SyncTestData.CreateSeries();

        _edition = SyncTestData.CreateEdition(series);
        _volume = CreateOrderedVolume(1);
        _item = CreateItem(_volume, 1) with
                                       {
                                           Version = 7
                                       };

        var otherVolume = CreateOrderedVolume(2);

        _otherItem = CreateItem(otherVolume, 2);

        _collection = new CollectionServerStub(Server);
        _collection.Store(series, _edition, _volume, otherVolume, _order, _item, _otherItem);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The page shows all values of the order and its items, which link to their volumes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageShowsOrder()
    {
        var coverId = Guid.CreateVersion7();

        _collection.Store(_order with
                                 {
                                     Url = "https://example.com/orders/1",
                                     OrderNumber = "A-1"
                                 },
                          _volume with
                                  {
                                      CoverImageId = coverId
                                  },
                          _item with
                                {
                                    Price = 7.5m,
                                    ExpectedDeliveryDate = new DateOnly(2026, 12, 15)
                                },
                          _otherItem with
                                     {
                                         Price = 5,
                                         DeliveredAt = DateTimeOffset.UnixEpoch
                                     });

        var cut = await RenderPageAsync();
        var item = FindItem(cut, _item);
        var link = item.QuerySelector("a");
        var shopLink = cut.Find(".order-shop-link a");

        Assert.Equal("Shop", cut.Find("h1").TextContent);
        Assert.Equal([ValueText.FormatDate(_order.OrderDate), "A-1", "Open", FormatPrice(12.5m), "1 of 2 delivered"], GetValues(cut));
        Assert.Equal(("https://example.com/orders/1", "_blank", "noopener noreferrer"), (shopLink.GetAttribute("href"), shopLink.GetAttribute("target"), shopLink.GetAttribute("rel")));
        Assert.Equal(($"volumes/{_volume.Id}", "Series – Volume 1"), (link?.GetAttribute("href"), link?.TextContent));
        Assert.Equal("Edition", item.QuerySelector(".media-summary__detail")?.TextContent);
        Assert.Equal($"api/covers/{coverId}", item.QuerySelector("img")?.GetAttribute("src"));
        Assert.Equal([FormatPrice(7.5m), ValueText.FormatDate(new DateOnly(2026, 12, 15))], item.QuerySelectorAll("dd").Select(element => element.TextContent));
        Assert.Equal([$"order-item-{_item.Id}", $"order-item-{_otherItem.Id}"], cut.FindAll(".order-item").Select(element => element.Id));
    }

    /// <summary>
    /// Missing values are marked, and there is no link without an address
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingValuesAreMarked()
    {
        var cut = await RenderPageAsync();
        var item = FindItem(cut, _item);

        Assert.Equal([ValueText.FormatDate(_order.OrderDate), "–", "Open", "– (prices missing)", "0 of 2 delivered"], GetValues(cut));
        Assert.Equal(["–", "–"], item.QuerySelectorAll("dd").Select(element => element.TextContent));
        Assert.Null(item.QuerySelector("img"));
        Assert.Empty(cut.FindAll(".order-shop-link"));
    }

    /// <summary>
    /// An item whose volume does not exist is still shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingVolumeIsTolerated()
    {
        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });

        var cut = await RenderPageAsync();

        Assert.Equal("–", FindItem(cut, _item).QuerySelector(".media-summary__title")?.TextContent);
        Assert.Null(FindItem(cut, _item).QuerySelector("a"));
        Assert.Equal("Ordered", GetState(cut, _item));
    }

    /// <summary>
    /// An order without items is completed, and the missing items are reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderWithoutItemsIsCompleted()
    {
        _collection.Store(_item with
                                {
                                    IsDeleted = true
                                },
                          _otherItem with
                                     {
                                         IsDeleted = true
                                     });

        var cut = await RenderPageAsync();

        Assert.Equal(["Completed", FormatPrice(0), "0 of 0 delivered"], GetValues(cut).Skip(2));
        Assert.Contains("This order has no items.", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The page waits for the first pull and then shows the order without a new navigation
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageWaitsForCollection()
    {
        var cut = Render<OrderDetailPage>(parameters => parameters.Add(page => page.Id, _order.Id));

        Assert.Single(cut.FindComponents<LoadingIndicator>());
        Assert.Equal("Order", cut.Find("h1").TextContent);

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".order-item").Count));
        Assert.Empty(cut.FindComponents<LoadingIndicator>());
    }

    /// <summary>
    /// A failed load is reported with a button that reloads the application
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoadFailureOffersReload()
    {
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        var cut = Render<OrderDetailPage>(parameters => parameters.Add(page => page.Id, _order.Id));

        Assert.False(await Services.GetRequiredService<SyncService>().PullAsync());

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        ClickButton(cut, "Try again");

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    /// <summary>
    /// An order that does not exist is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnknownOrderIsReported()
    {
        await PullAsync();

        var cut = Render<OrderDetailPage>(parameters => parameters.Add(page => page.Id, Guid.CreateVersion7()));

        Assert.Equal("Order", cut.Find("h1").TextContent);
        Assert.Contains("This order does not exist.", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("orders", cut.Find("a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("button"));
    }

    /// <summary>
    /// The state of an item is derived from the item, and from the volume only while the item is open
    /// </summary>
    /// <param name="isCancelled">Whether the item is cancelled</param>
    /// <param name="isDelivered">Whether the item is delivered</param>
    /// <param name="releaseDay">Day in December on which the volume is released; today is December 10</param>
    /// <param name="expected">Expected state</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, false, 10, "Ordered")]
    [InlineData(false, false, 11, "Pre-ordered")]
    [InlineData(false, true, 11, "Delivered")]
    [InlineData(true, false, 11, "Cancelled")]
    public async Task ItemShowsState(bool isCancelled, bool isDelivered, int releaseDay, string expected)
    {
        _collection.Store(_volume with
                                  {
                                      ReleaseDate = new DateOnly(2026, 12, releaseDay)
                                  },
                          _item with
                                {
                                    IsCancelled = isCancelled,
                                    DeliveredAt = isDelivered ? DateTimeOffset.UnixEpoch : null
                                });

        var cut = await RenderPageAsync();
        var isOpen = isCancelled == false && isDelivered == false;

        Assert.Equal(expected, GetState(cut, _item));
        Assert.Equal(isOpen ? ["Edit item", "Cancel item"] : ["Edit item"], FindItem(cut, _item).QuerySelectorAll("button").Select(button => button.TextContent));
    }

    /// <summary>
    /// Every state of an item has its own icon
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EveryStateHasOwnIcon()
    {
        var unreleased = CreateOrderedVolume(3) with
                                                {
                                                    ReleaseDate = new DateOnly(2027, 1, 1)
                                                };

        _collection.Store(unreleased,
                          CreateItem(unreleased, 3),
                          CreateItem(_volume, 4) with
                                                 {
                                                     IsCancelled = true
                                                 },
                          _otherItem with
                                     {
                                         DeliveredAt = DateTimeOffset.UnixEpoch
                                     });

        var cut = await RenderPageAsync();
        var icons = cut.FindAll(".order-item .volume-status svg").Select(icon => icon.InnerHtml).ToList();

        Assert.Equal(4, icons.Count);
        Assert.All(icons, icon => Assert.False(string.IsNullOrWhiteSpace(icon)));
        Assert.Equal(icons.Count, icons.Distinct().Count());
    }

    /// <summary>
    /// The form contains the values of the order and saves all of them with one command based on the version shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderIsEdited()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit order");

        Assert.Equal("Shop", cut.Find("#order-form-shop").GetAttribute("value"));
        Assert.Equal("2026-12-01", cut.Find("#order-form-order-date").GetAttribute("value"));

        // While the form is open, other changes would turn it into a conflict with the user's own change.
        Assert.Equal(["Cancel", "Save"], cut.FindAll("button").Select(button => button.TextContent));

        _collection.Store(_order with
                                 {
                                     Version = 9,
                                     Shop = "Other user"
                                 });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Other user", cut.Find("h1").TextContent));

        cut.Find("#order-form-shop").Change(" Changed ");
        cut.Find("#order-form-order-date").Change("2026-12-02");
        cut.Find("#order-form-url").Change("https://example.com/orders/2");
        cut.Find("#order-form-order-number").Change("A-2");

        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        var command = GetSentCommand<UpdateOrderCommand>();

        Assert.Equal((_order.Id, 4), (command.EntityId, command.BaseVersion));
        Assert.Equal(("Changed", new DateOnly(2026, 12, 2), "https://example.com/orders/2", "A-2"), (command.Shop, command.OrderDate, command.Url, command.OrderNumber));
        Assert.Empty(cut.FindAll("form"));
        Assert.Equal("Changed", cut.Find("h1").TextContent);
        AssertNoProblem(cut);
    }

    /// <summary>
    /// Invalid values of an order are reported at their field and not sent
    /// </summary>
    /// <param name="field">Name of the field</param>
    /// <param name="value">Entered value</param>
    /// <param name="repetitions">Number of times the value is repeated</param>
    /// <param name="expected">Expected message</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("shop", " ", 1, "Enter a shop with at most 200 characters.")]
    [InlineData("shop", "a", OrderLimits.ShopLength + 1, "Enter a shop with at most 200 characters.")]
    [InlineData("order-date", "", 1, "Enter the order date.")]
    [InlineData("url", "javascript:alert(1)", 1, "Enter an address that starts with http:// or https://.")]
    [InlineData("url", "example.com/orders/1", 1, "Enter an address that starts with http:// or https://.")]
    [InlineData("order-number", "1", OrderLimits.OrderNumberLength + 1, "Enter an order number with at most 100 characters.")]
    public async Task InvalidOrderIsNotSent(string field, string value, int repetitions, string expected)
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit order");
        await WaitForUnlockAsync(cut);

        cut.Find($"#order-form-{field}").Change(string.Concat(Enumerable.Repeat(value, repetitions)));

        Assert.Empty(cut.FindAll(".form__error"));

        await cut.Find("form").SubmitAsync();

        var error = Assert.Single(cut.FindAll(".form__error"));

        Assert.Equal(expected, error.TextContent);
        Assert.NotNull(error.ParentElement?.QuerySelector($"#order-form-{field}"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The price and the expected delivery date of an item can be changed with one command based on the version shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ItemIsEdited()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Edit item");

        Assert.NotNull(FindItem(cut, _item).QuerySelector("form"));
        Assert.Equal(["Cancel", "Save"], cut.FindAll("button").Select(button => button.TextContent));

        _collection.Store(_item with
                                {
                                    Version = 9,
                                    Price = 3
                                });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Contains(FormatPrice(3), FindItem(cut, _item).QuerySelectorAll("dd").Select(element => element.TextContent)));

        cut.Find("#order-item-form-price").Change("7,50");
        cut.Find("#order-item-form-expected-delivery-date").Change("2026-12-15");

        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        var command = GetSentCommand<UpdateOrderItemCommand>();

        Assert.Equal((_item.Id, 7, 7.5m, new DateOnly(2026, 12, 15)), (command.EntityId, command.BaseVersion, command.Price, command.ExpectedDeliveryDate));
        Assert.Empty(cut.FindAll("form"));
        Assert.Equal([FormatPrice(7.5m), ValueText.FormatDate(new DateOnly(2026, 12, 15))], FindItem(cut, _item).QuerySelectorAll("dd").Select(element => element.TextContent));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// An invalid price is reported and not sent, and closing the form changes nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidPriceIsNotSent()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Edit item");
        await WaitForUnlockAsync(cut);

        cut.Find("#order-item-form-price").Change("7.505");

        await cut.Find("form").SubmitAsync();

        Assert.Equal("Enter an amount with at most two decimals, for example 7.50.", cut.Find(".form__error").TextContent);

        ClickButton(cut, "Cancel");

        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// Cancelling an item after the confirmation puts its volume back on the wishlist
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelledItemPutsVolumeBackOnWishlist()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");

        Assert.StartsWith("Cancel \"Series – Volume 1\"? This cannot be undone.", FindItem(cut, _item).QuerySelector("p")?.TextContent, StringComparison.Ordinal);
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Cancel item").ClickAsync();

        var command = GetSentCommand<CancelOrderItemCommand>();

        Assert.Equal((_item.Id, 7), (command.EntityId, command.BaseVersion));
        Assert.Equal(VolumeStatus.Wishlist, Store.FindVolume(_volume.Id)?.Status);
        Assert.Equal("Cancelled", GetState(cut, _item));
        Assert.Equal("0 of 1 delivered, 1 cancelled", GetValues(cut)[^1]);
        AssertNoProblem(cut);
    }

    /// <summary>
    /// A volume with an open item in another order stays ordered, although the cancelled item is shown as cancelled
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelledItemKeepsVolumeOrderedElsewhere()
    {
        var otherOrder = SyncTestData.CreateOrder();

        _collection.Store(otherOrder, SyncTestData.CreateOrderItem(otherOrder.Id, _volume.Id));

        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Cancel item").ClickAsync();

        GetSentCommand<CancelOrderItemCommand>();
        Assert.Equal(VolumeStatus.Ordered, Store.FindVolume(_volume.Id)?.Status);
        Assert.Equal("Cancelled", GetState(cut, _item));
    }

    /// <summary>
    /// Keeping the item closes the confirmation without a change
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ItemCanBeKept()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");
        ClickButton(cut, "Keep item");

        Assert.Equal(2, cut.FindAll("button").Count(button => button.TextContent == "Cancel item"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The confirmation disappears if the item is delivered in the meantime, because it can no longer be cancelled
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConfirmationDisappearsAfterDelivery()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");

        _collection.Store(_item with
                                {
                                    DeliveredAt = DateTimeOffset.UnixEpoch
                                });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Delivered", GetState(cut, _item)));
        Assert.Equal(["Edit item"], FindItem(cut, _item).QuerySelectorAll("button").Select(button => button.TextContent));
        Assert.Equal(["Edit item", "Cancel item"], FindItem(cut, _otherItem).QuerySelectorAll("button").Select(button => button.TextContent));
    }

    /// <summary>
    /// The confirmation can appear under the finger that asked for the cancellation, so a double tap must not cancel the item
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotCancelItem()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");

        Assert.True(FindButton(cut, "Cancel item").HasAttribute("disabled"));

        await FindButton(cut, "Cancel item").ClickAsync();

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A change of another item can move the buttons, so commands are locked again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeOfOtherItemLocksCommands()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _otherItem, "Cancel item");
        await WaitForUnlockAsync(cut);

        _collection.Store(_item with
                                {
                                    DeliveredAt = DateTimeOffset.UnixEpoch
                                });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.True(FindButton(cut, "Cancel item").HasAttribute("disabled")));

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Cancel item").ClickAsync();

        Assert.Equal(_otherItem.Id, GetSentCommand<CancelOrderItemCommand>().EntityId);
    }

    /// <summary>
    /// The link to the shop moves the buttons below it when another user adds the address, so commands are locked again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddedShopLinkLocksCommands()
    {
        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");
        await WaitForUnlockAsync(cut);

        _collection.Store(_order with
                                 {
                                     Url = "https://example.com/orders/1"
                                 });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.True(FindButton(cut, "Cancel item").HasAttribute("disabled")));

        Assert.Single(cut.FindAll(".order-shop-link"));

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// A change rejected by the server is reported and undone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedChangeIsReported()
    {
        _collection.StubCommands(_ => SyncCommandError.OrderItemDelivered);

        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Cancel item").ClickAsync();

        AssertProblem(cut, NotSavedText);
        Assert.Equal("Ordered", GetState(cut, _item));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// An unanswered change blocks others until the same command has been sent again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredChangeIsRepeated()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickItemButton(cut, _item, "Cancel item");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Cancel item").ClickAsync();

        AssertProblem(cut, UnconfirmedText);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));

        _collection.StubCommands(_ => null);

        await FindButton(cut, "Try again").ClickAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal("Cancelled", GetState(cut, _item));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// Deleting the order after the confirmation removes it with its items and opens the list of the orders
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderIsDeletedAfterConfirmation()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete order");

        Assert.StartsWith($"Delete the order from \"Shop\" of {ValueText.FormatDate(_order.OrderDate)}? This cannot be undone.", cut.Find("fieldset .card > p").TextContent, StringComparison.Ordinal);
        Assert.Equal(["Cancel", "Delete order"], cut.FindAll("button").Select(button => button.TextContent));
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete order").ClickAsync();

        var command = GetSentCommand<DeleteOrderCommand>();

        Assert.Equal((_order.Id, 4), (command.EntityId, command.BaseVersion));
        AssertOrdersOpened();
        Assert.Equal(VolumeStatus.Wishlist, Store.FindVolume(_volume.Id)?.Status);
    }

    /// <summary>
    /// The confirmation can be closed without deleting the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionCanBeCancelled()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete order");
        ClickButton(cut, "Cancel");

        Assert.Equal(["Edit order", "Add volumes", "Delete order"], cut.FindAll("fieldset > .edition__actions button").Select(button => button.TextContent));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The order is hidden before the server has confirmed its deletion, which must not be reported as a missing order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningDeletionShowsLoadingIndicator()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        ClickButton(cut, "Delete order");
        await WaitForUnlockAsync(cut);

        var click = FindButton(cut, "Delete order").ClickAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindComponents<LoadingIndicator>()));
        Assert.DoesNotContain("This order does not exist.", cut.Markup, StringComparison.Ordinal);

        answer.SetResult(_collection.CreateResponse(_collection.SentCommands[^1], _ => null));

        await click;

        AssertOrdersOpened();
    }

    /// <summary>
    /// A deletion that was stored although its answer was lost opens the list of the orders as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOpensOrders()
    {
        _collection.LoseAnswers();

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete order");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete order").ClickAsync();

        GetSentCommand<DeleteOrderCommand>();
        AssertOrdersOpened();
    }

    /// <summary>
    /// A deletion that did not reach the server shows the order again and is repeated with the same command
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOfStoredOrderIsRepeated()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete order");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete order").ClickAsync();

        AssertProblem(cut, UnconfirmedText);
        Assert.Equal("Shop", cut.Find("h1").TextContent);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));

        _collection.StubCommands(_ => null);

        await FindButton(cut, "Try again").ClickAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        AssertOrdersOpened();
    }

    /// <summary>
    /// A rejected deletion is reported and undone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedDeletionIsReported()
    {
        _collection.StubCommands(_ => SyncCommandError.Invalid);

        var cut = await RenderPageAsync();
        var address = Navigation.Uri;

        ClickButton(cut, "Delete order");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete order").ClickAsync();

        AssertProblem(cut, NotSavedText);
        Assert.Equal(2, cut.FindAll(".order-item").Count);
        Assert.Equal(address, Navigation.Uri);
    }

    /// <summary>
    /// The confirmation can appear under the finger that asked for the deletion, so a double tap must not delete the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotDeleteOrder()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete order");

        Assert.True(FindButton(cut, "Delete order").HasAttribute("disabled"));

        await FindButton(cut, "Delete order").ClickAsync();

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// Several volumes are added in one step with the entered values. They follow the existing items in the order in which they were chosen
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumesAreAdded()
    {
        var third = StoreVolume(3);
        var fourth = StoreVolume(4);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");

        Assert.Equal("No volumes selected yet.", cut.Find("#add-order-items-none").TextContent);

        PickVolume(cut, fourth);
        PickVolume(cut, third);

        FindDraftField(cut, fourth, "price").Change("12,99");
        FindDraftField(cut, fourth, "expected-delivery-date").Change("2026-12-24");

        await SubmitItemsAsync(cut);

        var commands = Assert.Single(_collection.SentCommands).Select(Assert.IsType<AddOrderItemCommand>).ToList();

        Assert.Equal([(_order.Id, fourth.Id, 12.99m, new DateOnly(2026, 12, 24)), (_order.Id, third.Id, null, null)],
                     commands.Select(command => (command.OrderId, command.VolumeId, command.Price, command.ExpectedDeliveryDate)));
        Assert.All(commands, command => Assert.Equal(0, command.BaseVersion));
        Assert.Equal([_item.Id, _otherItem.Id, commands[0].EntityId, commands[1].EntityId], Store.GetOrderItems(_order.Id).Select(item => item.Id));
        Assert.Equal(["Series – Volume 1", "Series – Volume 2", "Series – Volume 4", "Series – Volume 3"], GetItemTitles(cut));
        Assert.All(new[] { third, fourth }, volume => Assert.Equal(VolumeStatus.Ordered, Store.FindVolume(volume.Id)?.Status));
        Assert.Empty(cut.FindAll("#create-order-search"));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// An added volume gets its list price and its release date, but not a date that would make the delivery overdue at once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddedItemHasDefaults()
    {
        var future = CreateVolume(3) with
                                     {
                                         ListPrice = 7.5m,
                                         ReleaseDate = new DateOnly(2026, 12, 11)
                                     };
        var past = CreateVolume(4) with
                                   {
                                       ReleaseDate = new DateOnly(2026, 12, 9)
                                   };

        _collection.Store(future, past);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, future);
        PickVolume(cut, past);

        Assert.Equal(["7.50", "2026-12-11"], GetDraftValues(cut, future));
        Assert.Equal([null, null], GetDraftValues(cut, past));
    }

    /// <summary>
    /// Adding a volume to a completed order makes the order open again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddedVolumeReopensCompletedOrder()
    {
        var added = StoreVolume(3);

        _collection.Store(_item with
                                {
                                    DeliveredAt = DateTimeOffset.UnixEpoch
                                },
                          _otherItem with
                                     {
                                         IsCancelled = true
                                     });

        var cut = await RenderPageAsync();

        Assert.Equal("Completed", GetValues(cut)[2]);

        ClickButton(cut, "Add volumes");
        PickVolume(cut, added);
        await SubmitItemsAsync(cut);

        Assert.Equal("Open", GetValues(cut)[2]);
        Assert.Equal("1 of 2 delivered, 1 cancelled", GetValues(cut)[^1]);
    }

    /// <summary>
    /// A volume with an open item in this order is not offered, while one whose item was cancelled and one that is only ordered elsewhere are
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeWithOpenItemIsNotOffered()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        Search(cut);

        Assert.Empty(cut.FindAll(".order-picker h3"));
        Assert.Equal("No volume that can be ordered matches the search.", cut.Find(".order-picker [role='status']").TextContent);

        var orderedElsewhere = CreateOrderedVolume(3);
        var otherOrder = SyncTestData.CreateOrder();

        _collection.Store(orderedElsewhere,
                          otherOrder,
                          SyncTestData.CreateOrderItem(otherOrder.Id, orderedElsewhere.Id),
                          _otherItem with
                                     {
                                         IsCancelled = true
                                     });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal(["2", "3"], GetTiles(cut)));
    }

    /// <summary>
    /// The chosen volumes stay in place while the request runs, although the collection already contains their items
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChosenVolumesStayWhileRequestRuns()
    {
        var added = StoreVolume(3);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        ClickButton(cut, "Add volumes");
        PickVolume(cut, added);
        await WaitForUnlockAsync(cut);

        var click = FindSubmitButton(cut).ClickAsync();

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".order-item").Count));
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));
        Assert.Equal(["3"], GetTiles(cut));
        Assert.Equal("true", cut.Find(".volume-tile").GetAttribute("aria-pressed"));
        Assert.Equal(["Series – Volume 3"], GetDraftTitles(cut));

        answer.SetResult(_collection.CreateResponse(_collection.SentCommands[^1], _ => null));

        await click;

        Assert.Empty(GetDraftTitles(cut));
    }

    /// <summary>
    /// Without a chosen volume, the missing selection is reported and nothing is sent
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddingWithoutVolumesIsNotSent()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");

        Assert.Empty(cut.FindAll(".form__error"));

        await SubmitItemsAsync(cut);

        Assert.Equal("Select at least one volume.", cut.Find("#add-order-items-missing").TextContent);
        Assert.Empty(cut.FindAll("#add-order-items-none"));
        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// An invalid price is reported at its field, and one tap sends the corrected volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidPriceOfAddedVolumeIsNotSent()
    {
        var added = StoreVolume(3);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, added);
        FindDraftField(cut, added, "price").Change("7.505");
        await SubmitItemsAsync(cut);

        Assert.Equal("Enter an amount with at most two decimals, for example 7.50.", cut.Find(".form__field .form__error").TextContent);
        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        FindDraftField(cut, added, "price").Change("7.50");

        AssertNoProblem(cut);

        await FindSubmitButton(cut).ClickAsync();

        Assert.Equal(7.5m, GetSentCommand<AddOrderItemCommand>().Price);
    }

    /// <summary>
    /// A volume that is received in the meantime stays marked and blocks the others until it is removed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeReceivedInMeantimeBlocksAdding()
    {
        var received = StoreVolume(3);
        var added = StoreVolume(4);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, received);
        PickVolume(cut, added);
        await WaitForUnlockAsync(cut);

        _collection.Store(received with
                                   {
                                       Status = VolumeStatus.Received
                                   });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("This volume was received or deleted in the meantime. Remove it to continue.", Assert.Single(cut.FindAll(".order-draft-item .form__error")).TextContent));

        // The message moves the buttons below it, so they are locked again.
        Assert.True(FindSubmitButton(cut).HasAttribute("disabled"));

        await SubmitItemsAsync(cut);

        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindRemoveButton(cut, 0).ClickAsync();
        await SubmitItemsAsync(cut);

        Assert.Equal(added.Id, GetSentCommand<AddOrderItemCommand>().VolumeId);
    }

    /// <summary>
    /// If the server refuses one of the volumes, the others are added and the refusal is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedVolumeIsReported()
    {
        var refused = StoreVolume(3);
        var added = StoreVolume(4);

        _collection.StubCommands(command => command is AddOrderItemCommand add && add.VolumeId == refused.Id ? SyncCommandError.VolumeReceived : null);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, refused);
        PickVolume(cut, added);
        await SubmitItemsAsync(cut);

        AssertProblem(cut, ItemsNotAddedText);
        Assert.Equal(["Series – Volume 1", "Series – Volume 2", "Series – Volume 4"], GetItemTitles(cut));
        Assert.Equal(VolumeStatus.NotOwned, Store.FindVolume(refused.Id)?.Status);
        Assert.Empty(GetDraftTitles(cut));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// Unanswered volumes can only be repeated with the same commands, so that every volume is added once, also if the server has already
    /// stored them
    /// </summary>
    /// <param name="isStored">Whether the server has stored the volumes before the answer was lost</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnansweredAdditionIsRepeated(bool isStored)
    {
        var third = StoreVolume(3);
        var fourth = StoreVolume(4);

        if (isStored)
        {
            _collection.LoseAnswers();
        }
        else
        {
            Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
        }

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, third);
        PickVolume(cut, fourth);
        await SubmitItemsAsync(cut);

        AssertProblem(cut, UnconfirmedText);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));

        // Without the lock, only the unanswered commands prevent a change of the selection.
        await WaitForUnlockAsync(cut);

        PickVolume(cut, third);
        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Series – Volume 3", "Series – Volume 4"], GetDraftTitles(cut));

        _collection.StubCommands(_ => null);

        await FindButton(cut, "Try again").ClickAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal(["Series – Volume 1", "Series – Volume 2", "Series – Volume 3", "Series – Volume 4"], GetItemTitles(cut));
        Assert.Empty(GetDraftTitles(cut));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// Closing the form discards the selection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AddingCanBeCancelled()
    {
        var added = StoreVolume(3);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");

        // While the form is open, the other actions are hidden.
        Assert.Equal(["Cancel", "Add volumes"], cut.FindAll("button").Select(button => button.TextContent));

        PickVolume(cut, added);
        await SubmitInvalidPriceAsync(cut, added);
        ClickButton(cut, "Cancel");

        AssertNoProblem(cut);
        Assert.Empty(cut.FindAll("#create-order-search"));

        ClickButton(cut, "Add volumes");

        Assert.Empty(GetDraftTitles(cut));
        Assert.Equal("No volumes selected yet.", cut.Find("#add-order-items-none").TextContent);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The next volume moves up under the finger, so a double tap must not remove it as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnRemoveRemovesOneItem()
    {
        var third = StoreVolume(3);
        var fourth = StoreVolume(4);
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, third);
        PickVolume(cut, fourth);
        await WaitForUnlockAsync(cut);

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.True(FindRemoveButton(cut, 0).HasAttribute("disabled"));

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Series – Volume 4"], GetDraftTitles(cut));
    }

    /// <summary>
    /// The button that adds the volumes can appear under the finger that opened the form, so a double tap must not report the missing selection
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapThatOpensFormChangesNothing()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");

        Assert.True(FindSubmitButton(cut).HasAttribute("disabled"));

        await FindSubmitButton(cut).ClickAsync();

        AssertNoProblem(cut);
        Assert.Empty(cut.FindAll(".form__error"));
    }

    /// <summary>
    /// Showing another order closes the form and removes the problem of the previous one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherOrderResetsPage()
    {
        var otherOrder = SyncTestData.CreateOrder() with
                                                    {
                                                        Shop = "Other shop"
                                                    };

        _collection.Store(otherOrder);

        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit order");
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        AssertProblem(cut, UnconfirmedText);

        cut.Render(parameters => parameters.Add(page => page.Id, otherOrder.Id));

        Assert.Equal("Other shop", cut.Find("h1").TextContent);
        Assert.Empty(cut.FindAll("form"));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// Showing another order discards the volumes chosen for the previous one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherOrderDiscardsSelection()
    {
        var added = StoreVolume(3);
        var otherOrder = SyncTestData.CreateOrder() with
                                                    {
                                                        Shop = "Other shop"
                                                    };

        _collection.Store(otherOrder);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Add volumes");
        PickVolume(cut, added);
        await SubmitInvalidPriceAsync(cut, added);

        cut.Render(parameters => parameters.Add(page => page.Id, otherOrder.Id));

        Assert.Equal("Other shop", cut.Find("h1").TextContent);
        Assert.Empty(cut.FindAll("#create-order-search"));
        AssertNoProblem(cut);

        ClickButton(cut, "Add volumes");

        Assert.Empty(GetDraftTitles(cut));
        Assert.Empty(cut.FindAll(".form__error"));
    }

    /// <summary>
    /// Formats a price the way the page shows it
    /// </summary>
    /// <param name="price">Price</param>
    /// <returns>The formatted price</returns>
    private static string FormatPrice(decimal price)
    {
        return CultureFormatting.FormatCurrency(price, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Gets the shown values of the order
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>Date, order number, state, total and progress of the delivery</returns>
    private static IReadOnlyList<string> GetValues(IRenderedComponent<OrderDetailPage> cut)
    {
        return cut.Find(".volume-values")
                  .QuerySelectorAll("dd")
                  .Select(element => element.TextContent)
                  .ToList();
    }

    /// <summary>
    /// Finds the section of an item
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="item">Item</param>
    /// <returns>The section</returns>
    private static IElement FindItem(IRenderedComponent<OrderDetailPage> cut, OrderItemDto item)
    {
        return cut.Find($"#order-item-{item.Id}");
    }

    /// <summary>
    /// Gets the shown state of an item
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="item">Item</param>
    /// <returns>The state</returns>
    private static string? GetState(IRenderedComponent<OrderDetailPage> cut, OrderItemDto item)
    {
        return FindItem(cut, item).QuerySelector(".volume-status")?.TextContent.Trim();
    }

    /// <summary>
    /// Gets the titles of the items of the order
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The titles</returns>
    private static IEnumerable<string?> GetItemTitles(IRenderedComponent<OrderDetailPage> cut)
    {
        return cut.FindAll(".order-item").Select(item => item.QuerySelector(".media-summary__title")?.TextContent);
    }

    /// <summary>
    /// Gets the titles of the volumes chosen to be added
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The titles</returns>
    private static IEnumerable<string?> GetDraftTitles(IRenderedComponent<OrderDetailPage> cut)
    {
        return cut.FindAll(".order-draft-item").Select(item => item.QuerySelector(".media-summary__title")?.TextContent);
    }

    /// <summary>
    /// Gets the values entered for a volume chosen to be added
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="volume">Volume</param>
    /// <returns>Price and expected delivery date</returns>
    private static IEnumerable<string?> GetDraftValues(IRenderedComponent<OrderDetailPage> cut, VolumeDto volume)
    {
        return cut.Find($"#order-draft-item-{volume.Id}").QuerySelectorAll("input").Select(input => input.GetAttribute("value"));
    }

    /// <summary>
    /// Finds the field of a volume chosen to be added
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="volume">Volume</param>
    /// <param name="field">Name of the field</param>
    /// <returns>The input</returns>
    private static IElement FindDraftField(IRenderedComponent<OrderDetailPage> cut, VolumeDto volume, string field)
    {
        return cut.Find($"#order-draft-item-{volume.Id}-{field}");
    }

    /// <summary>
    /// Finds the button that removes a volume chosen to be added
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="index">Index of the volume</param>
    /// <returns>The button</returns>
    private static IElement FindRemoveButton(IRenderedComponent<OrderDetailPage> cut, int index)
    {
        return cut.FindAll(".order-draft-item")[index].QuerySelectorAll("button").Single();
    }

    /// <summary>
    /// Finds the button that adds the chosen volumes
    /// </summary>
    /// <param name="cut">Rendered page with the open form</param>
    /// <returns>The button</returns>
    private static IElement FindSubmitButton(IRenderedComponent<OrderDetailPage> cut)
    {
        return cut.Find(".create-order-actions .button--primary");
    }

    /// <summary>
    /// Gets the numbers of the volumes offered by the search
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The numbers</returns>
    private static IEnumerable<string?> GetTiles(IRenderedComponent<OrderDetailPage> cut)
    {
        return cut.FindAll(".volume-tile__text").Select(text => text.TextContent);
    }

    /// <summary>
    /// Searches the series of the volumes
    /// </summary>
    /// <param name="cut">Rendered page with the open form</param>
    private static void Search(IRenderedComponent<OrderDetailPage> cut)
    {
        cut.Find("#create-order-search").Input("series");
    }

    /// <summary>
    /// Searches a volume and taps it
    /// </summary>
    /// <param name="cut">Rendered page with the open form</param>
    /// <param name="volume">Volume</param>
    private static void PickVolume(IRenderedComponent<OrderDetailPage> cut, VolumeDto volume)
    {
        Search(cut);

        cut.FindAll(".volume-tile").Single(tile => tile.QuerySelector(".volume-tile__text")?.TextContent == volume.Number.ToString(CultureInfo.InvariantCulture)).Click();
    }

    /// <summary>
    /// Finds the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<OrderDetailPage> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent == text);
    }

    /// <summary>
    /// Clicks the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    private static void ClickButton(IRenderedComponent<OrderDetailPage> cut, string text)
    {
        FindButton(cut, text).Click();
    }

    /// <summary>
    /// Clicks a button of an item
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="item">Item</param>
    /// <param name="text">Text of the button</param>
    private static void ClickItemButton(IRenderedComponent<OrderDetailPage> cut, OrderItemDto item, string text)
    {
        FindItem(cut, item).QuerySelectorAll("button").Single(button => button.TextContent == text).Click();
    }

    /// <summary>
    /// Asserts the text describing why the last change did not succeed
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    private static void AssertProblem(IRenderedComponent<OrderDetailPage> cut, string expected)
    {
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("#order-detail-problem").TextContent));
    }

    /// <summary>
    /// Asserts that no problem is shown
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertNoProblem(IRenderedComponent<OrderDetailPage> cut)
    {
        Assert.Empty(cut.FindAll("#order-detail-problem"));
    }

    /// <summary>
    /// Asserts that the order and its items are gone and that the list of the orders is shown
    /// </summary>
    private void AssertOrdersOpened()
    {
        Assert.EndsWith("/orders", Navigation.Uri, StringComparison.Ordinal);
        Assert.Null(Store.FindOrder(_order.Id));
        Assert.Empty(Store.GetOrderItems());
    }

    /// <summary>
    /// Creates a volume that is not owned
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <returns>The volume</returns>
    private VolumeDto CreateVolume(decimal number)
    {
        return SyncTestData.CreateVolume(_edition, number);
    }

    /// <summary>
    /// Creates a volume that is not owned and stores it on the server
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <returns>The volume</returns>
    private VolumeDto StoreVolume(decimal number)
    {
        var volume = CreateVolume(number);

        _collection.Store(volume);

        return volume;
    }

    /// <summary>
    /// Creates an ordered volume
    /// </summary>
    /// <param name="number">Number of the volume</param>
    /// <returns>The volume</returns>
    private VolumeDto CreateOrderedVolume(decimal number)
    {
        return SyncTestData.CreateVolume(_edition, number) with
                                                           {
                                                               Status = VolumeStatus.Ordered
                                                           };
    }

    /// <summary>
    /// Creates an open item of the order
    /// </summary>
    /// <param name="volume">Ordered volume</param>
    /// <param name="position">Position among the items</param>
    /// <returns>The item</returns>
    private OrderItemDto CreateItem(VolumeDto volume, int position)
    {
        return SyncTestData.CreateOrderItem(_order.Id, volume.Id, Guid.CreateVersion7(DateTimeOffset.UnixEpoch.AddDays(position)));
    }

    /// <summary>
    /// Gets the only sent command
    /// </summary>
    /// <typeparam name="TCommand">Expected type of the command</typeparam>
    /// <returns>The command</returns>
    private TCommand GetSentCommand<TCommand>()
        where TCommand : SyncCommand
    {
        return Assert.IsType<TCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// Lets the time pass for which commands are locked
    /// </summary>
    /// <param name="cut">Rendered page, on which no button is disabled for another reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitForUnlockAsync(IRenderedComponent<OrderDetailPage> cut)
    {
        await cut.InvokeAsync(() => _timeProvider.Advance(_lockDuration));

        // The page continues on its dispatcher, which processes the calls in their order.
        await cut.InvokeAsync(() =>
                              {
                              });

        Assert.DoesNotContain(cut.FindAll("button"), button => button.HasAttribute("disabled"));
    }

    /// <summary>
    /// Waits until the chosen volumes can be sent and taps the button that adds them
    /// </summary>
    /// <param name="cut">Rendered page with the open form</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitItemsAsync(IRenderedComponent<OrderDetailPage> cut)
    {
        await WaitForUnlockAsync(cut);
        await FindSubmitButton(cut).ClickAsync();
    }

    /// <summary>
    /// Enters an invalid price for a chosen volume and tries to add it, so that the page reports errors
    /// </summary>
    /// <param name="cut">Rendered page with the open form</param>
    /// <param name="volume">Chosen volume</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task SubmitInvalidPriceAsync(IRenderedComponent<OrderDetailPage> cut, VolumeDto volume)
    {
        FindDraftField(cut, volume, "price").Change("cheap");
        await SubmitItemsAsync(cut);

        AssertProblem(cut, InputInvalidText);
    }

    /// <summary>
    /// Loads the changes of the server
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task PullAsync()
    {
        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());
    }

    /// <summary>
    /// Loads the collection, opens the page of the order and waits until commands can be sent
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<OrderDetailPage>> RenderPageAsync()
    {
        await PullAsync();

        var cut = Render<OrderDetailPage>(parameters => parameters.Add(page => page.Id, _order.Id));

        await WaitForUnlockAsync(cut);

        return cut;
    }

    #endregion // Methods
}