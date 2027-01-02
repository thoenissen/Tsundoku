using System.Globalization;
using System.Net;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Components;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Covers;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the page showing and changing a volume
/// </summary>
public sealed class VolumeDetailPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Start of the path of a cover
    /// </summary>
    private const string CoversPath = "/api/covers/";

    /// <summary>
    /// Text shown if a change was refused
    /// </summary>
    private const string NotSavedText = "The change could not be saved.";

    /// <summary>
    /// Text of the button that opens the scanner
    /// </summary>
    private const string ScanIsbnText = "Assign ISBN by scanning";

    /// <summary>
    /// Text shown if another volume has the ISBN
    /// </summary>
    private const string DuplicateIsbnText = "Another volume already has this ISBN.";

    /// <summary>
    /// Text shown if a file cannot be used as cover
    /// </summary>
    private const string CoverRefusedText = "This file cannot be used as cover. Choose a JPEG, PNG or WebP image of at most 5 MB.";

    /// <summary>
    /// Text of the hint about a cover that is not uploaded yet
    /// </summary>
    private const string CoverWaitingText = "The new cover is shown here as soon as it has been uploaded.";

    /// <summary>
    /// Selector of the hint about a cover that is not uploaded yet
    /// </summary>
    private const string CoverWaitingSelector = "#volume-detail-cover-waiting";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time for which commands are locked after the controls have been replaced
    /// </summary>
    private static readonly TimeSpan _lockDuration = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Time after which a test fails if an expected request was not sent
    /// </summary>
    private static readonly TimeSpan _requestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Start of a JPEG file, which is no valid UTF-8
    /// </summary>
    private static readonly byte[] _image = [0xFF, 0xD8, 0x80, 0x00, 0x41];

    /// <summary>
    /// Provides the time, which only passes when a test advances it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Server storing the collection
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Series of the volumes
    /// </summary>
    private readonly SeriesDto _series = SyncTestData.CreateSeries();

    /// <summary>
    /// Volume shown by the page
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Another volume of the same edition
    /// </summary>
    private readonly VolumeDto _other;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeDetailPageTests"/> class
    /// </summary>
    public VolumeDetailPageTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        var edition = SyncTestData.CreateEdition(_series);

        _volume = SyncTestData.CreateVolume(edition, 2.5m) with
                                                           {
                                                               Version = 4
                                                           };
        _other = SyncTestData.CreateVolume(edition, 7);

        _collection = new CollectionServerStub(Server);
        _collection.Store(_series, edition, _volume, _other);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Requests that uploaded a cover
    /// </summary>
    private IReadOnlyList<RecordedRequest> Uploads => Server.Requests.Where(request => request.Method == HttpMethod.Put).ToList();

    /// <summary>
    /// Store the page reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The page shows all values of the volume with its status, its cover and the way to its series
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageShowsVolume()
    {
        var volume = _volume with
                             {
                                 Label = "Special",
                                 Isbn = SyncTestData.Isbn,
                                 ReleaseDate = new DateOnly(2026, 12, 15),
                                 ListPrice = 7.5m,
                                 CoverImageId = Guid.CreateVersion7(),
                                 Status = VolumeStatus.Received,
                                 ReceivedAt = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)
                             };

        _collection.Store(volume);

        var cut = await RenderPageAsync();
        var summary = cut.Find(".media-summary");

        Assert.Equal("Special", cut.Find("h1").TextContent);
        Assert.Equal($"api/covers/{volume.CoverImageId}", cut.Find("img").GetAttribute("src"));
        Assert.Equal(($"series/{_series.Id}", "Series"), (summary.QuerySelector("a")?.GetAttribute("href"), summary.QuerySelector("a")?.TextContent));
        Assert.Equal(["Edition", $"Received on {FormatDate(new DateOnly(2026, 12, 20))}"], summary.QuerySelectorAll(".media-summary__detail").Select(element => element.TextContent));
        Assert.Equal("Received", summary.QuerySelector(".volume-status")?.TextContent.Trim());
        Assert.Equal([
                         VolumeText.FormatNumber(2.5m, CultureInfo.CurrentCulture),
                         "Special",
                         SyncTestData.Isbn,
                         FormatDate(new DateOnly(2026, 12, 15)),
                         CultureFormatting.FormatCurrency(7.5m, CultureInfo.CurrentCulture)
                     ],
                     GetValues(cut));
        Assert.Equal("true", FindButton(cut, "Received").GetAttribute("aria-pressed"));
    }

    /// <summary>
    /// Missing values are marked, the number replaces the label, and there is an empty box instead of a broken image
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingValuesAreMarked()
    {
        var cut = await RenderPageAsync();
        var number = VolumeText.FormatNumber(2.5m, CultureInfo.CurrentCulture);

        Assert.Equal($"Volume {number}", cut.Find("h1").TextContent);
        Assert.Equal([number, "–", "–", "–", "–"], GetValues(cut));
        Assert.Empty(cut.FindAll("img"));
        Assert.Single(cut.FindAll(".media-summary__cover"));
        Assert.DoesNotContain("Received on", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent.Trim() == "Remove cover");
    }

    /// <summary>
    /// A pre-ordered volume is marked until its release date, while the button of its status stays pressed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PreOrderedVolumeIsMarked()
    {
        _timeProvider.SetUtcNow(new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero));

        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Ordered,
                                      ReleaseDate = new DateOnly(2026, 12, 15)
                                  });

        var cut = await RenderPageAsync();
        var icon = cut.Find(".volume-status svg").InnerHtml;

        Assert.Equal("Pre-ordered", cut.Find(".volume-status").TextContent.Trim());
        Assert.Equal("true", FindButton(cut, "Ordered").GetAttribute("aria-pressed"));

        _timeProvider.Advance(TimeSpan.FromDays(1));

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Ordered", cut.Find(".volume-status").TextContent.Trim()));
        Assert.NotEqual(icon, cut.Find(".volume-status svg").InnerHtml);
    }

    /// <summary>
    /// The page shows every order of the volume with the state of its item, starting with the newest
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderHistoryIsShown()
    {
        var older = SyncTestData.CreateOrder() with
                                               {
                                                   Shop = "Older shop",
                                                   OrderDate = new DateOnly(2026, 11, 1)
                                               };
        var newer = SyncTestData.CreateOrder() with
                                               {
                                                   Shop = "Newer shop",
                                                   OrderDate = new DateOnly(2026, 12, 1)
                                               };

        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Ordered
                                  },
                          older,
                          newer,
                          SyncTestData.CreateOrderItem(newer.Id, _volume.Id) with
                                                                             {
                                                                                 Price = 7.5m
                                                                             },
                          SyncTestData.CreateOrderItem(older.Id, _volume.Id) with
                                                                             {
                                                                                 IsCancelled = true
                                                                             });

        var cut = await RenderPageAsync();
        var entries = cut.FindAll(".order-history a");

        Assert.Equal("Order history", cut.Find(".order-history h2").TextContent);
        Assert.Equal([$"orders/{newer.Id}", $"orders/{older.Id}"], entries.Select(entry => entry.GetAttribute("href")));
        Assert.Equal(["Newer shop", "Older shop"], entries.Select(entry => entry.QuerySelector(".media-summary__title")?.TextContent));
        Assert.Equal([FormatDate(newer.OrderDate), CultureFormatting.FormatCurrency(7.5m, CultureInfo.CurrentCulture), FormatDate(older.OrderDate), "–"],
                     entries.SelectMany(entry => entry.QuerySelectorAll(".media-summary__detail")).Select(element => element.TextContent));
        Assert.Equal(["Ordered", "Cancelled"], entries.Select(entry => entry.QuerySelector(".volume-status")?.TextContent.Trim()));
    }

    /// <summary>
    /// The history is left out if the volume was never ordered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OrderHistoryIsLeftOutWithoutOrders()
    {
        var order = SyncTestData.CreateOrder();

        _collection.Store(order, SyncTestData.CreateOrderItem(order.Id, _other.Id));

        var cut = await RenderPageAsync();

        Assert.Empty(cut.FindAll(".order-history"));
    }

    /// <summary>
    /// The date of the receipt is the one at the place of the user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DateOfReceiptIsShownInLocalTime()
    {
        _timeProvider.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(2), "Test", "Test"));

        _collection.Store(_volume with
                                  {
                                      Status = VolumeStatus.Received,
                                      ReceivedAt = new DateTimeOffset(2026, 3, 14, 23, 30, 0, TimeSpan.Zero)
                                  });

        var cut = await RenderPageAsync();

        Assert.Contains($"Received on {FormatDate(new DateOnly(2026, 3, 15))}", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// The page waits for the first pull and then shows the volume without a new navigation
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PageWaitsForCollection()
    {
        var cut = Render<VolumeDetailPage>(parameters => parameters.Add(page => page.Id, _volume.Id));

        Assert.Single(cut.FindComponents<LoadingIndicator>());
        Assert.Equal("Volume", cut.Find("h1").TextContent);

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".media-summary")));
        Assert.Empty(cut.FindComponents<LoadingIndicator>());
    }

    /// <summary>
    /// A failed load is reported with a button that reloads the application, until a later pull succeeds
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LoadFailureOffersReload()
    {
        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        var cut = Render<VolumeDetailPage>(parameters => parameters.Add(page => page.Id, _volume.Id));

        Assert.False(await Services.GetRequiredService<SyncService>().PullAsync());

        cut.WaitForAssertion(() => Assert.StartsWith("The collection could not be loaded", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal));

        ClickButton(cut, "Try again");

        Assert.True(Navigation.History.First().Options.ForceLoad);

        _collection.StubChanges();

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".media-summary")));
        Assert.Empty(cut.FindAll("[role='alert']"));
    }

    /// <summary>
    /// A volume that does not exist or is deleted is reported
    /// </summary>
    /// <param name="isStored">Whether the server stores the volume as deleted</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownVolumeIsReported(bool isStored)
    {
        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });

        await PullAsync();

        var id = isStored
                     ? _volume.Id
                     : Guid.CreateVersion7();
        var cut = Render<VolumeDetailPage>(parameters => parameters.Add(page => page.Id, id));

        Assert.Contains("This volume is not part of the collection.", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("series", cut.Find("a").GetAttribute("href"));
        Assert.Empty(cut.FindAll("button"));
    }

    /// <summary>
    /// The form contains the values of the volume and saves all of them with one command
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeIsEdited()
    {
        _collection.Store(_volume with
                                  {
                                      Label = "Before",
                                      ReleaseDate = new DateOnly(2026, 1, 2)
                                  });

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit volume");

        Assert.Equal("Before", cut.Find("#volume-form-label").GetAttribute("value"));
        Assert.Equal("2026-01-02", cut.Find("#volume-form-release-date").GetAttribute("value"));

        // While the form is open, other changes would turn it into a conflict with the user's own change.
        Assert.Equal(["Cancel", "Save"], cut.FindAll("button").Select(button => button.TextContent.Trim()));
        Assert.Empty(cut.FindComponents<InputFile>());

        cut.Find("#volume-form-number").Change("3,5");
        cut.Find("#volume-form-label").Change(" After ");
        cut.Find("#volume-form-isbn").Change("978-3-551-79001-9");
        cut.Find("#volume-form-release-date").Change("2026-12-15");
        cut.Find("#volume-form-list-price").Change("7,50");

        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        Assert.Empty(cut.FindAll("form"));

        var command = GetSentCommand<UpdateVolumeCommand>();

        Assert.Equal((_volume.Id, 4), (command.EntityId, command.BaseVersion));
        Assert.Equal((3.5m, "After", SyncTestData.Isbn, new DateOnly(2026, 12, 15), 7.5m), (command.Number, command.Label, command.Isbn, command.ReleaseDate, command.ListPrice));
        Assert.Equal("After", cut.Find("h1").TextContent);
        AssertNoProblem(cut);
    }

    /// <summary>
    /// An edit is based on the values the user has seen, even if another user changes the volume while the form is open
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EditIsBasedOnVersionShown()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit volume");

        _collection.Store(_volume with
                                  {
                                      Version = 9,
                                      Label = "Other user"
                                  });

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal("Other user", cut.Find("h1").TextContent));

        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        var command = GetSentCommand<UpdateVolumeCommand>();

        Assert.Equal((4, null), (command.BaseVersion, command.Label));
    }

    /// <summary>
    /// Invalid values are reported at their field and not sent
    /// </summary>
    /// <param name="field">Name of the field</param>
    /// <param name="value">Entered value</param>
    /// <param name="repetitions">Number of times the value is repeated</param>
    /// <param name="expected">Expected message</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("number", "-1", 1, "Enter a number of 0 or more, for example 3 or 2.5.")]
    [InlineData("label", "a", VolumeLimits.LabelLength + 1, "Enter a label with at most 200 characters.")]
    [InlineData("isbn", "9783551790018", 1, "Enter a valid ISBN with 13 digits. Check it for typing errors.")]
    [InlineData("list-price", "7.505", 1, "Enter an amount with at most two decimals, for example 7.50.")]
    public async Task InvalidInputIsNotSent(string field, string value, int repetitions, string expected)
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit volume");
        await WaitForUnlockAsync(cut);

        cut.Find($"#volume-form-{field}").Change(string.Concat(Enumerable.Repeat(value, repetitions)));

        Assert.Empty(cut.FindAll(".form__error"));

        await cut.Find("form").SubmitAsync();

        var error = Assert.Single(cut.FindAll(".form__error"));

        Assert.Equal(expected, error.TextContent);
        Assert.NotNull(error.ParentElement?.QuerySelector($"#volume-form-{field}"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// If another volume has the ISBN, the user can correct it without entering the other values again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateIsbnKeepsInput()
    {
        _collection.StubCommands(command => command is UpdateVolumeCommand { Isbn: SyncTestData.Isbn }
                                                ? SyncCommandError.DuplicateIsbn
                                                : null);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit volume");
        cut.Find("#volume-form-label").Change("Changed");
        cut.Find("#volume-form-isbn").Change(SyncTestData.Isbn);
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        AssertProblem(cut, DuplicateIsbnText);
        Assert.Equal("Changed", cut.Find("#volume-form-label").GetAttribute("value"));

        cut.Find("#volume-form-isbn").Change("9791234567896");
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        AssertNoProblem(cut);
        Assert.Empty(cut.FindAll("form"));
        Assert.Equal(["Changed", "9791234567896"], GetValues(cut).Skip(1).Take(2));
    }

    /// <summary>
    /// A scanned ISBN is assigned after the confirmation, which names the replaced one, and all other values are kept
    /// </summary>
    /// <param name="previousIsbn">ISBN before the scan</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("9791234567896")]
    public async Task ScannedIsbnIsAssigned(string? previousIsbn)
    {
        var volume = _volume with
                             {
                                 Label = "Label",
                                 Isbn = previousIsbn,
                                 ReleaseDate = new DateOnly(2026, 12, 15),
                                 ListPrice = 7.5m
                             };

        _collection.Store(volume);

        var cut = await RenderPageAsync();

        ClickButton(cut, ScanIsbnText);

        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent == "Save");

        await ScanIsbnAsync(cut, SyncTestData.Isbn);

        Assert.Contains($"Scanned ISBN: {SyncTestData.Isbn}", cut.Find(".scan-isbn").TextContent, StringComparison.Ordinal);
        Assert.Equal(previousIsbn != null, cut.Find(".scan-isbn").TextContent.Contains($"It replaces the ISBN {previousIsbn}.", StringComparison.Ordinal));
        Assert.Empty(_collection.SentCommands);

        ClickButton(cut, "Save");

        var command = GetSentCommand<UpdateVolumeCommand>();

        Assert.Equal((volume.Id, volume.Version, SyncTestData.Isbn), (command.EntityId, command.BaseVersion, command.Isbn));
        Assert.Equal((volume.Number, volume.Label, volume.ReleaseDate, volume.ListPrice), (command.Number, command.Label, command.ReleaseDate, command.ListPrice));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".scan-isbn")));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// The form stays as it was confirmed while the ISBN is being saved, although the collection already shows the ISBN
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScannedIsbnStaysWhileSaving()
    {
        const string previousIsbn = "9791234567896";

        _collection.Store(_volume with
                                  {
                                      Isbn = previousIsbn
                                  });

        var (requested, answer) = DelayCommands();

        var cut = await RenderPageAsync();

        ClickButton(cut, ScanIsbnText);
        await ScanIsbnAsync(cut, SyncTestData.Isbn);

        var text = cut.Find(".scan-isbn").TextContent;

        Assert.Contains($"It replaces the ISBN {previousIsbn}.", text, StringComparison.Ordinal);

        ClickButton(cut, "Save");

        await WaitForRequestAsync(requested);

        Assert.Equal(SyncTestData.Isbn, Store.FindVolume(_volume.Id)?.Isbn);
        Assert.Equal(text, cut.Find(".scan-isbn").TextContent);
        Assert.Single(cut.FindAll("button"), button => button.TextContent == "Save");

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        // Without an answer the change counts as done, so the form is closed.
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".scan-isbn")));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// An ISBN that this or another volume already has is reported and cannot be saved, until another book is scanned
    /// </summary>
    /// <param name="isOwn">Whether the volume itself has the ISBN</param>
    /// <param name="expected">Expected text</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true, "The volume already has this ISBN.")]
    [InlineData(false, DuplicateIsbnText)]
    public async Task UsedIsbnIsNotAssigned(bool isOwn, string expected)
    {
        _collection.Store((isOwn ? _volume : _other) with
                                                     {
                                                         Isbn = SyncTestData.Isbn
                                                     });

        var cut = await RenderPageAsync();

        ClickButton(cut, ScanIsbnText);
        await ScanIsbnAsync(cut, SyncTestData.Isbn);

        Assert.Contains(expected, cut.Find(".scan-isbn").TextContent, StringComparison.Ordinal);
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent == "Save");

        await ScanIsbnAsync(cut, "9791234567896");

        Assert.Single(cut.FindAll("button"), button => button.TextContent == "Save");

        ClickButton(cut, "Cancel");

        Assert.Empty(cut.FindAll(".scan-isbn"));
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// If the server knows another volume with the ISBN, the form stays open and reports it until another book is scanned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedScannedIsbnKeepsForm()
    {
        _collection.StubCommands(_ => SyncCommandError.DuplicateIsbn);

        var cut = await RenderPageAsync();

        ClickButton(cut, ScanIsbnText);
        await ScanIsbnAsync(cut, SyncTestData.Isbn);
        ClickButton(cut, "Save");

        AssertProblem(cut, DuplicateIsbnText);

        await ScanIsbnAsync(cut, "9791234567896");

        AssertNoProblem(cut);
    }

    /// <summary>
    /// A change of a volume another user has deleted ends with the notice that the volume does not exist
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeDeletedInMeantimeIsReported()
    {
        var cut = await RenderPageAsync();

        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });
        _collection.StubCommands(_ => SyncCommandError.Deleted);

        await FindButton(cut, "Received").ClickAsync();

        Assert.Contains("This volume is not part of the collection.", cut.Markup, StringComparison.Ordinal);
    }

    /// <summary>
    /// A rejected change is undone and reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedChangeIsReported()
    {
        _collection.StubCommands(_ => SyncCommandError.CoverNotFound);

        var cut = await RenderPageAsync();

        ChooseCover(cut);

        AssertProblem(cut, NotSavedText);
        Assert.Empty(cut.FindAll("img"));
    }

    /// <summary>
    /// One tap changes the status, and the page shows the new one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StatusIsChanged()
    {
        var cut = await RenderPageAsync();

        Assert.Equal(["true", "false", "false", "false"], GetPressedStatuses(cut));

        await FindButton(cut, "Received").ClickAsync();

        var command = GetSentCommand<SetVolumeStatusCommand>();

        Assert.Equal((_volume.Id, 4, VolumeStatus.Received), (command.EntityId, command.BaseVersion, command.Status));
        Assert.Equal("true", FindButton(cut, "Received").GetAttribute("aria-pressed"));
        Assert.Single(GetPressedStatuses(cut), "true");
        Assert.Contains($"Received on {FormatDate(new DateOnly(1970, 1, 1))}", cut.Markup, StringComparison.Ordinal);
        AssertNoProblem(cut);
    }

    /// <summary>
    /// The read state of every user is listed, also of the ones without progress. As long as the signed-in user is not known, nobody can set one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReadStateOfEveryUserIsShown()
    {
        var alice = SyncTestData.CreateUser("Alice", 1);
        var bob = SyncTestData.CreateUser("Bob", 2);

        _collection.Store(alice,
                          bob,
                          SyncTestData.CreateUser("Carol", 3),
                          SyncTestData.CreateReadingProgress(alice.Id) with
                                                                       {
                                                                           ProgressVolumes = 3
                                                                       },
                          SyncTestData.CreateReadingProgress(bob.Id) with
                                                                     {
                                                                         ProgressVolumes = 6
                                                                     });

        var cut = await RenderPageAsync();

        Assert.Equal([("Alice", "Read"), ("Bob", "Read"), ("Carol", "Unread")], GetReadStates(cut));
        Assert.Empty(cut.FindAll(".read-state-buttons"));

        ShowVolume(cut, _other);

        Assert.Equal([("Alice", "Unread"), ("Bob", "Currently reading"), ("Carol", "Unread")], GetReadStates(cut));
    }

    /// <summary>
    /// A manual read state replaces the one from AniList, for the signed-in user only
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverrideReplacesStateOfAniList()
    {
        var user = StoreUsersWithProgress();
        var cut = await RenderPageAsync();

        Assert.Equal([("Alice", "Read"), ("Bob", "Read")], GetReadStates(cut));
        Assert.Equal(["true", "false", "false"], GetPressedReadStates(cut));

        await FindButton(cut, "Unread").ClickAsync();

        var command = GetSentCommand<SetVolumeReadOverrideCommand>();

        Assert.Equal((0, user.Id, _volume.Id, false), (command.BaseVersion, command.UserId, command.VolumeId, command.IsRead));
        Assert.Equal([("Alice", "Unread"), ("Bob", "Read")], GetReadStates(cut));
        Assert.Equal(["false", "false", "true"], GetPressedReadStates(cut));
        AssertNoProblem(cut);

        await FindButton(cut, "Read").ClickAsync();

        var change = Assert.IsType<SetVolumeReadOverrideCommand>(Assert.Single(_collection.SentCommands[1]));

        Assert.Equal((command.EntityId, 1, true), (change.EntityId, change.BaseVersion, change.IsRead));
        Assert.Equal([("Alice", "Read"), ("Bob", "Read")], GetReadStates(cut));
        Assert.Equal(["false", "true", "false"], GetPressedReadStates(cut));
    }

    /// <summary>
    /// Without the manual read state, the one from AniList applies again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverrideIsRemoved()
    {
        var user = StoreUsersWithProgress();
        var readOverride = SyncTestData.CreateReadOverride(user.Id, _volume.Id, false) with
                                                                                       {
                                                                                           Version = 3
                                                                                       };

        _collection.Store(readOverride);

        var cut = await RenderPageAsync();

        Assert.Equal([("Alice", "Unread"), ("Bob", "Read")], GetReadStates(cut));

        await FindButton(cut, "From AniList").ClickAsync();

        var command = GetSentCommand<SetVolumeReadOverrideCommand>();

        Assert.Equal((readOverride.Id, 3, null), (command.EntityId, command.BaseVersion, command.IsRead));
        Assert.Equal([("Alice", "Read"), ("Bob", "Read")], GetReadStates(cut));
        Assert.Equal(["true", "false", "false"], GetPressedReadStates(cut));
    }

    /// <summary>
    /// Choosing the read state that already applies sends nothing
    /// </summary>
    /// <param name="isRead">Manual read state, or <see langword="null"/> if there is none</param>
    /// <param name="text">Text of the active button</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null, "From AniList")]
    [InlineData(true, "Read")]
    [InlineData(false, "Unread")]
    public async Task ActiveOptionSendsNothing(bool? isRead, string text)
    {
        var user = StoreUsersWithProgress();

        if (isRead is { } value)
        {
            _collection.Store(SyncTestData.CreateReadOverride(user.Id, _volume.Id, value));
        }

        var cut = await RenderPageAsync();

        Assert.Equal("true", FindButton(cut, text).GetAttribute("aria-pressed"));

        await FindButton(cut, text).ClickAsync();

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A refused read state is reported and undone
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedOverrideIsReported()
    {
        StoreUsersWithProgress();

        _collection.StubCommands(_ => SyncCommandError.Invalid);

        var cut = await RenderPageAsync();

        await FindButton(cut, "Unread").ClickAsync();

        AssertProblem(cut, NotSavedText);
        Assert.Equal([("Alice", "Read"), ("Bob", "Read")], GetReadStates(cut));
        Assert.Equal(["true", "false", "false"], GetPressedReadStates(cut));
    }

    /// <summary>
    /// A user added by a pull moves the buttons below the list, so they are locked for a moment
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NewUserLocksButtons()
    {
        StoreUsersWithProgress();

        var cut = await RenderPageAsync();

        _collection.Store(SyncTestData.CreateUser("Carol", 3));

        await PullAsync();

        cut.WaitForAssertion(() => Assert.Equal(3, GetReadStates(cut).Count));
        Assert.True(FindButton(cut, "Unread").HasAttribute("disabled"));

        await FindButton(cut, "Unread").ClickAsync();

        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// A chosen file is stored as it is, then assigned by a command and shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadedCoverIsAssigned()
    {
        var cut = await RenderPageAsync();

        ChooseCover(cut);

        var upload = Assert.Single(Uploads);
        var command = GetSentCommand<SetVolumeCoverCommand>();

        Assert.NotNull(upload.Content);
        Assert.Equal(_image, upload.Content);
        Assert.Equal("image/jpeg", upload.ContentType);
        Assert.Equal((_volume.Id, 4, GetCoverId(upload)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal([HttpMethod.Put, HttpMethod.Post], Server.Requests.Where(request => request.Method != HttpMethod.Get).Select(request => request.Method));
        Assert.Equal($"api/covers/{command.CoverImageId}", cut.Find("img").GetAttribute("src"));
        AssertNoProblem(cut);

        // The button has just appeared, so it is locked like every other replaced control.
        Assert.True(FindButton(cut, "Remove cover").HasAttribute("disabled"));

        await WaitForUnlockAsync(cut);
    }

    /// <summary>
    /// A photo above the limit of the server is stored as the browser has scaled it down, then assigned like every other cover
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LargePhotoIsStoredScaledDown()
    {
        JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true).SetResult(_image);

        var cut = await RenderPageAsync();

        ChooseCover(cut, new byte[CoverLimits.MaxImageSize + 1], "image/png");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("img")));

        var upload = Assert.Single(Uploads);
        var command = GetSentCommand<SetVolumeCoverCommand>();

        Assert.NotNull(upload.Content);
        Assert.Equal(_image, upload.Content);
        Assert.Equal("image/jpeg", upload.ContentType);
        Assert.Equal((_volume.Id, 4, GetCoverId(upload)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal($"api/covers/{command.CoverImageId}", cut.Find("img").GetAttribute("src"));
        AssertNoProblem(cut);
    }

    /// <summary>
    /// The hint tells which files can be chosen and what happens to large ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverHintIsShown()
    {
        var cut = await RenderPageAsync();

        Assert.Equal("JPEG, PNG or WebP. Images above 5 MB are scaled down.", cut.Find("#volume-detail-cover-hint").TextContent);
    }

    /// <summary>
    /// Every chosen file is a new image, because browsers keep a stored one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReplacedCoverHasNewIdentifier()
    {
        var cut = await RenderPageAsync();

        Assert.Equal("Upload cover", cut.Find(".file-button").TextContent.Trim());

        ChooseCover(cut);

        Assert.Equal("Replace cover", cut.Find(".file-button").TextContent.Trim());

        ChooseCover(cut);

        Assert.Equal(2, Uploads.Select(GetCoverId).Distinct().Count());
        Assert.Equal($"api/covers/{GetCoverId(Uploads[1])}", cut.Find("img").GetAttribute("src"));
    }

    /// <summary>
    /// The cover can be removed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverIsRemoved()
    {
        _collection.Store(_volume with
                                  {
                                      CoverImageId = Guid.CreateVersion7()
                                  });

        var cut = await RenderPageAsync();

        await FindButton(cut, "Remove cover").ClickAsync();

        var command = GetSentCommand<SetVolumeCoverCommand>();

        Assert.Equal((_volume.Id, 4, null), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Empty(cut.FindAll("img"));
        Assert.Empty(Uploads);
    }

    /// <summary>
    /// Cancelling the file chooser raises the same event as choosing a file, but must not change anything
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancelledFileChooserChangesNothing()
    {
        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge));

        var cut = await RenderPageAsync();

        ChooseCover(cut);
        AssertProblem(cut, CoverRefusedText);
        await WaitForUnlockAsync(cut);

        var markup = cut.Markup;

        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));

        cut.MarkupMatches(markup);
        AssertProblem(cut, CoverRefusedText);
        AssertEnabled(cut);
        Assert.Single(Uploads);
        Assert.Empty(_collection.SentCommands);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));

        ChooseCover(cut);

        AssertNoProblem(cut);
        Assert.Equal(GetCoverId(Uploads[1]), GetSentCommand<SetVolumeCoverCommand>().CoverImageId);
    }

    /// <summary>
    /// A chosen cover is also assigned if the user leaves the page during the upload
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverChosenBeforeLeavingIsAssigned()
    {
        var (uploadRequested, answer) = DelayUpload();

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut);

        await WaitForRequestAsync(uploadRequested);

        var address = Navigation.Uri;

        await DisposeComponentsAsync();

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.Created));

        await upload;

        var command = GetSentCommand<SetVolumeCoverCommand>();

        Assert.Equal((_volume.Id, 4, GetCoverId(Assert.Single(Uploads))), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal(command.CoverImageId, Store.FindVolume(_volume.Id)?.CoverImageId);
        Assert.Equal(address, Navigation.Uri);
    }

    /// <summary>
    /// A large photo is also scaled down, stored and assigned if the user leaves the page while the browser scales it down
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LargePhotoChosenBeforeLeavingIsAssigned()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scaling = JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction,
                                               _ =>
                                               {
                                                   requested.TrySetResult();

                                                   return true;
                                               });

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut, new byte[CoverLimits.MaxImageSize + 1], "image/jpeg");

        await WaitForRequestAsync(requested.Task);

        await DisposeComponentsAsync();

        Assert.Empty(Uploads);

        scaling.SetResult(_image);

        await upload;

        var request = Assert.Single(Uploads);
        var command = GetSentCommand<SetVolumeCoverCommand>();

        Assert.NotNull(request.Content);
        Assert.Equal(_image, request.Content);
        Assert.Equal((_volume.Id, 4, GetCoverId(request)), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Equal(command.CoverImageId, Store.FindVolume(_volume.Id)?.CoverImageId);
    }

    /// <summary>
    /// A chosen cover is assigned to the volume for which it was chosen, and the volume shown by then is not disturbed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverChosenBeforeOpeningOtherVolumeIsAssigned()
    {
        var (uploadRequested, uploadAnswer) = DelayUpload();
        var (commandRequested, commandAnswer) = DelayCommands();

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut);

        await WaitForRequestAsync(uploadRequested);

        await EditOtherVolumeAsync(cut);

        uploadAnswer.SetResult(new HttpResponseMessage(HttpStatusCode.Created));

        await WaitForRequestAsync(commandRequested);
        await FlushAsync(cut);

        AssertOtherVolumeIsEdited(cut);

        var command = GetSentCommand<SetVolumeCoverCommand>();

        commandAnswer.SetResult(_collection.CreateResponse([command], _ => null));

        await upload;

        AssertOtherVolumeIsEdited(cut);
        Assert.Equal((_volume.Id, 4, GetCoverId(Assert.Single(Uploads))), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Single(_collection.SentCommands);
    }

    /// <summary>
    /// A cover that could not be uploaded or assigned is not reported on the page of another volume: a refusal is kept for the notice, and
    /// everything else is sent again
    /// </summary>
    /// <param name="statusCode">Status code of the answer to the upload; the answer to the command is lost if the cover is stored</param>
    /// <param name="expectedCommands">Expected number of commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, 0)]
    [InlineData(HttpStatusCode.InternalServerError, 0)]
    [InlineData(HttpStatusCode.Created, 1)]
    public async Task FailedCoverForOtherVolumeIsIgnored(HttpStatusCode statusCode, int expectedCommands)
    {
        var (uploadRequested, answer) = DelayUpload();

        var cut = await RenderPageAsync();

        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var upload = StartUpload(cut);

        await WaitForRequestAsync(uploadRequested);

        await EditOtherVolumeAsync(cut);

        answer.SetResult(new HttpResponseMessage(statusCode));

        await upload;

        AssertOtherVolumeIsEdited(cut);
        Assert.Equal(expectedCommands, _collection.SentCommands.Count);

        if (statusCode == HttpStatusCode.RequestEntityTooLarge)
        {
            Assert.Equal(OutboxRefusalReason.CoverTooLarge, Assert.Single(Store.Refusals).Reason);

            return;
        }

        Assert.Empty(Store.Refusals);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        _collection.StubCommands(_ => null);

        await ReconnectAsync();

        Assert.Equal(statusCode == HttpStatusCode.Created ? 1 : 2, Uploads.Count);
        Assert.Single(_collection.SentCommands.SelectMany(commands => commands).Distinct());
        Assert.Equal(GetCoverId(Uploads[0]), Store.FindVolume(_volume.Id)?.CoverImageId);
        AssertOtherVolumeIsEdited(cut);
    }

    /// <summary>
    /// While a cover is uploaded, nothing else can be changed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningUploadBlocksFurtherChanges()
    {
        var (uploadRequested, answer) = DelayUpload();

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut);

        cut.WaitForAssertion(() => Assert.True(cut.Find("fieldset").HasAttribute("disabled")));

        await WaitForRequestAsync(uploadRequested);

        await FindButton(cut, "Received").ClickAsync();

        Assert.Empty(_collection.SentCommands);

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.Created));

        await upload;

        GetSentCommand<SetVolumeCoverCommand>();
        AssertEnabled(cut);
    }

    /// <summary>
    /// A file that cannot be a cover is reported and not assigned; an obvious one, or a large one the browser cannot read as an image, is not even sent
    /// </summary>
    /// <param name="size">Size of the file</param>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expectedUploads">Expected number of requests</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(CoverLimits.MaxImageSize + 1, "image/jpeg", HttpStatusCode.Created, 0)]
    [InlineData(5, "", HttpStatusCode.Created, 0)]
    [InlineData(CoverLimits.MaxImageSize, "image/jpeg", HttpStatusCode.RequestEntityTooLarge, 1)]
    [InlineData(5, "text/plain", HttpStatusCode.UnsupportedMediaType, 1)]
    public async Task RefusedCoverIsNotAssigned(int size, string contentType, HttpStatusCode statusCode, int expectedUploads)
    {
        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(statusCode));
        JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true).SetResult(null);

        var cut = await RenderPageAsync();

        ChooseCover(cut, new byte[size], contentType);

        AssertProblem(cut, CoverRefusedText);
        AssertEnabled(cut);
        Assert.Equal(expectedUploads, Uploads.Count);
        Assert.Empty(_collection.SentCommands);

        // The page has shown the refusal, so the notice does not repeat it.
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// While an upload fails, the page shows the previous cover with a hint and can be used. The same image is uploaded again later, and the
    /// cover is then assigned
    /// </summary>
    /// <param name="isAnswered">Whether the server answers with an error instead of not answering</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedUploadIsRepeated(bool isAnswered)
    {
        var previousCoverId = Guid.CreateVersion7();

        _collection.Store(_volume with
                                  {
                                      CoverImageId = previousCoverId
                                  });
        Server.RespondToPrefix(HttpMethod.Put,
                               CoversPath,
                               _ => isAnswered
                                        ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                                        : throw new HttpRequestException("The server cannot be reached."));

        var cut = await RenderPageAsync();

        ChooseCover(cut);

        cut.WaitForAssertion(() => AssertEnabled(cut));
        AssertNoProblem(cut);
        Assert.Equal(CoverWaitingText, cut.Find(CoverWaitingSelector).TextContent);
        Assert.Equal($"api/covers/{previousCoverId}", cut.Find("img").GetAttribute("src"));
        Assert.Empty(_collection.SentCommands);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));

        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal(2, Uploads.Count);
        Assert.Equal(Uploads[0].Path, Uploads[1].Path);
        Assert.Equal(GetCoverId(Uploads[0]), GetSentCommand<SetVolumeCoverCommand>().CoverImageId);

        cut.WaitForAssertion(() => Assert.Equal($"api/covers/{GetCoverId(Uploads[0])}", cut.Find("img").GetAttribute("src")));
        Assert.Empty(cut.FindAll(CoverWaitingSelector));
    }

    /// <summary>
    /// The hint about a waiting cover moves the buttons below it, so they are locked for a moment when it appears or disappears
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task HintAboutCoverLocksButtons()
    {
        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var cut = await RenderPageAsync();

        ChooseCover(cut);

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(CoverWaitingSelector)));
        Assert.True(FindButton(cut, "Wishlist").HasAttribute("disabled"));

        await WaitForUnlockAsync(cut);

        Assert.False(FindButton(cut, "Wishlist").HasAttribute("disabled"));
    }

    /// <summary>
    /// If the server refuses a cover after the user has left the page or opened another volume, the refusal is kept for the notice, which names the
    /// volume and the reason
    /// </summary>
    /// <param name="isOtherVolume">Whether another volume is opened; otherwise the page is left</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefusalAfterLeavingPageIsReported(bool isOtherVolume)
    {
        var (uploadRequested, answer) = DelayUpload();

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut);

        await WaitForRequestAsync(uploadRequested);

        if (isOtherVolume)
        {
            await EditOtherVolumeAsync(cut);
        }
        else
        {
            await DisposeComponentsAsync();
        }

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.UnsupportedMediaType));

        await upload;

        AssertRefusal(OutboxRefusalReason.CoverUnsupported, "The cover was not accepted because the file is not a JPEG, PNG or WebP image.");
        Assert.Single(Uploads);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// Leaving the page while a large photo is being prepared can make reading it fail. Nothing was sent, but the user is told about it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreadableCoverAfterLeavingPageIsReported()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scaling = JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction,
                                               _ =>
                                               {
                                                   requested.TrySetResult();

                                                   return true;
                                               });

        var cut = await RenderPageAsync();
        var upload = StartUpload(cut, new byte[CoverLimits.MaxImageSize + 1], "image/jpeg");

        await WaitForRequestAsync(requested.Task);
        await DisposeComponentsAsync();

        scaling.SetResult(null);

        await upload;

        AssertRefusal(OutboxRefusalReason.CoverUnreadable, "The cover was not saved because the image could not be read");
        Assert.Empty(Uploads);
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A volume is deleted only after a confirmation, which then opens its series
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task VolumeIsDeletedAfterConfirmation()
    {
        var cut = await RenderPageAsync();
        var title = cut.Find("h1").TextContent;

        ClickButton(cut, "Delete volume");

        Assert.Contains($"Delete \"{title}\"? This cannot be undone.", cut.Find("fieldset").TextContent, StringComparison.Ordinal);
        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete volume").ClickAsync();

        var command = GetSentCommand<DeleteVolumeCommand>();

        Assert.Equal((_volume.Id, 4), (command.EntityId, command.BaseVersion));
        Assert.EndsWith($"/series/{_series.Id}", Navigation.Uri, StringComparison.Ordinal);
    }

    /// <summary>
    /// The confirmation mentions the order items that are deleted with the volume, in every state
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionMentionsOrderItems()
    {
        var first = SyncTestData.CreateOrder();
        var second = SyncTestData.CreateOrder();

        _collection.Store(first,
                          second,
                          SyncTestData.CreateOrderItem(first.Id, _volume.Id),
                          SyncTestData.CreateOrderItem(first.Id, _other.Id),
                          SyncTestData.CreateOrderItem(second.Id, _volume.Id) with
                                                                              {
                                                                                  IsCancelled = true
                                                                              });

        var cut = await RenderPageAsync();
        var title = cut.Find("h1").TextContent;

        ClickButton(cut, "Delete volume");

        Assert.Equal([$"Delete \"{title}\"? This cannot be undone.", "This also deletes order items (2). The orders stay, but without these items and their prices."],
                     cut.FindComponent<DeleteVolumeConfirmation>().FindAll("p").Select(element => element.TextContent));
    }

    /// <summary>
    /// The confirmation does not mention order items if the volume has none, even if another volume has one
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionDoesNotMentionOrderItemsOfOtherVolume()
    {
        var order = SyncTestData.CreateOrder();

        _collection.Store(order,
                          SyncTestData.CreateOrderItem(order.Id, _other.Id),
                          SyncTestData.CreateOrderItem(order.Id, _volume.Id) with
                                                                             {
                                                                                 IsDeleted = true
                                                                             });

        var cut = await RenderPageAsync();
        var title = cut.Find("h1").TextContent;

        ClickButton(cut, "Delete volume");

        Assert.Equal([$"Delete \"{title}\"? This cannot be undone."],
                     cut.FindComponent<DeleteVolumeConfirmation>().FindAll("p").Select(element => element.TextContent));
    }

    /// <summary>
    /// The volume is hidden before the server has confirmed its deletion, which must not be reported as a missing volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningDeletionShowsLoadingIndicator()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var cut = await RenderPageAsync();

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        ClickButton(cut, "Delete volume");
        await WaitForUnlockAsync(cut);

        var click = FindButton(cut, "Delete volume").ClickAsync();

        cut.WaitForAssertion(() => Assert.Single(cut.FindComponents<LoadingIndicator>()));
        Assert.DoesNotContain("This volume is not part of the collection.", cut.Markup, StringComparison.Ordinal);

        answer.SetResult(_collection.CreateResponse(_collection.SentCommands[^1], _ => null));

        await click;

        Assert.EndsWith($"/series/{_series.Id}", Navigation.Uri, StringComparison.Ordinal);
    }

    /// <summary>
    /// The confirmation can be closed without deleting the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DeletionCanBeCancelled()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete volume");
        ClickButton(cut, "Cancel");

        FindButton(cut, "Edit volume");
        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// A change the server did not answer counts as done and does not block others. The same command is sent again later
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredChangeIsSentAgain()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        await FindButton(cut, "Wishlist").ClickAsync();

        cut.WaitForAssertion(() => AssertEnabled(cut));
        Assert.Equal("true", FindButton(cut, "Wishlist").GetAttribute("aria-pressed"));
        Assert.DoesNotContain("Try again", cut.Markup, StringComparison.Ordinal);
        AssertNoProblem(cut);

        _collection.StubCommands(_ => null);

        await ReconnectAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal("true", FindButton(cut, "Wishlist").GetAttribute("aria-pressed"));
    }

    /// <summary>
    /// If the answer to a deletion is lost, but the collection already shows it, there is nothing to repeat
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOpensSeries()
    {
        _collection.LoseAnswers();

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete volume");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete volume").ClickAsync();

        GetSentCommand<DeleteVolumeCommand>();
        Assert.EndsWith($"/series/{_series.Id}", Navigation.Uri, StringComparison.Ordinal);
    }

    /// <summary>
    /// A deletion the server did not answer counts as done: the page opens the series, and the same command is sent again later
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredDeletionOfStoredVolumeOpensSeries()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete volume");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete volume").ClickAsync();

        cut.WaitForAssertion(() => Assert.EndsWith($"/series/{_series.Id}", Navigation.Uri, StringComparison.Ordinal));
        Assert.Null(Store.FindVolume(_volume.Id));

        _collection.StubCommands(_ => null);

        await ReconnectAsync();

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.IsType<DeleteVolumeCommand>(Assert.Single(_collection.SentCommands[1]));
        Assert.Null(Store.FindVolume(_volume.Id));
    }

    /// <summary>
    /// If the server rejects a deletion, the volume still exists, so the page stays and reports it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedDeletionIsReported()
    {
        _collection.StubCommands(_ => SyncCommandError.Invalid);

        var cut = await RenderPageAsync();
        var address = Navigation.Uri;

        ClickButton(cut, "Delete volume");
        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Delete volume").ClickAsync();

        GetSentCommand<DeleteVolumeCommand>();
        AssertProblem(cut, NotSavedText);
        Assert.Single(cut.FindAll(".media-summary"));
        AssertEnabled(cut);
        Assert.Equal(address, Navigation.Uri);
    }

    /// <summary>
    /// The page can appear under the finger that tapped a volume, so a double tap must not change its status
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapThatOpensPageDoesNotChangeStatus()
    {
        await PullAsync();

        var cut = Render<VolumeDetailPage>(parameters => parameters.Add(page => page.Id, _volume.Id));

        Assert.True(FindButton(cut, "Received").HasAttribute("disabled"));

        await FindButton(cut, "Received").ClickAsync();

        Assert.Empty(_collection.SentCommands);

        await WaitForUnlockAsync(cut);
        await FindButton(cut, "Received").ClickAsync();

        GetSentCommand<SetVolumeStatusCommand>();
    }

    /// <summary>
    /// The confirmation can appear under the finger that asked for the deletion, so a double tap must not delete the volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DoubleTapDoesNotDeleteVolume()
    {
        var cut = await RenderPageAsync();

        ClickButton(cut, "Delete volume");

        Assert.True(FindButton(cut, "Delete volume").HasAttribute("disabled"));

        await FindButton(cut, "Delete volume").ClickAsync();

        Assert.Empty(_collection.SentCommands);
    }

    /// <summary>
    /// Showing another volume closes the form and removes the problem
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OtherVolumeResetsPage()
    {
        _collection.StubCommands(_ => SyncCommandError.DuplicateIsbn);

        var cut = await RenderPageAsync();

        ClickButton(cut, "Edit volume");
        await WaitForUnlockAsync(cut);
        await cut.Find("form").SubmitAsync();

        AssertProblem(cut, DuplicateIsbnText);
        Assert.Single(cut.FindAll("form"));

        ShowVolume(cut, _other);

        Assert.Equal("Volume 7", cut.Find("h1").TextContent);
        Assert.Empty(cut.FindAll("form"));
        AssertNoProblem(cut);
        AssertEnabled(cut);
    }

    /// <summary>
    /// The outcome of a request does not change the page if another volume is shown by now
    /// </summary>
    /// <param name="isAnswered">Whether the server answers the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OutcomeForOtherVolumeIsIgnored(bool isAnswered)
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var cut = await RenderPageAsync();
        var address = Navigation.Uri;

        Server.RespondAsync(HttpMethod.Post, CollectionServerStub.CommandsPath, _ => answer.Task);

        ClickButton(cut, "Delete volume");
        await WaitForUnlockAsync(cut);

        var click = FindButton(cut, "Delete volume").ClickAsync();

        cut.WaitForAssertion(() => Assert.Single(_collection.SentCommands));

        await EditOtherVolumeAsync(cut);

        if (isAnswered)
        {
            answer.SetResult(_collection.CreateResponse(_collection.SentCommands[^1], _ => null));
        }
        else
        {
            answer.SetException(new HttpRequestException("The answer is lost."));
        }

        await click;

        AssertOtherVolumeIsEdited(cut);
        Assert.Equal(address, Navigation.Uri);
    }

    /// <summary>
    /// The end of a request for another volume does not allow changes while the request for the volume shown by now is still running
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EndOfRequestForOtherVolumeKeepsChangesBlocked()
    {
        var (commandRequested, commandAnswer) = DelayCommands();
        var (uploadRequested, uploadAnswer) = DelayUpload();

        var cut = await RenderPageAsync();
        var click = FindButton(cut, "Received").ClickAsync();

        await WaitForRequestAsync(commandRequested);

        ShowVolume(cut, _other);
        AssertEnabled(cut);

        // Commands wait for earlier ones, but an upload does not, so it is still running when the command is answered.
        var upload = StartUpload(cut);

        await WaitForRequestAsync(uploadRequested);

        commandAnswer.SetResult(_collection.CreateResponse(_collection.SentCommands[0], _ => null));

        await click;
        await FlushAsync(cut);

        Assert.True(cut.Find("fieldset").HasAttribute("disabled"));

        uploadAnswer.SetResult(new HttpResponseMessage(HttpStatusCode.RequestEntityTooLarge));

        await upload;

        AssertProblem(cut, CoverRefusedText);
        AssertEnabled(cut);
    }

    /// <summary>
    /// Formats a date the way the page shows it
    /// </summary>
    /// <param name="date">Date</param>
    /// <returns>The formatted date</returns>
    private static string FormatDate(DateOnly date)
    {
        return CultureFormatting.FormatDate(date, CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Gets the shown values
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>Number, label, ISBN, release date and list price</returns>
    private static IReadOnlyList<string> GetValues(IRenderedComponent<VolumeDetailPage> cut)
    {
        return cut.FindAll(".volume-values dd")
                  .Select(element => element.TextContent)
                  .ToList();
    }

    /// <summary>
    /// Gets which buttons of the statuses are pressed
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The values of the attributes in the order of the buttons</returns>
    private static IReadOnlyList<string?> GetPressedStatuses(IRenderedComponent<VolumeDetailPage> cut)
    {
        return cut.FindAll(".volume-status-buttons button")
                  .Select(button => button.GetAttribute("aria-pressed"))
                  .ToList();
    }

    /// <summary>
    /// Gets the listed read states
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The names of the users with their read states</returns>
    private static IReadOnlyList<(string? Name, string? State)> GetReadStates(IRenderedComponent<VolumeDetailPage> cut)
    {
        return cut.FindAll(".read-state-list li")
                  .Select(item => (item.QuerySelector(".read-state-list__name")?.TextContent, item.QuerySelector(".read-state-list__state")?.TextContent))
                  .ToList();
    }

    /// <summary>
    /// Gets which buttons of the read state are pressed
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The values of the attributes in the order of the buttons</returns>
    private static IReadOnlyList<string?> GetPressedReadStates(IRenderedComponent<VolumeDetailPage> cut)
    {
        return cut.FindAll(".read-state-buttons button")
                  .Select(button => button.GetAttribute("aria-pressed"))
                  .ToList();
    }

    /// <summary>
    /// Gets the identifier under which a cover was uploaded
    /// </summary>
    /// <param name="upload">Request</param>
    /// <returns>The identifier</returns>
    private static Guid? GetCoverId(RecordedRequest upload)
    {
        return Guid.Parse(upload.Path[CoversPath.Length..]);
    }

    /// <summary>
    /// Finds the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<VolumeDetailPage> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent.Trim() == text);
    }

    /// <summary>
    /// Clicks the only button of the page with a text
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="text">Text</param>
    private static void ClickButton(IRenderedComponent<VolumeDetailPage> cut, string text)
    {
        FindButton(cut, text).Click();
    }

    /// <summary>
    /// Shows another volume without leaving the page
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="volume">Volume</param>
    private static void ShowVolume(IRenderedComponent<VolumeDetailPage> cut, VolumeDto volume)
    {
        cut.Render(parameters => parameters.Add(page => page.Id, volume.Id));
    }

    /// <summary>
    /// Chooses an image as cover and waits until it is saved or refused
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void ChooseCover(IRenderedComponent<VolumeDetailPage> cut)
    {
        ChooseCover(cut, _image, "image/jpeg");
    }

    /// <summary>
    /// Chooses a file as cover and waits until it is saved or refused
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="content">Content of the file</param>
    /// <param name="contentType">Content type reported by the browser</param>
    private static void ChooseCover(IRenderedComponent<VolumeDetailPage> cut, byte[] content, string contentType)
    {
        cut.FindComponent<InputFile>()
           .UploadFiles(InputFileContent.CreateFromBinary(content, "cover.jpg", contentType: contentType));
    }

    /// <summary>
    /// Chooses an image as cover without waiting for the outcome
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> that ends when the page has finished the change</returns>
    private static Task StartUpload(IRenderedComponent<VolumeDetailPage> cut)
    {
        return StartUpload(cut, _image, "image/jpeg");
    }

    /// <summary>
    /// Chooses a file as cover without waiting for the outcome
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="content">Content of the file</param>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns>A <see cref="Task"/> that ends when the page has finished the change</returns>
    private static Task StartUpload(IRenderedComponent<VolumeDetailPage> cut, byte[] content, string contentType)
    {
        // The method of the test library blocks until the page has handled the event completely.
        return Task.Run(() => ChooseCover(cut, content, contentType), Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Waits until the server or the browser has received a request, and fails instead of waiting forever if it is not sent
    /// </summary>
    /// <param name="requested">Task that ends when the request has been received</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task WaitForRequestAsync(Task requested)
    {
        return requested.WaitAsync(_requestTimeout, Xunit.TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Waits until the page has finished everything that has already been triggered
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static Task FlushAsync(IRenderedComponent<VolumeDetailPage> cut)
    {
        // The page continues on its dispatcher, which processes the calls in their order.
        return cut.InvokeAsync(() =>
                               {
                               });
    }

    /// <summary>
    /// Asserts the text describing why the last change did not succeed
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="expected">Expected text</param>
    private static void AssertProblem(IRenderedComponent<VolumeDetailPage> cut, string expected)
    {
        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("#volume-detail-problem").TextContent));
    }

    /// <summary>
    /// Asserts that no problem is shown
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertNoProblem(IRenderedComponent<VolumeDetailPage> cut)
    {
        Assert.Empty(cut.FindAll("#volume-detail-problem"));
    }

    /// <summary>
    /// Asserts that a new change can be made
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertEnabled(IRenderedComponent<VolumeDetailPage> cut)
    {
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// Asserts that the page still shows what <see cref="EditOtherVolumeAsync"/> has left behind
    /// </summary>
    /// <param name="cut">Rendered page</param>
    private static void AssertOtherVolumeIsEdited(IRenderedComponent<VolumeDetailPage> cut)
    {
        Assert.Equal("Volume 7", cut.Find("h1").TextContent);
        Assert.Equal("Entered", cut.Find("#volume-form-label").GetAttribute("value"));
        Assert.False(FindButton(cut, "Save").HasAttribute("disabled"));
        AssertNoProblem(cut);
        AssertEnabled(cut);
    }

    /// <summary>
    /// Lets the upload of covers wait for its answer
    /// </summary>
    /// <returns>A <see cref="Task"/> that ends when the server has received an upload, and the answer</returns>
    private (Task Requested, TaskCompletionSource<HttpResponseMessage> Answer) DelayUpload()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        Server.RespondToPrefixAsync(HttpMethod.Put,
                                    CoversPath,
                                    _ =>
                                    {
                                        requested.TrySetResult();

                                        return answer.Task;
                                    });

        return (requested.Task, answer);
    }

    /// <summary>
    /// Lets commands wait for their answer
    /// </summary>
    /// <returns>A <see cref="Task"/> that ends when the server has received commands, and the answer</returns>
    private (Task Requested, TaskCompletionSource<HttpResponseMessage> Answer) DelayCommands()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            _ =>
                            {
                                requested.TrySetResult();

                                return answer.Task;
                            });

        return (requested.Task, answer);
    }

    /// <summary>
    /// Asserts that one refusal is kept and that the notice names the volume and the reason
    /// </summary>
    /// <param name="reason">Expected reason</param>
    /// <param name="text">Start of the expected text</param>
    private void AssertRefusal(OutboxRefusalReason reason, string text)
    {
        var refusal = Assert.Single(Store.Refusals);

        Assert.Equal((_volume.Id, reason), (refusal.Command?.EntityId, refusal.Reason));

        var entry = Assert.Single(Render<OutboxNotice>().FindAll("li"));

        Assert.Equal($"Cover of Series – Volume {VolumeText.FormatNumber(2.5m, CultureInfo.CurrentCulture)}", entry.QuerySelector("a")?.TextContent);
        Assert.Contains(text, entry.TextContent, StringComparison.Ordinal);
    }

    /// <summary>
    /// Shows another volume and enters a label for it without saving it
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task EditOtherVolumeAsync(IRenderedComponent<VolumeDetailPage> cut)
    {
        ShowVolume(cut, _other);
        AssertEnabled(cut);
        ClickButton(cut, "Edit volume");
        cut.Find("#volume-form-label").Change("Entered");

        await WaitForUnlockAsync(cut);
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
    /// Stores two users who have read the volume according to AniList, of whom the first is signed in
    /// </summary>
    /// <returns>The signed-in user</returns>
    private UserDto StoreUsersWithProgress()
    {
        var user = SyncTestData.CreateUser("Alice", 1);
        var other = SyncTestData.CreateUser("Bob", 2);

        foreach (var reader in new[] { user, other })
        {
            _collection.Store(reader,
                              SyncTestData.CreateReadingProgress(reader.Id) with
                                                                            {
                                                                                ProgressVolumes = 3
                                                                            });
        }

        Server.Respond(HttpMethod.Get,
                       "/api/account/me",
                       HttpStatusCode.OK,
                       new CurrentUserResponse
                       {
                           Id = user.Id,
                           DisplayName = user.DisplayName,
                           Culture = "en"
                       });

        return user;
    }

    /// <summary>
    /// Lets the time pass for which commands are locked
    /// </summary>
    /// <param name="cut">Rendered page, on which no button is disabled for another reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WaitForUnlockAsync(IRenderedComponent<VolumeDetailPage> cut)
    {
        await cut.InvokeAsync(() => _timeProvider.Advance(_lockDuration));
        await FlushAsync(cut);

        Assert.DoesNotContain(cut.FindAll("button"), button => button.HasAttribute("disabled"));
    }

    /// <summary>
    /// Raises the event of the scanner and waits until commands can be sent
    /// </summary>
    /// <param name="cut">Rendered page with the open scanner</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ScanIsbnAsync(IRenderedComponent<VolumeDetailPage> cut, string isbn)
    {
        await cut.InvokeAsync(() => cut.FindComponent<BarcodeScanner>().Instance.OnIsbnScanned.InvokeAsync(isbn));
        await WaitForUnlockAsync(cut);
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
    /// Loads the collection, opens the page of the volume and waits until commands can be sent
    /// </summary>
    /// <returns>The rendered page</returns>
    private async Task<IRenderedComponent<VolumeDetailPage>> RenderPageAsync()
    {
        await PullAsync();

        var cut = Render<VolumeDetailPage>(parameters => parameters.Add(page => page.Id, _volume.Id));

        await WaitForUnlockAsync(cut);

        return cut;
    }

    #endregion // Methods
}