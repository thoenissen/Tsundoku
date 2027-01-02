using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how unanswered changes are kept on the device, sent again and reported if they are refused
/// </summary>
public sealed class OutboxTests : IDisposable
{
    #region Fields

    /// <summary>
    /// Clock, which only moves when a test moves it
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Stubbed server
    /// </summary>
    private readonly StubHttpMessageHandler _server = new();

    /// <summary>
    /// Collection on the server
    /// </summary>
    private readonly CollectionServerStub _collection;

    /// <summary>
    /// Edition of the volumes
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Volume on the server
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Another volume on the server
    /// </summary>
    private readonly VolumeDto _other;

    /// <summary>
    /// Running app
    /// </summary>
    private ClientInstance _device;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OutboxTests"/> class
    /// </summary>
    public OutboxTests()
    {
        var series = SyncTestData.CreateSeries();

        _edition = SyncTestData.CreateEdition(series);
        _volume = SyncTestData.CreateVolume(_edition);
        _other = SyncTestData.CreateVolume(_edition, 2);
        _collection = new CollectionServerStub(_server);
        _collection.Store(series, _edition, _volume, _other);
        _device = new ClientInstance(_server, _timeProvider, new DeviceStorage());
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store of the running app
    /// </summary>
    private CollectionStore Store => _device.Store;

    /// <summary>
    /// Number of pulls
    /// </summary>
    private int PullCount => _server.Requests.Count(request => request.Path == CollectionServerStub.ChangesPath);

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A change is visible at once, but it is only sent after it is stored on the device
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CommandIsStoredBeforeItIsSent()
    {
        await LoadAsync();

        var save = _device.Storage.Hold(LocalStore.SaveCommandsFunction);
        var dispatch = DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        await Polling.SettleAsync();

        Assert.Equal(VolumeStatus.Ordered, GetStatus(_volume));
        Assert.Empty(_collection.SentCommands);

        save.SetResult();

        Assert.NotNull((await dispatch).Results);
        Assert.Single(_collection.SentCommands);
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// A change made while a request is running is not part of any request before it is stored, and is then sent
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CommandAddedDuringRequestIsStoredBeforeItIsSent()
    {
        await LoadAsync();

        var answer = HoldAnswers();
        var first = DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        await Polling.UntilAsync(() => _collection.SentCommands.Count == 1);

        var save = _device.Storage.Hold(LocalStore.SaveCommandsFunction);
        var second = DispatchAsync(SetStatus(_other, VolumeStatus.Wishlist));

        answer.SetResult();

        await Polling.UntilAsync(() => Store.WaitingCount == 1);
        await Polling.SettleAsync();

        Assert.Single(_collection.SentCommands);
        Assert.Equal(VolumeStatus.Wishlist, GetStatus(_other));

        save.SetResult();

        Assert.NotNull((await first).Results);
        Assert.NotNull((await second).Results);
        Assert.Equal([_volume.Id, _other.Id], _collection.SentCommands.Select(commands => Assert.Single(commands).EntityId));
    }

    /// <summary>
    /// Changes made without a connection are still visible and stored after the app was closed, and are sent in one request in their original
    /// order when the connection returns. Commands created in the same moment keep their order as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task PendingCommandsSurviveRestart()
    {
        await LoadAsync();

        Disconnect();

        // The identifiers of the commands are deliberately not ordered.
        SyncCommand[] commands = [
                                     SetStatus(_volume, VolumeStatus.Ordered) with
                                                                              {
                                                                                  CommandId = Guid.Parse("019b0000-0000-7000-8000-000000000003")
                                                                              },
                                     SetStatus(_other, VolumeStatus.Ordered) with
                                                                             {
                                                                                 CommandId = Guid.Parse("019b0000-0000-7000-8000-000000000001")
                                                                             },
                                     SetStatus(_volume, VolumeStatus.Wishlist, 2) with
                                                                                  {
                                                                                      CommandId = Guid.Parse("019b0000-0000-7000-8000-000000000002")
                                                                                  }
                                 ];

        foreach (var command in commands)
        {
            Assert.Null((await DispatchAsync(command)).Results);
        }

        Restart();

        Assert.False(await _device.SyncService.PullAsync());

        Assert.True(Store.IsLoaded);
        Assert.Equal((VolumeStatus.Wishlist, VolumeStatus.Ordered), (GetStatus(_volume), GetStatus(_other)));
        Assert.Equal(3, Store.WaitingCount);
        Assert.Equal(commands.Select(command => command.CommandId), _device.Storage.CommandIds);

        var requestCount = _collection.SentCommands.Count;

        await ReconnectAsync();

        Assert.Equal(requestCount + 1, _collection.SentCommands.Count);
        Assert.Equal(commands, _collection.SentCommands[^1]);
        Assert.Equal((VolumeStatus.Wishlist, VolumeStatus.Ordered), (GetStatus(_volume), GetStatus(_other)));
        Assert.Empty(_device.Storage.Records);
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// The pages never see the stored collection without the waiting changes: both are shown in one step
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoredDataIsShownInOneStep()
    {
        await LoadAsync();

        Disconnect();

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Restart();

        var observed = new List<(bool IsLoaded, VolumeStatus? Status)>();

        Store.Changed += () => observed.Add((Store.IsLoaded, GetStatus(_volume)));

        var load = _device.Storage.Hold(LocalStore.LoadOutboxFunction);
        var pull = _device.SyncService.PullAsync();

        await Polling.SettleAsync();

        Assert.False(Store.IsLoaded);
        Assert.Empty(observed);

        load.SetResult();

        await pull;

        Assert.NotEmpty(observed);
        Assert.All(observed, entry => Assert.Equal((true, VolumeStatus.Ordered), entry));
    }

    /// <summary>
    /// A change a page makes before the stored data is loaded is sent after the stored ones and only once, although it is stored by then as well
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CommandDispatchedBeforeLoadFollowsStoredOnes()
    {
        await LoadAsync();

        Disconnect();

        var stored = SetStatus(_volume, VolumeStatus.Ordered);

        await DispatchAsync(stored);

        Restart();

        var added = SetStatus(_other, VolumeStatus.Ordered);

        await DispatchAsync(added);

        Assert.Equal(2, Store.WaitingCount);

        await ReconnectAsync();

        Assert.Equal([stored, added], _collection.SentCommands[^1]);
    }

    /// <summary>
    /// A request that is not answered is repeated after 5 seconds, and the delay doubles with every failure up to 5 minutes. An answer starts
    /// again with the shortest delay
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedRequestIsRepeatedWithGrowingDelay()
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        foreach (var delay in new[] { 5, 10, 20, 40, 80, 160, 300, 300 })
        {
            await AssertRepeatedAfterAsync(delay);
        }

        _collection.StubCommands(_ => null);
        _timeProvider.Advance(TimeSpan.FromSeconds(300));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        // The same command was sent every time.
        Assert.Single(_collection.SentCommands.SelectMany(commands => commands).Distinct());

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        await DispatchAsync(SetStatus(_other, VolumeStatus.Ordered));
        await AssertRepeatedAfterAsync(5);
    }

    /// <summary>
    /// Without a connection nothing is repeated, and the returning connection sends at once. A new change is always tried at once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NothingIsRepeatedWhileOffline()
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        _device.Connectivity.OnConnectivityChanged(false);
        _timeProvider.Advance(TimeSpan.FromHours(1));

        await Polling.SettleAsync();

        Assert.Single(_collection.SentCommands);

        await DispatchAsync(SetStatus(_other, VolumeStatus.Ordered));

        Assert.Equal(2, _collection.SentCommands.Count);

        _timeProvider.Advance(TimeSpan.FromHours(1));

        await Polling.SettleAsync();

        Assert.Equal(2, _collection.SentCommands.Count);

        _collection.StubCommands(_ => null);
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal([_volume.Id, _other.Id], _collection.SentCommands[^1].Select(command => command.EntityId));
    }

    /// <summary>
    /// A returning connection does not pull if nothing is waiting
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReturningConnectionWithoutWorkSendsNothing()
    {
        await LoadAsync();

        var requestCount = _server.Requests.Count;

        _device.Connectivity.OnConnectivityChanged(false);
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.SettleAsync();

        Assert.Equal(requestCount, _server.Requests.Count);
    }

    /// <summary>
    /// Several changes made while a request hangs are tried once together, instead of each waiting for a timeout of its own
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangesDuringHangingRequestAreTriedTogether()
    {
        var volumes = Enumerable.Range(3, 4)
                                .Select(number => SyncTestData.CreateVolume(_edition, number))
                                .ToArray();

        _collection.Store(volumes);

        await LoadAsync();

        var timeout = new TaskCompletionSource();

        _server.RespondAsync(HttpMethod.Post,
                             CollectionServerStub.CommandsPath,
                             async _ =>
                             {
                                 await timeout.Task;

                                 throw new TaskCanceledException();
                             });

        var dispatches = new[] { _volume }.Concat(volumes)
                                          .Select(volume => DispatchAsync(SetStatus(volume, VolumeStatus.Ordered)))
                                          .ToList();

        await Polling.UntilAsync(() => _collection.SentCommands.Count == 1);

        timeout.SetResult();

        Assert.All(await Task.WhenAll(dispatches), submission => Assert.Null(submission.Results));
        Assert.Equal([1, 5], _collection.SentCommands.Select(commands => commands.Count));
    }

    /// <summary>
    /// A command whose answer was lost is repeated with the same identifier and answered as a duplicate. It has no second effect and is removed
    /// from the device
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DuplicateIsRemoved()
    {
        await LoadAsync();

        _collection.LoseAnswers();

        var submission = await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Assert.Null(submission.Results);

        _collection.StubCommands(_ => null);
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        Assert.Equal(SyncCommandStatus.Duplicate, Assert.Single(await submission.Completion).Status);
        Assert.Equal(_collection.SentCommands[0], _collection.SentCommands[1]);
        Assert.Equal((VolumeStatus.Ordered, 2L), (GetStatus(_volume), Store.FindVolume(_volume.Id)?.Version));
        Assert.Equal(0, Store.WaitingCount);
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// After a conflict the entity is shown as the server stores it, and nothing is reported, because the change was applied
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConflictShowsStateOfServer()
    {
        await LoadAsync();

        var changed = _volume with
                              {
                                  Version = 5,
                                  Label = "Changed elsewhere"
                              };

        _collection.Store(changed);

        var submission = await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Assert.NotNull(submission.Results);
        Assert.Equal(SyncCommandStatus.Conflict, Assert.Single(submission.Results).Status);
        Assert.Equal(changed with
                             {
                                 Version = 6,
                                 Status = VolumeStatus.Ordered
                             },
                     Store.FindVolume(_volume.Id));
        Assert.Empty(Store.Refusals);
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// If the pull after an answer fails, only the pull is repeated. Until it succeeds, the applied command stays on the device, so that closing
    /// the app does not hide its effect
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullAfterAnswerIsRepeated()
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        var submission = await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Assert.NotNull(submission.Results);
        Assert.Equal(VolumeStatus.Ordered, GetStatus(_volume));
        Assert.Equal(0, Store.WaitingCount);
        Assert.Single(_device.Storage.Records);

        var pullCount = PullCount;

        _timeProvider.Advance(TimeSpan.FromSeconds(5));

        await Polling.UntilAsync(() => PullCount == pullCount + 1);
        await Polling.SettleAsync();

        _collection.StubChanges();
        _timeProvider.Advance(TimeSpan.FromSeconds(10));

        await Polling.UntilAsync(() => _device.Storage.Records.Count == 0);

        Assert.Equal(pullCount + 2, PullCount);
        Assert.Single(_collection.SentCommands);
        Assert.Equal(VolumeStatus.Ordered, GetStatus(_volume));

        _timeProvider.Advance(TimeSpan.FromHours(1));

        await Polling.SettleAsync();

        Assert.Equal(pullCount + 2, PullCount);
    }

    /// <summary>
    /// The pull is also repeated if all commands were rejected, because it has to show why: the entry was deleted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullAfterRejectionIsRepeated()
    {
        await LoadAsync();

        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });
        _collection.StubCommands(_ => SyncCommandError.Deleted);
        _server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Assert.Equal(0, Store.WaitingCount);
        Assert.Equal(VolumeStatus.NotOwned, GetStatus(_volume));

        _collection.StubChanges();
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await Polling.UntilAsync(() => Store.FindVolume(_volume.Id) == null);

        Assert.Single(_collection.SentCommands);
        Assert.Equal(OutboxRefusalReason.Deleted, Assert.Single(Store.Refusals).Reason);
    }

    /// <summary>
    /// A command that is rejected with a later attempt is undone and reported, although its page would have shown the answer. The refusal is still
    /// there after a restart and until it is dismissed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LateRejectionIsUndoneAndReported()
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var command = SetStatus(_volume, VolumeStatus.Ordered);
        var submission = await _device.Dispatcher.DispatchAsync([command], null, _ => true);

        _collection.StubCommands(_ => SyncCommandError.DuplicateIsbn);
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        Assert.Equal(SyncCommandStatus.Rejected, Assert.Single(await submission.Completion).Status);

        AssertRefused();

        Restart();

        await LoadAsync();

        AssertRefused();

        await _device.Dispatcher.DismissRefusalsAsync(Store.Refusals.ToList());

        Assert.Empty(Store.Refusals);

        Restart();

        await LoadAsync();

        Assert.Empty(Store.Refusals);
        Assert.Equal(2, _collection.SentCommands.Count);

        void AssertRefused()
        {
            var refusal = Assert.Single(Store.Refusals);

            Assert.Equal((command.CommandId, OutboxRefusalReason.DuplicateIsbn), (refusal.CommandId, refusal.Reason));
            Assert.Equal(command, refusal.Command);
            Assert.Equal(VolumeStatus.NotOwned, GetStatus(_volume));
            Assert.Equal(0, Store.WaitingCount);
        }
    }

    /// <summary>
    /// A rejection is reported unless the page has shown it, neither at once nor after a restart. It also survives closing the app right after the
    /// answer
    /// </summary>
    /// <param name="isShown">What the page returns, or <see langword="null"/> if there is no page</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectionIsReportedUnlessPageHasShownIt(bool? isShown)
    {
        await LoadAsync();

        _collection.StubCommands(_ => SyncCommandError.NotFound);

        var pull = new TaskCompletionSource();

        _server.RespondAsync(HttpMethod.Get,
                             CollectionServerStub.ChangesPath,
                             async _ =>
                             {
                                 await pull.Task;

                                 return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                             });

        var dispatch = _device.Dispatcher.DispatchAsync([SetStatus(_volume, VolumeStatus.Ordered)], null, isShown == null ? null : _ => isShown.Value);

        // The refusal is stored with the answer, but not reported before it is known whether the page shows it.
        await Polling.UntilAsync(() => _device.Storage.Records.SingleOrDefault()?.Refusal == nameof(OutboxRefusalReason.NotSaved));

        Assert.Empty(Store.Refusals);

        pull.SetResult();

        Assert.NotNull((await dispatch).Results);
        Assert.Equal(isShown == true ? 0 : 1, Store.Refusals.Count);

        _collection.StubChanges();

        Restart();

        await LoadAsync();

        Assert.Equal(isShown == true ? 0 : 1, Store.Refusals.Count);
    }

    /// <summary>
    /// The server gives the same reason for a refused resolution if the scan was dismissed elsewhere, which fulfills it, and if the volume was
    /// deleted. Only the second case is reported, because the scan is still open
    /// </summary>
    /// <param name="isScanDismissed">Whether the scan was dismissed elsewhere; otherwise the volume was deleted</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefusedResolutionIsOnlyReportedIfScanIsOpen(bool isScanDismissed)
    {
        var scan = SyncTestData.CreateUnresolvedScan();

        _collection.Store(scan);

        await LoadAsync();

        _collection.Store(isScanDismissed
                              ? scan with
                                     {
                                         IsDeleted = true
                                     }
                              : _volume with
                                        {
                                            IsDeleted = true
                                        });
        _collection.StubCommands(_ => SyncCommandError.Deleted);

        await DispatchAsync(new ResolveUnresolvedScanCommand
                            {
                                EntityId = scan.Id,
                                BaseVersion = scan.Version,
                                VolumeId = _volume.Id
                            });

        Assert.Equal(isScanDismissed ? 0 : 1, Store.Refusals.Count);
        Assert.Equal(isScanDismissed ? 0 : 1, _device.Storage.Records.Count);
    }

    /// <summary>
    /// A command the server cannot read is given up and reported. The commands before and after it are applied
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreadableCommandDoesNotBlockOthers()
    {
        var third = SyncTestData.CreateVolume(_edition, 3);

        _collection.Store(third);

        await LoadAsync();

        Disconnect();

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));
        await DispatchAsync(SetStatus(_other, VolumeStatus.Ordered));
        await DispatchAsync(SetStatus(third, VolumeStatus.Ordered));

        var sentCount = _collection.SentCommands.Count;

        _collection.StubChanges();
        _server.Respond(HttpMethod.Post,
                        CollectionServerStub.CommandsPath,
                        _ =>
                        {
                            var commands = _collection.SentCommands[^1];

                            return commands.Any(command => command.EntityId == _other.Id)
                                       ? new HttpResponseMessage(HttpStatusCode.BadRequest)
                                       : _collection.CreateResponse(commands, _ => null);
                        });
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.UntilAsync(() => Store.Refusals.Count == 1);

        Assert.Equal((_other.Id, OutboxRefusalReason.NotSaved), (Store.Refusals[0].Command?.EntityId, Store.Refusals[0].Reason));
        Assert.Equal((VolumeStatus.Ordered, VolumeStatus.NotOwned, VolumeStatus.Ordered), (GetStatus(_volume), GetStatus(_other), GetStatus(third)));
        Assert.Equal(0, Store.WaitingCount);

        // All three together, the first and the second alone, the empty request that proves that the server answers, and the third alone.
        Assert.Equal([3, 1, 1, 0, 1], _collection.SentCommands.Skip(sentCount).Select(commands => commands.Count));
    }

    /// <summary>
    /// If everything is answered as malformed, which a proxy can cause, nothing is given up or reported and the delay grows. Once the server
    /// answers again, all commands are applied in their order
    /// </summary>
    /// <param name="isStartingLater">Whether the problem only starts after one command of the single requests was answered</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NothingIsLostIfEveryRequestIsAnsweredWith400(bool isStartingLater)
    {
        await LoadAsync();

        Disconnect();

        SyncCommand[] commands = [SetStatus(_volume, VolumeStatus.Ordered), SetStatus(_other, VolumeStatus.Ordered), SetStatus(_volume, VolumeStatus.Wishlist, 2)];

        foreach (var command in commands)
        {
            await DispatchAsync(command);
        }

        var isFirstAnswered = isStartingLater;

        _collection.StubChanges();
        _server.Respond(HttpMethod.Post,
                        CollectionServerStub.CommandsPath,
                        _ =>
                        {
                            var sent = _collection.SentCommands[^1];

                            if (isFirstAnswered && sent.Count == 1)
                            {
                                isFirstAnswered = false;

                                return _collection.CreateResponse(sent, _ => null);
                            }

                            return new HttpResponseMessage(HttpStatusCode.BadRequest);
                        });

        var waiting = commands.Skip(isStartingLater ? 1 : 0).Select(command => command.CommandId).ToList();

        _device.Connectivity.OnConnectivityChanged(true);

        // The last request of an attempt is the empty one.
        await WaitForAttemptAsync(0);

        AssertNothingIsLost();

        foreach (var delay in new[] { 5, 10, 20 })
        {
            var requestCount = _collection.SentCommands.Count;

            _timeProvider.Advance(TimeSpan.FromSeconds(delay - 1));

            await Polling.SettleAsync();

            Assert.Equal(requestCount, _collection.SentCommands.Count);

            _timeProvider.Advance(TimeSpan.FromSeconds(1));

            await WaitForAttemptAsync(requestCount);

            AssertNothingIsLost();
        }

        _collection.StubCommands(_ => null);
        _timeProvider.Advance(TimeSpan.FromSeconds(40));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal(waiting, _collection.SentCommands[^1].Select(command => command.CommandId));
        Assert.Equal((VolumeStatus.Wishlist, VolumeStatus.Ordered), (GetStatus(_volume), GetStatus(_other)));
        Assert.Empty(Store.Refusals);
        Assert.Empty(_device.Storage.Records);

        async Task WaitForAttemptAsync(int requestCount)
        {
            await Polling.UntilAsync(() => _collection.SentCommands.Count > requestCount && _collection.SentCommands[^1].Count == 0);
            await Polling.SettleAsync();
        }

        void AssertNothingIsLost()
        {
            Assert.Equal(waiting.Count, Store.WaitingCount);
            Assert.Equal(waiting, _device.Storage.CommandIds);
            Assert.Equal((VolumeStatus.Wishlist, VolumeStatus.Ordered), (GetStatus(_volume), GetStatus(_other)));
            Assert.Empty(Store.Refusals);
        }
    }

    /// <summary>
    /// A stored command the app cannot read anymore is reported and does not affect the others
    /// </summary>
    /// <param name="command">Stored text</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("{\"$type\":\"Unknown\"}")]
    [InlineData("{\"$type\":\"DeleteVolume\"}")]
    [InlineData("{")]
    [InlineData("null")]
    public async Task UnreadableRecordDoesNotAffectOthers(string command)
    {
        await LoadAsync();

        var commandId = Guid.CreateVersion7();

        Disconnect();

        _device.Storage.Add(new StoredCommand
                            {
                                CommandId = commandId,
                                Command = command,
                                DispatchedAt = _timeProvider.GetUtcNow()
                            });

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        Restart();

        _collection.StubCommands(_ => null);
        _collection.StubChanges();

        await LoadAsync();

        var refusal = Assert.Single(Store.Refusals);

        Assert.Equal((commandId, null, OutboxRefusalReason.NotSaved), (refusal.CommandId, refusal.Command, refusal.Reason));
        Assert.Equal(VolumeStatus.Ordered, GetStatus(_volume));
        Assert.Equal(0, Store.WaitingCount);

        await _device.Dispatcher.DismissRefusalsAsync([refusal]);

        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// A change that cannot be stored is sent all the same. As long as it is waiting, the store tells that it would be lost
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedSaveStillSendsAndWarns()
    {
        await LoadAsync();

        _device.Storage.IsFull = true;

        Assert.NotNull((await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered))).Results);
        Assert.True(Store.IsOutboxStored);

        Disconnect();

        Assert.Null((await DispatchAsync(SetStatus(_other, VolumeStatus.Ordered))).Results);
        Assert.False(Store.IsOutboxStored);

        await ReconnectAsync();

        Assert.Equal(VolumeStatus.Ordered, GetStatus(_other));
        Assert.True(Store.IsOutboxStored);
    }

    /// <summary>
    /// The stored records keep their property names, which later versions of the app have to find
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RecordKeepsItsNames()
    {
        await LoadAsync();

        Disconnect();

        await DispatchAsync(SetStatus(_volume, VolumeStatus.Ordered));

        var record = JsonSerializer.SerializeToElement(Assert.Single(_device.Storage.Records), JsonSerializerOptions.Web);

        Assert.Equal(["commandId", "command", "dispatchedAt", "cover", "refusal"], record.EnumerateObject().Select(property => property.Name));
        Assert.StartsWith("{\"$type\":\"SetVolumeStatus\"", record.GetProperty("command").GetString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// Creates a command that changes the status of a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="status">New status</param>
    /// <param name="baseVersion">Version the command is based on</param>
    /// <returns>The command</returns>
    private static SetVolumeStatusCommand SetStatus(VolumeDto volume, VolumeStatus status, long baseVersion = 1)
    {
        return new SetVolumeStatusCommand
               {
                   EntityId = volume.Id,
                   BaseVersion = baseVersion,
                   Status = status
               };
    }

    /// <summary>
    /// Gets the visible status of a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The status, or <see langword="null"/> if the volume is not visible</returns>
    private VolumeStatus? GetStatus(VolumeDto volume)
    {
        return Store.FindVolume(volume.Id)?.Status;
    }

    /// <summary>
    /// Starts the app with a server that answers
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync()
    {
        Assert.True(await _device.SyncService.PullAsync());
    }

    /// <summary>
    /// Dispatches a command of which no page shows the answer
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns>The command after the first attempt</returns>
    private Task<CommandSubmission> DispatchAsync(SyncCommand command)
    {
        return _device.Dispatcher.DispatchAsync([command]);
    }

    /// <summary>
    /// Closes the app and starts it again
    /// </summary>
    private void Restart()
    {
        _device = _device.Restart();
    }

    /// <summary>
    /// Loses the connection
    /// </summary>
    private void Disconnect()
    {
        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
        _server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);
        _device.Connectivity.OnConnectivityChanged(false);
    }

    /// <summary>
    /// Restores the connection and waits until everything is sent
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ReconnectAsync()
    {
        _collection.StubCommands(_ => null);
        _collection.StubChanges();
        _device.Connectivity.OnConnectivityChanged(false);
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.UntilAsync(() => Store.WaitingCount == 0 && _device.Storage.Records.Count == 0);
    }

    /// <summary>
    /// Holds back the answers to commands
    /// </summary>
    /// <returns>Releases all answers</returns>
    private TaskCompletionSource HoldAnswers()
    {
        var answer = new TaskCompletionSource();

        _server.RespondAsync(HttpMethod.Post,
                             CollectionServerStub.CommandsPath,
                             async _ =>
                             {
                                 var commands = _collection.SentCommands[^1];

                                 await answer.Task;

                                 return _collection.CreateResponse(commands, _ => null);
                             });

        return answer;
    }

    /// <summary>
    /// Asserts that a failing request is repeated after a delay and not before
    /// </summary>
    /// <param name="delay">Delay in seconds</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertRepeatedAfterAsync(int delay)
    {
        var requestCount = _collection.SentCommands.Count;

        _timeProvider.Advance(TimeSpan.FromSeconds(delay - 1));

        await Polling.SettleAsync();

        Assert.Equal(requestCount, _collection.SentCommands.Count);

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        await Polling.UntilAsync(() => _collection.SentCommands.Count == requestCount + 1);

        // The next delay starts after the failure was processed.
        await Polling.SettleAsync();
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _device.Dispose();
        _server.Dispose();
    }

    #endregion // IDisposable
}