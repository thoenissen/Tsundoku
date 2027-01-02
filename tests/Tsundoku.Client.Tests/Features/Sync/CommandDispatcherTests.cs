using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how dispatched commands reach the store and the server
/// </summary>
public sealed class CommandDispatcherTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Path of the change feed
    /// </summary>
    private const string ChangesPath = "/api/sync/changes";

    /// <summary>
    /// Path of the commands
    /// </summary>
    private const string CommandsPath = "/api/sync/commands";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock of the client
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 20, 9, 30, 0, TimeSpan.Zero));

    /// <summary>
    /// Volume stored on the server
    /// </summary>
    private readonly VolumeDto _volume = SyncTestData.CreateVolume(SyncTestData.CreateEdition(SyncTestData.CreateSeries()));

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandDispatcherTests"/> class
    /// </summary>
    public CommandDispatcherTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store of the client
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    /// <summary>
    /// Dispatcher under test
    /// </summary>
    private CommandDispatcher Dispatcher => Services.GetRequiredService<CommandDispatcher>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// A change is visible before the server answers and replaced by the state of the server afterwards
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeIsVisibleBeforeServerAnswers()
    {
        await LoadAsync();

        var answer = new TaskCompletionSource<HttpResponseMessage>();

        Server.RespondAsync(HttpMethod.Post, CommandsPath, _ => answer.Task);

        var command = SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered);
        var dispatch = Dispatcher.DispatchAsync([command]);

        Assert.Equal(VolumeStatus.Ordered, GetStatus());
        Assert.False(dispatch.IsCompleted);

        var confirmed = _volume with
                                {
                                    Version = 2,
                                    Status = VolumeStatus.Ordered,
                                    Label = "Changed by another user"
                                };

        StubChanges(2, confirmed);
        answer.SetResult(CreateResponse(command, SyncCommandStatus.Applied));

        var results = (await dispatch).Results;

        Assert.Equal(SyncCommandStatus.Applied, Assert.Single(results!).Status);
        Assert.Equal(confirmed, Store.FindVolume(_volume.Id));
        Assert.Equal(2, Store.Cursor);
    }

    /// <summary>
    /// A rejected change is undone, while the other changes of the same dispatch stay
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedChangeIsRolledBack()
    {
        var other = _volume with
                            {
                                Id = Guid.CreateVersion7(),
                                Number = 2
                            };

        await LoadAsync(_volume, other);

        SyncCommand[] commands = [
                                     SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered),
                                     SyncTestData.CreateStatusCommand(other, VolumeStatus.Ordered)
                                 ];

        Server.Respond(HttpMethod.Post,
                       CommandsPath,
                       HttpStatusCode.OK,
                       new SyncCommandsResponse
                       {
                           Results = [
                                         new SyncCommandResult
                                         {
                                             CommandId = commands[0].CommandId,
                                             Status = SyncCommandStatus.Rejected,
                                             Error = SyncCommandError.Deleted
                                         },
                                         new SyncCommandResult
                                         {
                                             CommandId = commands[1].CommandId,
                                             Status = SyncCommandStatus.Applied
                                         }
                                     ]
                       });
        Server.Fail(HttpMethod.Get, ChangesPath);

        var results = (await Dispatcher.DispatchAsync(commands)).Results;

        Assert.Equal([SyncCommandError.Deleted, null], results!.Select(result => result.Error));
        Assert.Equal(_volume, Store.FindVolume(_volume.Id));
        Assert.Equal(VolumeStatus.Ordered, Store.FindVolume(other.Id)?.Status);
    }

    /// <summary>
    /// An applied change stays visible when the pull after it fails, until a later pull returns it
    /// </summary>
    /// <param name="status">Status of an applied command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SyncCommandStatus.Applied)]
    [InlineData(SyncCommandStatus.Duplicate)]
    [InlineData(SyncCommandStatus.Conflict)]
    public async Task AppliedChangeStaysVisibleWhenPullFails(SyncCommandStatus status)
    {
        await LoadAsync();

        StubCommands(status);
        Server.Fail(HttpMethod.Get, ChangesPath);

        await Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered)]);

        Assert.Equal(VolumeStatus.Ordered, GetStatus());

        StubChanges(3,
                    _volume with
                            {
                                Version = 3,
                                Status = VolumeStatus.Wishlist
                            });

        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());
        Assert.Equal(VolumeStatus.Wishlist, GetStatus());
    }

    /// <summary>
    /// Commands dispatched before earlier ones are answered are sent afterwards and carry the version raised by the earlier ones
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DispatchesAreSentInOrder()
    {
        await LoadAsync();

        var firstAnswer = new TaskCompletionSource<HttpResponseMessage>();

        Server.RespondAsync(HttpMethod.Post, CommandsPath, _ => firstAnswer.Task);
        Server.Fail(HttpMethod.Get, ChangesPath);

        var first = SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered);
        var firstDispatch = Dispatcher.DispatchAsync([first]);
        var second = SyncTestData.CreateStatusCommand(Store.FindVolume(_volume.Id)!, VolumeStatus.Received);
        var secondDispatch = Dispatcher.DispatchAsync([second]);

        Assert.Equal(2, second.BaseVersion);
        Assert.Equal(VolumeStatus.Received, GetStatus());
        Assert.Equal([first.CommandId], GetSentCommands().Select(command => command.CommandId));

        StubCommands(SyncCommandStatus.Applied);
        firstAnswer.SetResult(CreateResponse(first, SyncCommandStatus.Applied));

        await firstDispatch;
        await secondDispatch;

        Assert.Equal([first.CommandId, second.CommandId], GetSentCommands().Select(command => command.CommandId));
        Assert.Equal(VolumeStatus.Received, GetStatus());
        Assert.Equal(3, Store.FindVolume(_volume.Id)?.Version);
    }

    /// <summary>
    /// When neither the commands nor the pull reach the server, the change stays visible and is sent again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreachableServerKeepsChange()
    {
        await LoadAsync();

        Server.Fail(HttpMethod.Post, CommandsPath);
        Server.Fail(HttpMethod.Get, ChangesPath);

        await AssertChangeIsSentAgainAsync();
    }

    /// <summary>
    /// An answer without usable results counts as no answer
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="body">Body of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{\"results\":[]}")]
    [InlineData(HttpStatusCode.OK, "<html></html>")]
    [InlineData(HttpStatusCode.OK, "null")]
    [InlineData(HttpStatusCode.OK, "{\"results\":null}")]
    [InlineData(HttpStatusCode.OK, "{\"results\":[null]}")]
    [InlineData(HttpStatusCode.OK, "{\"results\":[]}")]
    public async Task UnusableAnswerKeepsChange(HttpStatusCode statusCode, string body)
    {
        await LoadAsync();

        Server.Respond(HttpMethod.Post,
                       CommandsPath,
                       _ => new HttpResponseMessage(statusCode)
                            {
                                Content = new StringContent(body, null, "application/json")
                            });

        await AssertChangeIsSentAgainAsync();
    }

    /// <summary>
    /// A timeout counts as no answer
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TimeoutKeepsChange()
    {
        await LoadAsync();

        Server.Respond(HttpMethod.Post, CommandsPath, _ => throw new TaskCanceledException());

        await AssertChangeIsSentAgainAsync();
    }

    /// <summary>
    /// When the server applies a command but its answer is lost, the change stays visible without interruption until the repetition is
    /// answered, also if a pull returns its effect in between
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoredCommandWithLostResponseStaysVisible()
    {
        await LoadAsync();

        var stored = _volume with
                             {
                                 Version = 2,
                                 Status = VolumeStatus.Ordered
                             };

        Server.Fail(HttpMethod.Post, CommandsPath);
        StubChanges(2, stored);

        var observed = new List<VolumeStatus?>();

        Store.Changed += () => observed.Add(GetStatus());

        var submission = await Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered)]);

        Assert.Null(submission.Results);
        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());

        StubCommands(SyncCommandStatus.Duplicate);

        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        Assert.Equal(SyncCommandStatus.Duplicate, Assert.Single(await submission.Completion).Status);
        Assert.NotEmpty(observed);
        Assert.All(observed, status => Assert.Equal(VolumeStatus.Ordered, status));
        Assert.Equal(stored, Store.FindVolume(_volume.Id));
    }

    /// <summary>
    /// The automatic repetition sends the same identifier, and a duplicate counts as success
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RepeatedCommandKeepsCommandId()
    {
        await LoadAsync();

        var command = SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered);

        Server.Fail(HttpMethod.Post, CommandsPath);

        var submission = await Dispatcher.DispatchAsync([command]);

        StubCommands(SyncCommandStatus.Duplicate);
        StubChanges(2,
                    _volume with
                            {
                                Version = 2,
                                Status = VolumeStatus.Ordered
                            });

        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        Assert.Equal(SyncCommandStatus.Duplicate, Assert.Single(await submission.Completion).Status);
        Assert.Equal([command, command], GetSentCommands());
        Assert.Equal(VolumeStatus.Ordered, GetStatus());
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// Both commands that receive a volume carry the time of the dispatch, also if they are sent later. A time that is already set is kept, and
    /// another status gets none
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReceiptCarriesTimeOfAction()
    {
        await LoadAsync();

        Server.Fail(HttpMethod.Post, CommandsPath);

        var scannedAt = _timeProvider.GetUtcNow();
        var confirmedAt = scannedAt.AddDays(-1);

        await Dispatcher.DispatchAsync([
                                           VolumeCommands.MarkReceived(_volume),
                                           SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received),
                                           SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered),
                                           VolumeCommands.MarkReceived(_volume) with
                                                                                {
                                                                                    ReceivedAt = confirmedAt
                                                                                }
                                       ]);

        StubCommands(SyncCommandStatus.Applied);

        _timeProvider.Advance(TimeSpan.FromHours(1));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal([scannedAt, scannedAt, null, confirmedAt],
                     GetSentCommands().TakeLast(4)
                                      .Select(command => command switch
                                                         {
                                                             MarkVolumeReceivedCommand received => received.ReceivedAt,
                                                             SetVolumeStatusCommand status => status.ReceivedAt,
                                                             _ => throw new InvalidOperationException()
                                                         }));
    }

    /// <summary>
    /// The point in time of a receipt does not move when a later command rebuilds the view
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RebuildingViewKeepsReceivedAt()
    {
        var other = _volume with
                            {
                                Id = Guid.CreateVersion7(),
                                Number = 2
                            };

        await LoadAsync(_volume, other);

        StubCommands(SyncCommandStatus.Applied);
        Server.Fail(HttpMethod.Get, ChangesPath);

        var receivedAt = _timeProvider.GetUtcNow();

        await Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Received)]);

        _timeProvider.Advance(TimeSpan.FromHours(1));

        await Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(other, VolumeStatus.Received)]);

        Assert.Equal(receivedAt, Store.FindVolume(_volume.Id)?.ReceivedAt);
        Assert.Equal(receivedAt.AddHours(1), Store.FindVolume(other.Id)?.ReceivedAt);
    }

    /// <summary>
    /// Dispatching no commands sends no request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EmptyDispatchSendsNothing()
    {
        Assert.Equal([], (await Dispatcher.DispatchAsync([])).Results);
        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// Creates the answer to a single command
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="status">Status of the command</param>
    /// <returns>The answer</returns>
    private static HttpResponseMessage CreateResponse(SyncCommand command, SyncCommandStatus status)
    {
        return CreateResponse([command], status);
    }

    /// <summary>
    /// Creates the answer to commands
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="status">Status of all commands</param>
    /// <returns>The answer</returns>
    private static HttpResponseMessage CreateResponse(IEnumerable<SyncCommand> commands, SyncCommandStatus status)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = JsonContent.Create(new SyncCommandsResponse
                                                {
                                                    Results = commands.Select(command => new SyncCommandResult
                                                                                         {
                                                                                             CommandId = command.CommandId,
                                                                                             Status = status
                                                                                         })
                                                                      .ToList()
                                                })
               };
    }

    /// <summary>
    /// Reads the commands of a request
    /// </summary>
    /// <param name="body">Body of the request</param>
    /// <returns>The commands</returns>
    private static IReadOnlyList<SyncCommand> ReadCommands(string? body)
    {
        return JsonSerializer.Deserialize<SyncCommandsRequest>(body ?? string.Empty, JsonSerializerOptions.Web)?.Commands ?? [];
    }

    /// <summary>
    /// Changes the volume while the server does not answer, and checks that the change stays visible and is sent again as soon as it answers
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertChangeIsSentAgainAsync()
    {
        var submission = await Dispatcher.DispatchAsync([SyncTestData.CreateStatusCommand(_volume, VolumeStatus.Ordered)]);

        Assert.Null(submission.Results);
        Assert.False(submission.Completion.IsCompleted);
        Assert.Equal(VolumeStatus.Ordered, GetStatus());
        Assert.Equal(1, Store.WaitingCount);

        StubCommands(SyncCommandStatus.Applied);

        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        Assert.Equal(SyncCommandStatus.Applied, Assert.Single(await submission.Completion).Status);
        Assert.Equal(0, Store.WaitingCount);
        Assert.Single(GetSentCommands().Select(command => command.CommandId).Distinct());
    }

    /// <summary>
    /// Loads <see cref="_volume"/> into the store
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task LoadAsync()
    {
        return LoadAsync(_volume);
    }

    /// <summary>
    /// Loads entities into the store; later pulls return no changes
    /// </summary>
    /// <param name="entities">Entities</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync(params SyncEntityDto[] entities)
    {
        StubChanges(1, entities);

        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());

        StubChanges(1);
    }

    /// <summary>
    /// Lets the change feed return entities
    /// </summary>
    /// <param name="cursor">New cursor</param>
    /// <param name="entities">Changed entities</param>
    private void StubChanges(long cursor, params SyncEntityDto[] entities)
    {
        Server.Respond(HttpMethod.Get, ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(cursor, entities));
    }

    /// <summary>
    /// Lets the server answer every command with the same status
    /// </summary>
    /// <param name="status">Status</param>
    private void StubCommands(SyncCommandStatus status)
    {
        Server.Respond(HttpMethod.Post, CommandsPath, _ => CreateResponse(ReadCommands(Server.Requests[^1].Body), status));
    }

    /// <summary>
    /// Gets the commands sent to the server
    /// </summary>
    /// <returns>The commands in the order they were sent</returns>
    private IReadOnlyList<SyncCommand> GetSentCommands()
    {
        return Server.Requests
                     .Where(request => request.Path == CommandsPath)
                     .SelectMany(request => ReadCommands(request.Body))
                     .ToList();
    }

    /// <summary>
    /// Gets the visible status of <see cref="_volume"/>
    /// </summary>
    /// <returns>The status, or <see langword="null"/> if the volume is not visible</returns>
    private VolumeStatus? GetStatus()
    {
        return Store.FindVolume(_volume.Id)?.Status;
    }

    #endregion // Methods
}