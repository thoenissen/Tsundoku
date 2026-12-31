using System.Globalization;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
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

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the page creating an order
/// </summary>
public sealed class CreateOrderPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Text shown if the server did not answer
    /// </summary>
    private const string UnconfirmedText = "It is not certain that everything was saved. Try again; nothing will be applied twice.";

    /// <summary>
    /// Text shown if the order was refused
    /// </summary>
    private const string NotCreatedText = "The order could not be created. Check the volumes and try again.";

    /// <summary>
    /// Text shown while an entered value is invalid
    /// </summary>
    private const string InputInvalidText = "Check the marked entries.";

    /// <summary>
    /// Text shown at an item whose volume cannot be ordered any more
    /// </summary>
    private const string UnavailableText = "This volume was received or deleted in the meantime. Remove it to create the order.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time for which commands are locked after the controls have been replaced
    /// </summary>
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Date in the time zone configured on the server, which is one day ahead of the local date
    /// </summary>
    private static readonly DateOnly _today = new(2026, 12, 11);

    /// <summary>
    /// Provides the time, which only passes when a test advances it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 10, 23, 30, 0, TimeSpan.Zero));

    /// <summary>
    /// Server storing the collection
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// First series
    /// </summary>
    private readonly SeriesDto _series = CreateSeries(1, "Akira");

    /// <summary>
    /// Edition of the first series
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Volume of the first series, which has a list price and is not released yet
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Volume of the second series
    /// </summary>
    private readonly VolumeDto _secondVolume;

    /// <summary>
    /// Volume of the third series
    /// </summary>
    private readonly VolumeDto _thirdVolume;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateOrderPageTests"/> class
    /// </summary>
    public CreateOrderPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        var secondSeries = CreateSeries(2, "Berserk");
        var thirdSeries = CreateSeries(3, "Claymore");
        var secondEdition = SyncTestData.CreateEdition(secondSeries);
        var thirdEdition = SyncTestData.CreateEdition(thirdSeries);

        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition) with
                                                      {
                                                          ListPrice = 7.5m,
                                                          ReleaseDate = _today.AddDays(1)
                                                      };
        _secondVolume = SyncTestData.CreateVolume(secondEdition, 2);
        _thirdVolume = SyncTestData.CreateVolume(thirdEdition, 3);

        _collection = new CollectionServerStub(Server);
        _collection.Store(_series, secondSeries, thirdSeries, _edition, secondEdition, thirdEdition, _volume, _secondVolume, _thirdVolume);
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
    /// One tap creates an order with volumes of three series, which sets all of them to ordered and opens the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderWithVolumesOfThreeSeriesIsCreated()
    {
        var cut = await RenderPageAsync();

        PickVolume(cut, "Claymore", _thirdVolume);
        PickVolume(cut, "Akira", _volume);
        PickVolume(cut, "Berserk", _secondVolume);

        cut.Find("#order-form-shop").Change(" Book shop ");
        cut.Find("#order-form-order-number").Change("A-1");
        cut.Find("#order-form-url").Change("https://example.com/orders/1");

        await WaitForUnlockAsync(cut);
        await SubmitAsync(cut);

        var command = GetSentCommand();

        Assert.Equal(("Book shop", _today, "https://example.com/orders/1", "A-1"), (command.Shop, command.OrderDate, command.Url, command.OrderNumber));
        Assert.Equal([(_thirdVolume.Id, null, null), (_volume.Id, 7.5m, _volume.ReleaseDate), (_secondVolume.Id, null, null)],
                     command.Items.Select(item => (item.VolumeId, item.Price, item.ExpectedDeliveryDate)));
        Assert.Equal(command.Items.Select(item => item.Id).Order(), command.Items.Select(item => item.Id));
        Assert.All(new[] { _volume, _secondVolume, _thirdVolume }, volume => Assert.Equal(VolumeStatus.Ordered, Store.FindVolume(volume.Id)?.Status));
        AssertOrderOpened(command);
    }

    /// <summary>
    /// The volumes selected in the grid of a series are items with their default values, except received ones, which are counted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SelectionOfVolumeGridIsPrefilled()
    {
        var ordered = _secondVolume with
                                    {
                                        Status = VolumeStatus.Ordered,
                                        ReleaseDate = _today
                                    };

        _collection.Store(ordered,
                          _thirdVolume with
                                       {
                                           Status = VolumeStatus.Received
                                       });

        var cut = await RenderPageAsync(ordered.Id, _thirdVolume.Id, Guid.CreateVersion7(), _volume.Id);
        var items = GetItems(cut);

        Assert.Equal(["Berserk – Volume 2", "Akira – Volume 1"], GetTitles(cut));
        Assert.Equal(["Ordered", "Not owned"], items.Select(item => item.QuerySelector(".volume-status")?.TextContent.Trim()));
        Assert.Equal([null, null, "7.50", "2026-12-12"], items.SelectMany(item => item.QuerySelectorAll("input")).Select(GetValue));
        Assert.Equal("Already received and therefore left out: 1", cut.Find("#create-order-received").TextContent);
        Assert.Empty(cut.FindAll("#create-order-no-items"));
        Assert.Empty(cut.FindAll(".form__error"));
    }

    /// <summary>
    /// Without a selection, the order has no volumes and the current date of the configured time zone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OpenedWithoutSelectionIsEmpty()
    {
        var cut = await RenderPageAsync();

        Assert.Equal("No volumes selected yet.", cut.Find("#create-order-no-items").TextContent);
        Assert.Equal("2026-12-11", cut.Find("#order-form-order-date").GetAttribute("value"));
        Assert.Empty(GetItems(cut));
        Assert.Empty(cut.FindAll("#create-order-received"));
        Assert.Empty(cut.FindAll(".form__error"));
    }

    /// <summary>
    /// The shops of earlier orders are suggested once each, starting with the one used last and in its last spelling
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PreviousShopsAreSuggested()
    {
        _collection.Store(CreateOrder("comics", 1), CreateOrder("Books", 2), CreateOrder("Comics", 3));

        var cut = await RenderPageAsync();
        var shop = cut.Find("#order-form-shop");

        Assert.Equal(["Comics", "Books"], cut.FindAll($"datalist#{shop.GetAttribute("list")} option").Select(option => option.GetAttribute("value")));
        Assert.False(shop.HasAttribute("autocomplete"));
    }

    /// <summary>
    /// Received volumes and editions without other volumes are not offered, while a volume that is already ordered is
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PickerOffersOnlyVolumesNotReceived()
    {
        var otherEdition = SyncTestData.CreateEdition(_series) with
                                                               {
                                                                   Name = "Deluxe"
                                                               };

        _collection.Store(otherEdition,
                          SyncTestData.CreateVolume(otherEdition) with
                                                                  {
                                                                      Status = VolumeStatus.Received
                                                                  },
                          SyncTestData.CreateVolume(_edition, 10) with
                                                                  {
                                                                      Status = VolumeStatus.Ordered
                                                                  },
                          SyncTestData.CreateVolume(_edition, 2) with
                                                                 {
                                                                     Status = VolumeStatus.Received
                                                                 },
                          SyncTestData.CreateVolume(_edition, 3));

        var cut = await RenderPageAsync();

        Search(cut, "akira");

        Assert.Equal(["Akira – Edition"], GetMatches(cut));
        Assert.Equal(["1 – Not owned", "3 – Not owned", "10 – Ordered"], cut.FindAll(".volume-tile").Select(tile => tile.GetAttribute("title")));
    }

    /// <summary>
    /// Every word of the search has to occur in one of the titles or in the name of the edition
    /// </summary>
    /// <param name="search">Search</param>
    /// <param name="isMatch">Whether the edition is expected</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("rōmaji", true)]
    [InlineData("ENGLISH", true)]
    [InlineData("native", true)]
    [InlineData("deluxe rom", true)]
    [InlineData("romaji other", false)]
    public async Task SearchMatchesTitlesAndEdition(string search, bool isMatch)
    {
        _collection.Store(_series with
                                  {
                                      TitleRomaji = "Romaji",
                                      TitleEnglish = "English",
                                      TitleNative = "Native"
                                  },
                          _edition with
                                   {
                                       Name = "Deluxe"
                                   });

        var cut = await RenderPageAsync();

        Search(cut, search);

        Assert.Equal(isMatch ? ["Romaji – Deluxe"] : [], GetMatches(cut));
        Assert.Equal(isMatch ? [] : ["No volume that can be ordered matches the search."], cut.FindAll(".order-picker [role='status']").Select(status => status.TextContent));
    }

    /// <summary>
    /// A blank search shows neither editions nor a message
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task BlankSearchShowsNothing()
    {
        var cut = await RenderPageAsync();

        Assert.Empty(cut.FindAll(".order-picker"));

        Search(cut, "akira");

        Assert.Single(cut.FindAll(".order-picker"));

        Search(cut, " ");

        Assert.Empty(cut.FindAll(".order-picker"));
    }

    /// <summary>
    /// At most ten editions are shown, with a hint only if there are more
    /// </summary>
    /// <param name="editionCount">Number of matching editions</param>
    /// <param name="hasHint">Whether the hint is expected</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    public async Task NumberOfResultsIsLimited(int editionCount, bool hasHint)
    {
        foreach (var index in Enumerable.Range(100, editionCount))
        {
            var series = CreateSeries(index, "Many");
            var edition = SyncTestData.CreateEdition(series);

            _collection.Store(series, edition, SyncTestData.CreateVolume(edition));
        }

        var cut = await RenderPageAsync();

        Search(cut, "many");

        Assert.Equal(10, GetMatches(cut).Count);
        Assert.Equal(hasHint ? ["There are more matches. Refine the search to see them."] : [], cut.FindAll(".order-picker [role='status']").Select(status => status.TextContent));
    }

    /// <summary>
    /// A volume that arrives while a search is shown appears in it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PickerShowsVolumeAddedInMeantime()
    {
        var cut = await RenderPageAsync();

        Search(cut, "akira");

        Assert.Single(cut.FindAll(".volume-tile"));

        _collection.Store(SyncTestData.CreateVolume(_edition, 2));

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".volume-tile").Count));
    }

    /// <summary>
    /// Several volumes can be picked without a pause, and a tap on a selected one removes it again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TapOnSelectedVolumeRemovesItem()
    {
        var other = SyncTestData.CreateVolume(_edition, 2);

        _collection.Store(other);

        var cut = await RenderPageAsync();

        PickVolume(cut, "Akira", _volume);
        PickVolume(cut, "Akira", other);

        Assert.Equal(["Akira – Volume 1", "Akira – Volume 2"], GetTitles(cut));
        Assert.Equal(["true", "true"], cut.FindAll(".volume-tile").Select(tile => tile.GetAttribute("aria-pressed")));

        PickVolume(cut, "Akira", _volume);

        Assert.Equal(["Akira – Volume 2"], GetTitles(cut));
        Assert.Equal(["false", "true"], cut.FindAll(".volume-tile").Select(tile => tile.GetAttribute("aria-pressed")));
    }

    /// <summary>
    /// An item can be removed, which also deselects its volume in the search
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ItemCanBeRemoved()
    {
        var cut = await RenderPageAsync(_volume.Id, _secondVolume.Id);

        Search(cut, "akira");

        Assert.Equal("true", cut.Find(".volume-tile").GetAttribute("aria-pressed"));
        Assert.Equal("Remove: Akira – Volume 1", FindRemoveButton(cut, 0).GetAttribute("aria-label"));

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Berserk – Volume 2"], GetTitles(cut));
        Assert.Equal("false", cut.Find(".volume-tile").GetAttribute("aria-pressed"));
    }

    /// <summary>
    /// The entered values of the items are sent instead of the defaults, and blank ones are missing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedItemValuesAreSent()
    {
        var cut = await RenderPageAsync(_volume.Id, _secondVolume.Id);

        cut.Find("#order-form-shop").Change("Shop");
        FindField(cut, _volume, "price").Change(" ");
        FindField(cut, _volume, "expected-delivery-date").Change(string.Empty);
        FindField(cut, _secondVolume, "price").Change("12,99");
        FindField(cut, _secondVolume, "expected-delivery-date").Change("2026-12-24");

        await SubmitAsync(cut);

        Assert.Equal([(_volume.Id, null, null), (_secondVolume.Id, 12.99m, new DateOnly(2026, 12, 24))],
                     GetSentCommand().Items.Select(item => (item.VolumeId, item.Price, item.ExpectedDeliveryDate)));
    }

    /// <summary>
    /// An invalid value is reported at its field and in the bar, and nothing is sent
    /// </summary>
    /// <param name="field">Identifier of the field, or the start of it for the price</param>
    /// <param name="value">Entered value</param>
    /// <param name="expected">Expected message</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("order-form-shop", "", "Enter a shop with at most 200 characters.")]
    [InlineData("order-form-order-date", "", "Enter the order date.")]
    [InlineData("order-form-url", "example.com/orders/1", "Enter an address that starts with http:// or https://.")]
    [InlineData("order-draft-item-", "7.505", "Enter an amount with at most two decimals, for example 7.50.")]
    public async Task InvalidInputIsNotSent(string field, string value, string expected)
    {
        var cut = await RenderPageAsync(_volume.Id);

        cut.Find("#order-form-shop").Change("Shop");
        cut.Find($"input[id^='{field}']").Change(value);

        Assert.Empty(cut.FindAll(".form__error"));

        await SubmitAsync(cut);

        var error = Assert.Single(cut.FindAll(".form__field .form__error"));

        Assert.Equal(expected, error.TextContent);
        Assert.NotNull(error.ParentElement?.QuerySelector($"input[id^='{field}']"));
        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// An order without volumes is reported in place of the hint, and nothing is sent
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderWithoutVolumesIsNotSent()
    {
        var cut = await RenderPageAsync();

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        Assert.Equal("Select at least one volume.", cut.Find("#create-order-volumes-missing").TextContent);
        Assert.Empty(cut.FindAll("#create-order-no-items"));
        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The browser must not check the form, because it would stop the submission and report only the first error in its own language
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task BrowserDoesNotValidateForm()
    {
        var cut = await RenderPageAsync();

        Assert.True(cut.Find("form").HasAttribute("novalidate"));
        Assert.Equal(cut.Find("form").Id, cut.Find("button[type='submit']").GetAttribute("form"));
    }

    /// <summary>
    /// The text in the bar disappears with the last error, whether it belongs to the order or to an item
    /// </summary>
    /// <param name="isPriceLast">Whether the price is corrected last instead of the shop</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CorrectedInputHidesMessage(bool isPriceLast)
    {
        var cut = await RenderPageAsync(_volume.Id);

        FindField(cut, _volume, "price").Change("cheap");

        await SubmitAsync(cut);

        Assert.Equal(2, cut.FindAll(".form__field .form__error").Count);

        foreach (var isPrice in new[] { isPriceLast == false, isPriceLast })
        {
            AssertProblem(cut, InputInvalidText);

            if (isPrice)
            {
                FindField(cut, _volume, "price").Change("5");
            }
            else
            {
                cut.Find("#order-form-shop").Change("Shop");
            }
        }

        AssertNoProblem(cut);
        Assert.Empty(cut.FindAll(".form__error"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// After an invalid submission, one tap sends the corrected order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CorrectedOrderIsSentWithOneTap()
    {
        var cut = await RenderPageAsync(_volume.Id);

        await SubmitAsync(cut);
        await WaitForUnlockAsync(cut);

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        AssertOrderOpened(GetSentCommand());
    }

    /// <summary>
    /// A volume that is received in the meantime stays marked and blocks the order until it is removed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeReceivedInMeantimeBlocksOrder()
    {
        var cut = await RenderPageAsync(_volume.Id, _secondVolume.Id);

        cut.Find("#order-form-shop").Change("Shop");

        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Received
                                  });

        await PullAsync();

        // The message moves the buttons below it, so they are locked again.
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".order-draft-item .form__error")));
        Assert.All([0, 1], index => Assert.True(FindRemoveButton(cut, index).HasAttribute("disabled")));

        await AssertFirstItemBlocksOrderAsync(cut);
    }

    /// <summary>
    /// The item of a deleted series still shows which volume it is, and blocks the order until it is removed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SeriesDeletedInMeantimeBlocksOrder()
    {
        var cut = await RenderPageAsync(_volume.Id, _secondVolume.Id);

        cut.Find("#order-form-shop").Change("Shop");

        _collection.Apply([
                              new DeleteSeriesCommand
                              {
                                  EntityId = _series.Id,
                                  BaseVersion = _series.Version
                              }
                          ]);

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Null(GetItems(cut)[0].QuerySelector(".volume-status")));

        await AssertFirstItemBlocksOrderAsync(cut);
    }

    /// <summary>
    /// A rejected order is reported, keeps the input and can be sent again as a new command
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedOrderIsReported()
    {
        _collection.StubCommands(_ => SyncCommandError.VolumeReceived);

        var cut = await RenderPageAsync(_volume.Id);

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        AssertProblem(cut, NotCreatedText);
        Assert.Equal("Shop", cut.Find("#order-form-shop").GetAttribute("value"));
        Assert.Equal(["Akira – Volume 1"], GetTitles(cut));
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));

        _collection.StubCommands(_ => null);

        await WaitForUnlockAsync(cut);
        await SubmitAsync(cut);

        var commands = _collection.SentCommands.Select(sent => Assert.IsType<CreateOrderCommand>(Assert.Single(sent))).ToList();

        Assert.Equal(2, commands.Count);
        Assert.NotEqual(commands[0].CommandId, commands[1].CommandId);
        AssertOrderOpened(commands[1]);
    }

    /// <summary>
    /// An unanswered order can only be repeated with the same command, also if one of its volumes becomes unavailable
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredOrderIsRepeated()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync(_volume.Id);

        // The first, invalid submission lets the page report every later error.
        await SubmitAsync(cut);
        await WaitForUnlockAsync(cut);

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        AssertProblem(cut, UnconfirmedText);
        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));

        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Received
                                  });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".order-draft-item .form__error")));
        AssertProblem(cut, UnconfirmedText);

        _collection.StubCommands(_ => null);

        await FindButton(cut, "Try again").ClickAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0].Select(command => command.CommandId), _collection.SentCommands[1].Select(command => command.CommandId));
        AssertOrderOpened(Assert.IsType<CreateOrderCommand>(Assert.Single(_collection.SentCommands[1])));
    }

    /// <summary>
    /// The volumes of an unanswered order stay as they were sent, also if a tap arrives before the controls are rendered as disabled
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredOrderCannotBeChanged()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync(_volume.Id);

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        AssertProblem(cut, UnconfirmedText);

        // Without the lock, only the unanswered order prevents the change.
        await WaitForUnlockAsync(cut);

        PickVolume(cut, "Berserk", _secondVolume);

        Assert.Equal(["Akira – Volume 1"], GetTitles(cut));

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Akira – Volume 1"], GetTitles(cut));
    }

    /// <summary>
    /// An order that was stored although its answer was lost is opened
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredOrderThatWasStoredIsOpened()
    {
        _collection.LoseAnswers();

        var cut = await RenderPageAsync(_volume.Id);

        cut.Find("#order-form-shop").Change("Shop");

        await SubmitAsync(cut);

        AssertOrderOpened(GetSentCommand());
        AssertNoProblem(cut);
    }

    /// <summary>
    /// The next item moves up under the finger, so a double tap must not remove it as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapOnRemoveRemovesOneItem()
    {
        var cut = await RenderPageAsync(_volume.Id, _secondVolume.Id, _thirdVolume.Id);

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.True(FindRemoveButton(cut, 0).HasAttribute("disabled"));

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Berserk – Volume 2", "Claymore – Volume 3"], GetTitles(cut));
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Claymore – Volume 3"], GetTitles(cut));
    }

    /// <summary>
    /// The second tap of the double tap that has opened the page neither removes a volume nor submits the order
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapThatOpensPageChangesNothing()
    {
        await PullAsync();

        var cut = OpenPage(_volume.Id);

        Assert.All(cut.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));

        await FindRemoveButton(cut, 0).ClickAsync();
        await SubmitAsync(cut);

        Assert.Equal(["Akira – Volume 1"], GetTitles(cut));
        Assert.Empty(cut.FindAll(".form__error"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// The errors of the first invalid submission move the items down, so the second tap must not remove one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task InvalidSubmissionLocksRemoval()
    {
        var cut = await RenderPageAsync(_volume.Id);

        await SubmitAsync(cut);

        AssertProblem(cut, InputInvalidText);

        await FindRemoveButton(cut, 0).ClickAsync();

        Assert.Equal(["Akira – Volume 1"], GetTitles(cut));
    }

    /// <summary>
    /// The page waits for the first pull and only then takes over the selection and the date of the configured time zone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageWaitsForCollection()
    {
        var cut = OpenPage(_volume.Id);

        Assert.Equal("New order", cut.Find("h1").TextContent);
        Assert.Single(cut.FindComponents<LoadingIndicator>());
        Assert.Empty(cut.FindAll("form"));

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal(["Akira – Volume 1"], GetTitles(cut)));
        Assert.Equal("2026-12-11", cut.Find("#order-form-order-date").GetAttribute("value"));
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

        var cut = OpenPage();

        Assert.False(await Services.GetRequiredService<SyncService>().PullAsync());

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        await FindButton(cut, "Try again").ClickAsync();

        Assert.True(Navigation.History.First().Options.ForceLoad);
    }

    /// <summary>
    /// Creates a series
    /// </summary>
    /// <param name="aniListMediaId">Identifier of the medium on AniList</param>
    /// <param name="title">Title</param>
    /// <returns>The series</returns>
    private static SeriesDto CreateSeries(int aniListMediaId, string title)
    {
        return SyncTestData.CreateSeries(aniListMediaId) with
                                                         {
                                                             TitleRomaji = title
                                                         };
    }

    /// <summary>
    /// Creates an order
    /// </summary>
    /// <param name="shop">Shop</param>
    /// <param name="day">Day in December of the order</param>
    /// <returns>The order</returns>
    private static OrderDto CreateOrder(string shop, int day)
    {
        return SyncTestData.CreateOrder() with
                                          {
                                              Shop = shop,
                                              OrderDate = new DateOnly(2026, 12, day)
                                          };
    }

    /// <summary>
    /// Gets the items
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The sections of the items</returns>
    private static IReadOnlyList<IElement> GetItems(IRenderedComponent<CreateOrderPage> cut)
    {
        return cut.FindAll(".order-draft-item");
    }

    /// <summary>
    /// Gets the titles of the items
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The titles</returns>
    private static IEnumerable<string?> GetTitles(IRenderedComponent<CreateOrderPage> cut)
    {
        return GetItems(cut).Select(item => item.QuerySelector(".media-summary__title")?.TextContent);
    }

    /// <summary>
    /// Gets the value of an input
    /// </summary>
    /// <param name="input">Input</param>
    /// <returns>The value</returns>
    private static string? GetValue(IElement input)
    {
        return input.GetAttribute("value");
    }

    /// <summary>
    /// Gets the headings of the editions found by the search
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The headings</returns>
    private static IReadOnlyList<string> GetMatches(IRenderedComponent<CreateOrderPage> cut)
    {
        return cut.FindAll(".order-picker h3").Select(heading => heading.TextContent).ToList();
    }

    /// <summary>
    /// Finds the field of an item
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="volume">Volume of the item</param>
    /// <param name="field">Name of the field</param>
    /// <returns>The input</returns>
    private static IElement FindField(IRenderedComponent<CreateOrderPage> cut, VolumeDto volume, string field)
    {
        return cut.Find($"#order-draft-item-{volume.Id}-{field}");
    }

    /// <summary>
    /// Finds the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<CreateOrderPage> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent == text);
    }

    /// <summary>
    /// Finds the button that removes an item
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="index">Index of the item</param>
    /// <returns>The button</returns>
    private static IElement FindRemoveButton(IRenderedComponent<CreateOrderPage> cut, int index)
    {
        return GetItems(cut)[index].QuerySelectorAll("button").Single();
    }

    /// <summary>
    /// Enters a search for volumes
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="search">Search</param>
    private static void Search(IRenderedComponent<CreateOrderPage> cut, string search)
    {
        cut.Find("#create-order-search").Input(search);
    }

    /// <summary>
    /// Searches a series and taps one of its volumes
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="search">Search</param>
    /// <param name="volume">Volume</param>
    private static void PickVolume(IRenderedComponent<CreateOrderPage> cut, string search, VolumeDto volume)
    {
        Search(cut, search);

        cut.FindAll(".volume-tile").Single(tile => tile.QuerySelector(".volume-tile__text")?.TextContent == volume.Number.ToString(CultureInfo.InvariantCulture)).Click();
    }

    /// <summary>
    /// Submits the form once, like a tap on the button that creates the order
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task SubmitAsync(IRenderedComponent<CreateOrderPage> cut)
    {
        return cut.Find("form").SubmitAsync();
    }

    /// <summary>
    /// Asserts the text in the bar
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    private static void AssertProblem(IRenderedComponent<CreateOrderPage> cut, string expected)
    {
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("#create-order-problem").TextContent));
    }

    /// <summary>
    /// Asserts that the bar is not shown
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertNoProblem(IRenderedComponent<CreateOrderPage> cut)
    {
        Assert.Empty(cut.FindAll("#create-order-problem"));
    }

    /// <summary>
    /// Asserts that the first of two items is marked as unavailable and that the order is only created without it
    /// </summary>
    /// <param name="cut">Rendered page with all other values being valid</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertFirstItemBlocksOrderAsync(IRenderedComponent<CreateOrderPage> cut)
    {
        cut.WaitForAssertion(() => Assert.Equal(UnavailableText, GetItems(cut)[0].QuerySelector(".form__error")?.TextContent));
        Assert.Null(GetItems(cut)[1].QuerySelector(".form__error"));
        Assert.Equal(["Akira – Volume 1", "Berserk – Volume 2"], GetTitles(cut));
        Assert.Equal("Edition", GetItems(cut)[0].QuerySelector(".media-summary__detail")?.TextContent);

        await WaitForUnlockAsync(cut);
        await SubmitAsync(cut);

        AssertProblem(cut, InputInvalidText);
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindRemoveButton(cut, 0).ClickAsync();

        AssertNoProblem(cut);

        await WaitForUnlockAsync(cut);
        await SubmitAsync(cut);

        Assert.Equal(_secondVolume.Id, Assert.Single(GetSentCommand().Items).VolumeId);
    }

    /// <summary>
    /// Asserts that the created order was opened and has replaced the form in the history
    /// </summary>
    /// <param name="command">Command that has created the order</param>
    private void AssertOrderOpened(CreateOrderCommand command)
    {
        var navigation = Navigation.History.First();

        Assert.EndsWith($"orders/{command.EntityId}", navigation.Uri, StringComparison.Ordinal);
        Assert.True(navigation.Options.ReplaceHistoryEntry);
    }

    /// <summary>
    /// Gets the only sent command
    /// </summary>
    /// <returns>The command</returns>
    private CreateOrderCommand GetSentCommand()
    {
        return Assert.IsType<CreateOrderCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));
    }

    /// <summary>
    /// Lets the time pass for which commands are locked
    /// </summary>
    /// <param name="cut">Rendered page, on which no button is disabled for another reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitForUnlockAsync(IRenderedComponent<CreateOrderPage> cut)
    {
        await cut.InvokeAsync(() => _timeProvider.Advance(_lockDuration));

        // The page continues on its dispatcher, which processes the calls in their order.
        await cut.InvokeAsync(() =>
                              {
                              });

        Assert.DoesNotContain(cut.FindAll("button"), button => button.HasAttribute("disabled"));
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
    /// Opens the page the way the volume grid of a series does
    /// </summary>
    /// <param name="volumeIds">Identifiers of the selected volumes, or none to open the page without a selection</param>
    /// <returns>The rendered page</returns>
    private IRenderedComponent<CreateOrderPage> OpenPage(params Guid[] volumeIds)
    {
        Navigation.NavigateTo("orders/new",
                              new NavigationOptions
                              {
                                  HistoryEntryState = volumeIds.Length == 0
                                                          ? null
                                                          : OrderSelection.Create(volumeIds)
                              });

        return Render<CreateOrderPage>();
    }

    /// <summary>
    /// Loads the collection, opens the page and waits until the order can be created
    /// </summary>
    /// <param name="volumeIds">Identifiers of the selected volumes, or none to open the page without a selection</param>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<CreateOrderPage>> RenderPageAsync(params Guid[] volumeIds)
    {
        await PullAsync();

        var cut = OpenPage(volumeIds);

        await WaitForUnlockAsync(cut);

        return cut;
    }

    #endregion // Methods
}