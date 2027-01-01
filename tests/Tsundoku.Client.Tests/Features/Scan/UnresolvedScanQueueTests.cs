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
public sealed class UnresolvedScanQueueTests : ClientTestContext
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
    /// Initializes a new instance of the <see cref="UnresolvedScanQueueTests"/> class
    /// </summary>
    public UnresolvedScanQueueTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);

        _collection = new CollectionServerStub(Server);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Queue under test
    /// </summary>
    private UnresolvedScanQueue Queue => Services.GetRequiredService<UnresolvedScanQueue>();

    /// <summary>
    /// Store the queue reads from
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    /// <summary>
    /// States of all entries, starting with the newest
    /// </summary>
    private IEnumerable<(string Isbn, UnresolvedScanState State)> States => UnresolvedScanOverview.Create(Store, Queue).Select(entry => (entry.Isbn, entry.State));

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

        Queue.Record(Isbn);
        Queue.Record(Isbn);

        Assert.Equal([(Isbn, UnresolvedScanState.Sending)], States);

        answer.SetResult();

        await Queue.WaitUntilSentAsync(Isbn);

        Queue.Record(Isbn);

        var command = Assert.IsType<CreateUnresolvedScanCommand>(Assert.Single(Assert.Single(_collection.SentCommands)));

        Assert.Equal((Isbn, _timeProvider.GetUtcNow(), 0L), (command.Isbn, command.ScannedAt, command.BaseVersion));
        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
        Assert.Empty(Queue.Entries);
    }

    /// <summary>
    /// Scans the server did not answer are kept and sent again with the same commands in one request when the connection returns
    /// </summary>
    [Fact]
    public void UnansweredScansAreSentAgainWhenConnectionReturns()
    {
        FailServer();
        Connectivity(false);

        Queue.Record(Isbn);

        _timeProvider.Advance(TimeSpan.FromMinutes(1));

        Queue.Record(OtherIsbn);

        Assert.Equal([(OtherIsbn, UnresolvedScanState.NotSent), (Isbn, UnresolvedScanState.NotSent)], States);

        var sent = _collection.SentCommands.SelectMany(commands => commands).ToList();

        RestoreServer();
        Connectivity(true);

        Assert.Equal(sent, _collection.SentCommands[^1]);
        Assert.Equal(3, _collection.SentCommands.Count);
        Assert.Equal([(OtherIsbn, UnresolvedScanState.Stored), (Isbn, UnresolvedScanState.Stored)], States);
    }

    /// <summary>
    /// "Try again" repeats the same command, and not while the last request is unanswered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredScanIsRepeatedWithSameCommand()
    {
        FailServer();

        Queue.Record(Isbn);

        _collection.StubChanges();

        var answer = HoldAnswers();

        Queue.Retry(Isbn);
        Queue.Retry(Isbn);
        Connectivity(false);
        Connectivity(true);

        Assert.Equal(2, _collection.SentCommands.Count);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);

        answer.SetResult();

        await Queue.WaitUntilSentAsync(Isbn);

        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
        Assert.Equal(2, _collection.SentCommands.Count);
    }

    /// <summary>
    /// A scan whose answer is lost is not kept once a pull shows that it is stored, also if only a later one succeeds
    /// </summary>
    /// <param name="isPullFailing">Whether the pull after the request fails</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StoredScanWithLostAnswerIsNotKept(bool isPullFailing)
    {
        _collection.LoseAnswers();

        if (isPullFailing)
        {
            FailPulls();
        }

        Queue.Record(Isbn);

        Assert.Equal([(Isbn, isPullFailing ? UnresolvedScanState.NotSent : UnresolvedScanState.Stored)], States);

        RestoreServer();

        await Services.GetRequiredService<SyncService>().PullAsync();

        Connectivity(false);
        Connectivity(true);

        Assert.Equal([(Isbn, UnresolvedScanState.Stored)], States);
        Assert.Empty(Queue.Entries);
        Assert.Single(_collection.SentCommands);
    }

    /// <summary>
    /// A rejected scan stays visible and is not sent when the connection returns. "Try again" sends a new command with the time of the scan
    /// </summary>
    [Fact]
    public void RejectedScanIsReplacedOnRetry()
    {
        _collection.StubCommands(_ => SyncCommandError.NotFound);

        Queue.Record(Isbn);
        Connectivity(false);
        Connectivity(true);

        Assert.Equal([(Isbn, UnresolvedScanState.NotStored)], States);
        Assert.Single(_collection.SentCommands);

        RestoreServer();

        _timeProvider.Advance(TimeSpan.FromHours(1));

        Queue.Retry(Isbn);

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

        await Queue.DismissAsync(Isbn);

        Assert.Equal(new[] { first.Id, second.Id }.Order(), Assert.Single(_collection.SentCommands).Select(command => Assert.IsType<DismissUnresolvedScanCommand>(command).EntityId).Order());
        Assert.Equal([(OtherIsbn, UnresolvedScanState.Stored)], States);
    }

    /// <summary>
    /// A scan that is not stored is dismissed without a request
    /// </summary>
    /// <param name="isRejected">Whether the server has rejected the scan instead of not answering</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScanThatIsNotStoredIsOnlyRemoved(bool isRejected)
    {
        if (isRejected)
        {
            _collection.StubCommands(_ => SyncCommandError.NotFound);
        }
        else
        {
            FailServer();
        }

        Queue.Record(Isbn);

        await Queue.DismissAsync(Isbn);

        Assert.Single(_collection.SentCommands);
        Assert.Empty(States);

        Connectivity(false);
        Connectivity(true);

        Assert.Single(_collection.SentCommands);
    }

    /// <summary>
    /// A failed dismissal is reported, and the next attempt sends a new command
    /// </summary>
    /// <param name="isRejected">Whether the server rejects the command instead of not answering</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedDismissalIsReported(bool isRejected)
    {
        await LoadAsync(SyncTestData.CreateUnresolvedScan(Isbn));

        if (isRejected)
        {
            _collection.StubCommands(_ => SyncCommandError.NotFound);
        }
        else
        {
            FailServer();
        }

        await Queue.DismissAsync(Isbn);

        Assert.Equal((UnresolvedScanState.Stored, UnresolvedScanProblem.DismissFailed), (FindEntry(Isbn)?.State, FindEntry(Isbn)?.Problem));

        RestoreServer();

        await Queue.DismissAsync(Isbn);

        Assert.Empty(States);
        Assert.Empty(Queue.Entries);
        Assert.NotEqual(_collection.SentCommands[0][0].CommandId, _collection.SentCommands[1][0].CommandId);
    }

    /// <summary>
    /// The commands that resolve an ISBN include the scan that is not stored yet, which is given up after the answer
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnansweredScanIsResolvedWithOtherScans()
    {
        var volume = CreateVolume();
        var stored = SyncTestData.CreateUnresolvedScan(Isbn);

        FailServer();

        Queue.Record(Isbn);

        RestoreServer();

        await LoadAsync(volume, stored);

        var create = Assert.Single(Assert.Single(_collection.SentCommands));

        await Queue.ResolveAsync(Isbn, volume.Id);

        var commands = _collection.SentCommands[^1];

        Assert.Equal(3, commands.Count);
        Assert.Equal(create, commands[0]);
        Assert.Equal([(create.EntityId, volume.Id), (stored.Id, volume.Id)],
                     commands.Skip(1).Cast<ResolveUnresolvedScanCommand>().Select(command => (command.EntityId, command.VolumeId)));
        Assert.Empty(States);
        Assert.Empty(Queue.Entries);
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

        Queue.Record(Isbn);

        await LoadAsync(volume);

        Assert.Empty(Queue.CreateResolveCommands(Isbn, volume.Id));

        await Queue.ResolveAsync(Isbn, volume.Id);

        Assert.Single(_collection.SentCommands);
        Assert.Empty(States);
    }

    /// <summary>
    /// If the server does not answer or rejects the commands, the scans stay open and say so
    /// </summary>
    /// <param name="isRejected">Whether the server rejects the command instead of not answering</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedResolutionKeepsScans(bool isRejected)
    {
        var volume = CreateVolume();

        await LoadAsync(volume, SyncTestData.CreateUnresolvedScan(Isbn));

        if (isRejected)
        {
            _collection.StubCommands(_ => SyncCommandError.IsbnMismatch);
        }
        else
        {
            FailServer();
        }

        await Queue.ResolveAsync(Isbn, volume.Id);

        Assert.Equal((UnresolvedScanState.Stored, UnresolvedScanProblem.ResolveFailed), (FindEntry(Isbn)?.State, FindEntry(Isbn)?.Problem));

        RestoreServer();

        await Queue.ResolveAsync(Isbn, volume.Id);

        Assert.Empty(States);
        Assert.Empty(Queue.Entries);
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
        return UnresolvedScanOverview.Find(Store, Queue, isbn);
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
        // The queue observes the connection from its creation on.
        Assert.NotNull(Queue);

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