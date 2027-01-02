using System.Net;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the local state of unresolved scans
/// </summary>
public sealed class UnresolvedScanTrackerTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Scanned ISBN
    /// </summary>
    private const string Isbn = SyncTestData.Isbn;

    /// <summary>
    /// Another scanned ISBN
    /// </summary>
    private const string OtherIsbn = "9783770457007";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock, which only moves when a test moves it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Collection on the stubbed server
    /// </summary>
    private readonly CollectionServerStub _collection;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnresolvedScanTrackerTests"/> class
    /// </summary>
    public UnresolvedScanTrackerTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _collection = new CollectionServerStub(Server);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Tracker under test
    /// </summary>
    private UnresolvedScanTracker Tracker => Services.GetRequiredService<UnresolvedScanTracker>();

    /// <summary>
    /// Store the tracker reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    /// <summary>
    /// States of all entries, starting with the newest
    /// </summary>
    private IEnumerable<(string Isbn, UnresolvedScanState State)> States => UnresolvedScanOverview.Create(Store, Tracker).Select(entry => (entry.Isbn, entry.State));

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A scan is stored once with its time, and its state follows the request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanIsStoredOnce()
    {
        var answer = HoldAnswers();

        Tracker.Record(Isbn);
        Tracker.Record(Isbn);

        Assert.Equal([(Isbn, UnresolvedScanState.Sending)], States);

        answer.SetResult();

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Tracker.Record(Isbn);

        var command = Assert.IsType<CreateUnresolvedScanCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((Isbn, _timeProvider.GetUtcNow(), 0L), (command.Isbn, command.ScannedAt, command.BaseVersion));
        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
        Assert.Empty(Tracker.Entries);
    }

    /// <summary>
    /// Scans the server did not answer are kept and sent again with the same commands in one request when the connection returns
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredScansAreSentAgainWhenConnectionReturns()
    {
        FailServer();
        Connectivity(false);

        Tracker.Record(Isbn);

        _timeProvider.Advance(TimeSpan.FromMinutes(1));

        Tracker.Record(OtherIsbn);

        await Polling.UntilAsync(() => _collection.SentCommands.Count == 2);

        Assert.Equal([(OtherIsbn, UnresolvedScanState.NotSent), (Isbn, UnresolvedScanState.NotSent)], States);

        RestoreServer();
        Connectivity(true);

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal(3, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[1], _collection.SentCommands[2]);
        Assert.Equal([Isbn, OtherIsbn], _collection.SentCommands[2].Cast<CreateUnresolvedScanCommand>().Select(command => command.Isbn));
        Assert.Equal([(OtherIsbn, UnresolvedScanState.Stored), (Isbn, UnresolvedScanState.Stored)], States);
        Assert.Empty(Tracker.Entries);
    }

    /// <summary>
    /// A scan that is waiting to be sent counts as recorded: scanning the book again or "Try again" adds nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingScanIsNotRecordedAgain()
    {
        FailServer();

        Tracker.Record(Isbn);

        await Polling.UntilAsync(() => States.Single().State == UnresolvedScanState.NotSent);

        Tracker.Record(Isbn);
        Tracker.Retry(Isbn);

        Assert.Equal(1, Store.WaitingCount);
        Assert.Single(_collection.SentCommands);

        RestoreServer();

        _timeProvider.Advance(TimeSpan.FromSeconds(5));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
    }

    /// <summary>
    /// A scan whose answer is lost is sent again and answered as a duplicate, so that it is stored once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScanWithLostAnswerIsStoredOnce()
    {
        _collection.LoseAnswers();

        Tracker.Record(Isbn);

        await Polling.UntilAsync(() => States.Single().State == UnresolvedScanState.NotSent);

        RestoreServer();

        await Services.GetRequiredService<SyncService>().PullAsync();

        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
        Assert.Single(Store.GetUnresolvedScans());
        Assert.Empty(Tracker.Entries);
        Assert.Equal(2, _collection.SentCommands.Count);
    }

    /// <summary>
    /// A rejected scan stays visible and is not sent when the connection returns. "Try again" sends a new command with the time of the scan
    /// </summary>
    [Fact]
    public void RejectedScanIsReplacedOnRetry()
    {
        _collection.StubCommands(_ => SyncCommandError.NotFound);

        Tracker.Record(Isbn);
        Connectivity(false);
        Connectivity(true);

        Assert.Equal([(Isbn, UnresolvedScanState.NotStored)], States);
        Assert.Single(_collection.SentCommands);

        RestoreServer();

        _timeProvider.Advance(TimeSpan.FromHours(1));

        Tracker.Retry(Isbn);

        var commands = _collection.SentCommands.Select(request => Assert.IsType<CreateUnresolvedScanCommand>(Assert.Single(request))).ToList();

        Assert.Equal(2, commands.Count);
        Assert.NotEqual(commands[0].CommandId, commands[1].CommandId);
        Assert.NotEqual(commands[0].EntityId, commands[1].EntityId);
        Assert.Equal(commands[0].ScannedAt, commands[1].ScannedAt);
        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
    }

    /// <summary>
    /// All open scans of an ISBN are dismissed together, and the ones of other ISBNs stay
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AllScansOfIsbnAreDismissed()
    {
        var first = SyncTestData.CreateUnresolvedScan(Isbn, 2);
        var second = SyncTestData.CreateUnresolvedScan(Isbn, 4);

        await LoadAsync(first, second, SyncTestData.CreateUnresolvedScan(OtherIsbn, 3));

        Assert.Equal([Isbn, OtherIsbn], States.Select(entry => entry.Isbn));

        await Tracker.DismissAsync(Isbn);

        Assert.Equal(new[] { first.Id, second.Id }.Order(), Assert.Single(_collection.SentCommands).Select(command => Assert.IsType<DismissUnresolvedScanCommand>(command).EntityId).Order());
        Assert.Equal([(OtherIsbn, UnresolvedScanState.Stored)], States);
    }

    /// <summary>
    /// A rejected scan is dismissed without a request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedScanIsOnlyRemoved()
    {
        _collection.StubCommands(_ => SyncCommandError.NotFound);

        Tracker.Record(Isbn);

        await Polling.UntilAsync(() => Tracker.Entries.Count == 1);
        await Tracker.DismissAsync(Isbn);

        Assert.Single(_collection.SentCommands);
        Assert.Empty(States);
    }

    /// <summary>
    /// A scan that is waiting to be sent is dismissed at once. Both commands are sent in their order when the connection returns
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingScanIsDismissed()
    {
        FailServer();

        Tracker.Record(Isbn);

        await Polling.UntilAsync(() => States.Single().State == UnresolvedScanState.NotSent);

        var dismissal = Tracker.DismissAsync(Isbn);

        Assert.Empty(States);

        RestoreServer();
        Connectivity(false);
        Connectivity(true);

        await dismissal;

        Assert.Equal([typeof(CreateUnresolvedScanCommand), typeof(DismissUnresolvedScanCommand)], _collection.SentCommands[^1].Select(command => command.GetType()));
        Assert.Empty(Store.GetUnresolvedScans());
        Assert.Empty(Tracker.Entries);
    }

    /// <summary>
    /// A rejected dismissal is reported, and the next attempt sends a new command
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedDismissalIsReported()
    {
        await LoadAsync(SyncTestData.CreateUnresolvedScan(Isbn));

        _collection.StubCommands(_ => SyncCommandError.NotFound);

        await Tracker.DismissAsync(Isbn);

        Assert.Equal((UnresolvedScanState.Stored, UnresolvedScanProblem.DismissFailed), (FindEntry(Isbn)?.State, FindEntry(Isbn)?.Problem));

        RestoreServer();

        await Tracker.DismissAsync(Isbn);

        Assert.Empty(States);
        Assert.Empty(Tracker.Entries);
        Assert.NotEqual(_collection.SentCommands[0][0].CommandId, _collection.SentCommands[1][0].CommandId);
    }

    /// <summary>
    /// The scan that is waiting to be sent is resolved together with the stored ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WaitingScanIsResolvedWithOtherScans()
    {
        var volume = CreateVolume();
        var stored = SyncTestData.CreateUnresolvedScan(Isbn);

        _collection.Store(volume, stored);
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        Tracker.Record(Isbn);

        await Services.GetRequiredService<SyncService>().PullAsync();

        var create = Assert.Single(_collection.SentCommands[0]);
        var resolution = Tracker.ResolveAsync(Isbn, volume.Id);

        Assert.Empty(States);

        RestoreServer();
        Connectivity(false);
        Connectivity(true);

        await resolution;

        var commands = _collection.SentCommands[^1];

        Assert.Equal(3, commands.Count);
        Assert.Equal(create, commands[0]);
        Assert.Equal(new[] { (create.EntityId, volume.Id), (stored.Id, volume.Id) }.Order(),
                     commands.Skip(1).Cast<ResolveUnresolvedScanCommand>().Select(command => (command.EntityId, command.VolumeId)).Order());
        Assert.Empty(States);
        Assert.Empty(Tracker.Entries);
    }

    /// <summary>
    /// A rejected scan is not part of the commands, and is given up because the ISBN has a volume
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedScanIsGivenUpWhenResolved()
    {
        var volume = CreateVolume();

        _collection.StubCommands(_ => SyncCommandError.NotFound);

        Tracker.Record(Isbn);

        await LoadAsync(volume);

        await Tracker.ResolveAsync(Isbn, volume.Id);

        Assert.Single(_collection.SentCommands);
        Assert.Empty(States);
    }

    /// <summary>
    /// If the server rejects the commands, the scans stay open and say so
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedResolutionKeepsScans()
    {
        var volume = CreateVolume();

        await LoadAsync(volume, SyncTestData.CreateUnresolvedScan(Isbn));

        _collection.StubCommands(_ => SyncCommandError.IsbnMismatch);

        await Tracker.ResolveAsync(Isbn, volume.Id);

        Assert.Equal((UnresolvedScanState.Stored, UnresolvedScanProblem.ResolveFailed), (FindEntry(Isbn)?.State, FindEntry(Isbn)?.Problem));

        RestoreServer();

        await Tracker.ResolveAsync(Isbn, volume.Id);

        Assert.Empty(States);
        Assert.Empty(Tracker.Entries);
    }

    /// <summary>
    /// Creates a volume with the ISBN
    /// </summary>
    /// <returns>The volume</returns>
    private static VolumeDto CreateVolume()
    {
        return SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()), 1, Isbn);
    }

    /// <summary>
    /// Finds the entry of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry, or <see langword="null"/> if there is none</returns>
    private UnresolvedScanOverviewEntry? FindEntry(string isbn)
    {
        return UnresolvedScanOverview.Find(Store, Tracker, isbn);
    }

    /// <summary>
    /// Stores entities on the server and loads them
    /// </summary>
    /// <param name="entities">Entities</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync(params SyncEntityDto[] entities)
    {
        _collection.Store(entities);

        await Services.GetRequiredService<SyncService>().PullAsync();
    }

    /// <summary>
    /// Reports the connection of the device
    /// </summary>
    /// <param name="isOnline">Whether the device is online</param>
    private void Connectivity(bool isOnline)
    {
        Services.GetRequiredService<ConnectivityService>().OnConnectivityChanged(isOnline);
    }

    /// <summary>
    /// Lets all requests fail without reaching the server
    /// </summary>
    private void FailServer()
    {
        Server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        FailPulls();
    }

    /// <summary>
    /// Lets pulls fail
    /// </summary>
    private void FailPulls()
    {
        Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>
    /// Lets the server answer again
    /// </summary>
    private void RestoreServer()
    {
        _collection.StubCommands(_ => null);
        _collection.StubChanges();
    }

    /// <summary>
    /// Holds back the answers to commands
    /// </summary>
    /// <returns>Releases all answers</returns>
    private TaskCompletionSource HoldAnswers()
    {
        var answer = new TaskCompletionSource();

        Server.RespondAsync(HttpMethod.Post,
                            CollectionServerStub.CommandsPath,
                            async _ =>
                            {
                                var commands = _collection.SentCommands[^1];

                                await answer.Task;

                                return _collection.CreateResponse(commands, _ => null);
                            });

        return answer;
    }

    #endregion // Methods
}