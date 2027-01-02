using System.Net;

using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests how the outbox uploads the images of covers beside the commands and what it does if the server refuses them
/// </summary>
public sealed class OutboxCoverTests : IDisposable
{
    #region Constants

    /// <summary>
    /// Start of the path of a cover
    /// </summary>
    private const string CoversPath = "/api/covers/";

    #endregion // Constants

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
    /// Series with the edition
    /// </summary>
    private readonly SeriesDto _series;

    /// <summary>
    /// Edition with the volumes
    /// </summary>
    private readonly EditionDto _edition;

    /// <summary>
    /// Volume that gets a cover
    /// </summary>
    private readonly VolumeDto _volume;

    /// <summary>
    /// Another volume
    /// </summary>
    private readonly VolumeDto _other;

    /// <summary>
    /// Running app
    /// </summary>
    private ClientInstance _device;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="OutboxCoverTests"/> class
    /// </summary>
    public OutboxCoverTests()
    {
        _series = SyncTestData.CreateSeries() with
                                              {
                                                  CoverImageId = Guid.CreateVersion7()
                                              };
        _edition = SyncTestData.CreateEdition(_series);
        _volume = SyncTestData.CreateVolume(_edition) with
                                                      {
                                                          CoverImageId = Guid.CreateVersion7()
                                                      };
        _other = SyncTestData.CreateVolume(_edition, 2);
        _collection = new CollectionServerStub(_server);
        _collection.Store(_series, _edition, _volume, _other);
        _device = new ClientInstance(_server, _timeProvider, new DeviceStorage());

        AnswerUploads(HttpStatusCode.Created);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store of the running app
    /// </summary>
    private CollectionStore Store => _device.Store;

    /// <summary>
    /// Identifiers of the uploaded covers in the order of the requests
    /// </summary>
    private IReadOnlyList<Guid> Uploads => _server.Requests
                                                  .Where(request => request.Method == HttpMethod.Put)
                                                  .Select(request => Guid.Parse(request.Path[CoversPath.Length..]))
                                                  .ToList();

    /// <summary>
    /// Commands that have reached the server, without repetitions
    /// </summary>
    private IReadOnlyList<SyncCommand> SentCommands => _collection.SentCommands
                                                                  .SelectMany(commands => commands)
                                                                  .DistinctBy(command => command.CommandId)
                                                                  .ToList();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The image is uploaded before its command is sent, and it is removed from the device
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UploadPrecedesCommand()
    {
        await LoadAsync();

        var cover = CreateCover();

        Assert.NotNull((await ChooseAsync(_volume, cover)).Results);

        Assert.Equal([HttpMethod.Put, HttpMethod.Post], _server.Requests.Select(request => request.Method).Where(method => method != HttpMethod.Get));
        Assert.Equal(cover.Id, GetCover(_volume));
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// An image chosen without a connection is stored with its command and uploaded after a restart. Until then the previous cover is shown
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ImageSurvivesRestart()
    {
        await LoadAsync();

        Disconnect();

        var cover = CreateCover();

        Assert.Null((await ChooseAsync(_volume, cover)).Results);

        AssertWaiting();
        Restart();

        Assert.False(await _device.SyncService.PullAsync());

        AssertWaiting();

        await ReconnectAsync();

        var upload = _server.Requests.Last(request => request.Method == HttpMethod.Put);

        Assert.NotNull(upload.Content);
        Assert.Equal(($"{CoversPath}{cover.Id}", cover.ContentType), (upload.Path, upload.ContentType));
        Assert.Equal(cover.Data, upload.Content);
        Assert.Equal(cover.Id, GetCover(_volume));
        Assert.False(Store.HasWaitingCover(_volume.Id));
        Assert.Empty(_device.Storage.Records);

        void AssertWaiting()
        {
            Assert.Equal((_volume.CoverImageId, true, 1), (GetCover(_volume), Store.HasWaitingCover(_volume.Id), Store.WaitingCount));
            Assert.Equal(cover.Data, Assert.Single(_device.Storage.Records).Cover?.Data);
        }
    }

    /// <summary>
    /// If the cover is uploaded but the answer to its command is lost, the command keeps its place on the device. After a restart it is sent before
    /// every later change of the cover, so the later one wins, and its image is not uploaded again
    /// </summary>
    /// <param name="isSeries">Whether the cover belongs to the series instead of a volume</param>
    /// <param name="change">Later change</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, "Removal")]
    [InlineData(false, "AniList")]
    [InlineData(false, "Chosen")]
    [InlineData(false, "Deletion")]
    [InlineData(true, "Removal")]
    [InlineData(true, "AniList")]
    [InlineData(true, "Chosen")]
    [InlineData(true, "Deletion")]
    public async Task UploadedCoverKeepsItsPlaceAfterRestart(bool isSeries, string change)
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);

        var first = CreateCover();

        await ChooseAsync(isSeries, first);

        Assert.Null(Assert.Single(_device.Storage.Records).Cover);

        var expected = await ChangeCoverAsync(isSeries, change);

        Restart();

        // The later image fails once after the restart as well.
        _collection.StubCommands(_ => null);

        await LoadAsync();
        await ReconnectAsync();

        Assert.Single(Uploads, id => id == first.Id);
        Assert.Equal(first.Id, GetCoverImageId(SentCommands[0]));
        Assert.Equal(2, SentCommands.Count);
        AssertCover(isSeries, change, expected);
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// A cover that is not uploaded yet is dropped by every later change of the cover and by a deletion, in the store as well as on the device. It
    /// is never sent, not even after a restart, and nothing is reported
    /// </summary>
    /// <param name="isSeries">Whether the cover belongs to the series instead of a volume</param>
    /// <param name="change">Later change</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false, "Removal")]
    [InlineData(false, "AniList")]
    [InlineData(false, "Chosen")]
    [InlineData(false, "Deletion")]
    [InlineData(false, "DeletionOfEdition")]
    [InlineData(false, "DeletionOfSeries")]
    [InlineData(true, "Removal")]
    [InlineData(true, "AniList")]
    [InlineData(true, "Chosen")]
    [InlineData(true, "Deletion")]
    public async Task UnwantedCoverIsDropped(bool isSeries, string change)
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
        AnswerUploads(HttpStatusCode.ServiceUnavailable);

        var first = CreateCover();

        await ChooseAsync(isSeries, first);

        var expected = await ChangeCoverAsync(isSeries, change);

        Assert.Single(_device.Storage.Records);
        Assert.Equal(1, Store.WaitingCount);

        Restart();

        _collection.StubCommands(_ => null);

        await LoadAsync();

        var uploadCount = Uploads.Count;

        await ReconnectAsync();

        Assert.DoesNotContain(first.Id, Uploads.Skip(uploadCount));
        Assert.DoesNotContain(first.Id, SentCommands.Select(GetCoverImageId));
        AssertCover(isSeries, change, expected);
        Assert.Empty(Store.Refusals);
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// The answer to an upload that is still running is ignored if the cover was removed in the meantime
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task AnswerToDroppedUploadIsIgnored(HttpStatusCode statusCode)
    {
        await LoadAsync();

        var (requested, answer) = HoldUploads();

        var choice = ChooseAsync(_volume, CreateCover());

        await requested;

        await _device.Dispatcher.DispatchAsync([VolumeCommands.SetCover(_volume, null)]);

        answer.SetResult(new HttpResponseMessage(statusCode));

        Assert.Null((await choice).Results);
        Assert.Null(GetCover(_volume));
        Assert.Null(GetCoverImageId(Assert.Single(SentCommands)));
        Assert.Equal(0, Store.WaitingCount);
        Assert.Empty(Store.Refusals);
        Assert.Empty(_device.Storage.Records);
    }

    /// <summary>
    /// If the app is closed between the upload and the removal of the image from the device, the image is uploaded again, which the server answers
    /// with <c>204</c>, and the cover is assigned once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ImageIsUploadedAgainIfItWasNotRemovedFromDevice()
    {
        await LoadAsync();

        _server.Fail(HttpMethod.Post, CollectionServerStub.CommandsPath);
        _device.Storage.Hold(LocalStore.DropCoverImageFunction);

        var cover = CreateCover();

        await ChooseAsync(_volume, cover);

        Assert.NotNull(Assert.Single(_device.Storage.Records).Cover);

        Restart();

        AnswerUploads(HttpStatusCode.NoContent);
        _collection.StubCommands(_ => null);

        await LoadAsync();
        await ReconnectAsync();

        Assert.Equal([cover.Id, cover.Id], Uploads);
        Assert.Equal(cover.Id, GetCoverImageId(Assert.Single(SentCommands)));
        Assert.Equal(cover.Id, GetCover(_volume));
    }

    /// <summary>
    /// A failed upload is repeated with the same identifier and a delay that doubles. An image that always fails does not hold up another one: every
    /// round tries all images
    /// </summary>
    /// <param name="failure">Kind of the failure</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("Error")]
    [InlineData("Timeout")]
    [InlineData("NoConnection")]
    public async Task FailedUploadIsRepeatedWithGrowingDelay(string failure)
    {
        await LoadAsync();

        var failing = CreateCover();
        var later = CreateCover();

        _server.RespondToPrefix(HttpMethod.Put,
                                CoversPath,
                                _ => failure switch
                                     {
                                         "Timeout" => throw new TaskCanceledException(),
                                         "NoConnection" => throw new HttpRequestException("The server cannot be reached."),
                                         _ => new HttpResponseMessage(HttpStatusCode.InternalServerError)
                                     });

        await ChooseAsync(_volume, failing);
        await ChooseAsync(_other, later);

        Assert.Equal([failing.Id, later.Id], Uploads);

        foreach (var delay in new[] { 5, 10, 20 })
        {
            var uploadCount = Uploads.Count;

            _timeProvider.Advance(TimeSpan.FromSeconds(delay - 1));

            await Polling.SettleAsync();

            Assert.Equal(uploadCount, Uploads.Count);

            _timeProvider.Advance(TimeSpan.FromSeconds(1));

            await Polling.UntilAsync(() => Uploads.Count == uploadCount + 2);
            await Polling.SettleAsync();

            Assert.Equal([failing.Id, later.Id], Uploads.Skip(uploadCount));
        }

        // The first image still fails, but the second one is uploaded and assigned.
        _server.Respond(HttpMethod.Put, $"{CoversPath}{later.Id}", HttpStatusCode.Created);
        _timeProvider.Advance(TimeSpan.FromSeconds(40));

        await Polling.UntilAsync(() => GetCover(_other) == later.Id);

        Assert.Equal((_volume.CoverImageId, true), (GetCover(_volume), Store.HasWaitingCover(_volume.Id)));
        Assert.Empty(Store.Refusals);

        // The success starts again with the shortest delay.
        _server.Respond(HttpMethod.Put, $"{CoversPath}{failing.Id}", HttpStatusCode.Created);

        await Polling.SettleAsync();

        _timeProvider.Advance(TimeSpan.FromSeconds(5));

        await Polling.UntilAsync(() => GetCover(_volume) == failing.Id);
    }

    /// <summary>
    /// Other changes are sent while an upload is running and after it has failed, and they do not start the upload again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RunningOrFailingUploadDoesNotDelayOtherCommands()
    {
        await LoadAsync();

        var (requested, answer) = HoldUploads();

        var choice = ChooseAsync(_volume, CreateCover());

        await requested;

        Assert.NotNull((await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered)])).Results);
        Assert.Equal(VolumeStatus.Ordered, Store.FindVolume(_volume.Id)?.Status);
        Assert.False(choice.IsCompleted);

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        Assert.Null((await choice).Results);
        Assert.NotNull((await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_other, VolumeStatus.Ordered)])).Results);

        await Polling.SettleAsync();

        Assert.Single(Uploads);
        Assert.Equal(1, Store.WaitingCount);
        Assert.Equal(2, SentCommands.Count);
    }

    /// <summary>
    /// A newly chosen cover is tried at once, although an earlier one waits for its next attempt
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NewCoverIsTriedAtOnce()
    {
        await LoadAsync();

        AnswerUploads(HttpStatusCode.ServiceUnavailable);

        var failing = CreateCover();

        await ChooseAsync(_volume, failing);

        AnswerUploads(HttpStatusCode.Created);

        var cover = CreateCover();

        Assert.NotNull((await ChooseAsync(_other, cover)).Results);
        Assert.Equal([failing.Id, cover.Id], Uploads);
        Assert.Equal(cover.Id, GetCover(_other));
    }

    /// <summary>
    /// A permanent refusal is final: the image is not uploaded again, its command is never sent, the previous cover is kept, and the refusal is
    /// reported without the image until it is dismissed, also after a restart
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="reason">Expected reason</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Conflict, OutboxRefusalReason.CoverConflict)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, OutboxRefusalReason.CoverTooLarge)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, OutboxRefusalReason.CoverUnsupported)]
    public async Task RefusedCoverIsNotSentAgain(HttpStatusCode statusCode, OutboxRefusalReason reason)
    {
        await LoadAsync();

        AnswerUploads(statusCode);

        var submission = await ChooseAsync(_volume, CreateCover());

        Assert.NotNull(submission.Results);
        Assert.Equal(SyncCommandStatus.Rejected, Assert.Single(submission.Results).Status);

        AssertRefused();
        Restart();

        await LoadAsync();

        _timeProvider.Advance(TimeSpan.FromHours(1));
        _device.Connectivity.OnConnectivityChanged(false);
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.SettleAsync();

        AssertRefused();

        await _device.Dispatcher.DismissRefusalsAsync(Store.Refusals.ToList());

        Assert.Empty(_device.Storage.Records);

        void AssertRefused()
        {
            var refusal = Assert.Single(Store.Refusals);
            var record = Assert.Single(_device.Storage.Records);

            Assert.Equal((_volume.Id, reason), (refusal.Command?.EntityId, refusal.Reason));
            Assert.Equal((null, reason.ToString()), (record.Cover, record.Refusal));
            Assert.Equal((_volume.CoverImageId, false, 0), (GetCover(_volume), Store.HasWaitingCover(_volume.Id), Store.WaitingCount));
            Assert.Single(Uploads);
            Assert.Empty(SentCommands);
        }
    }

    /// <summary>
    /// A refused cover does not prevent the changes before and after it, also of the same volume, and another cover from being saved
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RefusedCoverDoesNotBlockOtherCommands()
    {
        await LoadAsync();

        Disconnect();

        var refused = CreateCover();
        var accepted = CreateCover();

        await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_volume, VolumeStatus.Ordered)]);
        await ChooseAsync(_volume, refused);
        await ChooseAsync(_other, accepted);
        await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_other, VolumeStatus.Wishlist)]);

        Restart();

        Assert.False(await _device.SyncService.PullAsync());

        _server.Respond(HttpMethod.Put, $"{CoversPath}{refused.Id}", HttpStatusCode.UnsupportedMediaType);

        await ReconnectAsync();

        Assert.Equal((VolumeStatus.Ordered, _volume.CoverImageId), (Store.FindVolume(_volume.Id)?.Status, GetCover(_volume)));
        Assert.Equal((VolumeStatus.Wishlist, accepted.Id), (Store.FindVolume(_other.Id)?.Status, GetCover(_other)));
        Assert.Equal(refused.Id, GetCoverImageId(Assert.Single(Store.Refusals).Command));
        Assert.Single(Uploads.TakeLast(2), id => id == refused.Id);
    }

    /// <summary>
    /// Everything the user has changed of the volume besides the refused cover is applied without a conflict, because the commands are based on the
    /// version of the server and not on one that contains the waiting cover
    /// </summary>
    /// <param name="isRefused">Whether the cover is refused in the end</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OtherChangesOfVolumeAreApplied(bool isRefused)
    {
        await LoadAsync();

        AnswerUploads(HttpStatusCode.ServiceUnavailable);

        var cover = CreateCover();

        await ChooseAsync(_volume, cover);

        Assert.Equal(_volume, Store.FindVolume(_volume.Id));

        var submission = await _device.Dispatcher.DispatchAsync([
                                                                    VolumeCommands.SetStatus(Store.FindVolume(_volume.Id)!, VolumeStatus.Ordered),
                                                                    new UpdateVolumeCommand
                                                                    {
                                                                        EntityId = _volume.Id,
                                                                        BaseVersion = 2,
                                                                        Number = _volume.Number,
                                                                        Label = "Label"
                                                                    }
                                                                ]);

        Assert.NotNull(submission.Results);
        Assert.All(submission.Results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));

        AnswerUploads(isRefused ? HttpStatusCode.Conflict : HttpStatusCode.Created);
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await Polling.UntilAsync(() => Store.WaitingCount == 0);

        Assert.Equal((VolumeStatus.Ordered, "Label", isRefused ? _volume.CoverImageId : cover.Id),
                     (Store.FindVolume(_volume.Id)?.Status, Store.FindVolume(_volume.Id)?.Label, GetCover(_volume)));
        Assert.Equal(isRefused ? 1 : 0, Store.Refusals.Count);
    }

    /// <summary>
    /// The cover of a volume that is still waiting to be created is assigned after the creation, although its image may be uploaded before
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverOfNewVolumeFollowsCreation()
    {
        await LoadAsync();

        Disconnect();

        var create = new CreateVolumeCommand
                     {
                         EntityId = Guid.CreateVersion7(),
                         BaseVersion = 0,
                         EditionId = _edition.Id,
                         Number = 3
                     };

        await _device.Dispatcher.DispatchAsync([create]);

        var cover = CreateCover();
        var created = Store.FindVolume(create.EntityId);

        Assert.NotNull(created);

        await ChooseAsync(created, cover);

        Restart();

        Assert.False(await _device.SyncService.PullAsync());

        await ReconnectAsync();

        Assert.Equal([create.EntityId, create.EntityId], SentCommands.Select(command => command.EntityId));
        Assert.IsType<CreateVolumeCommand>(SentCommands[0]);
        Assert.Equal(cover.Id, Store.FindVolume(create.EntityId)?.CoverImageId);
        Assert.Empty(Store.Refusals);
    }

    /// <summary>
    /// A cover of a volume that somebody else has deleted is not dropped silently: the refusal of the server is reported
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CoverOfVolumeDeletedElsewhereIsReported()
    {
        await LoadAsync();

        AnswerUploads(HttpStatusCode.ServiceUnavailable);

        await ChooseAsync(_volume, CreateCover());

        _collection.Store(_volume with
                                  {
                                      IsDeleted = true
                                  });
        _collection.StubCommands(command => command.EntityId == _volume.Id ? SyncCommandError.Deleted : null);

        // The pull after another change shows the deletion.
        await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_other, VolumeStatus.Ordered)]);
        await _device.Dispatcher.DispatchAsync([VolumeCommands.SetStatus(_other, VolumeStatus.Wishlist)]);

        Assert.Null(Store.FindVolume(_volume.Id));
        Assert.Equal(1, Store.WaitingCount);

        AnswerUploads(HttpStatusCode.Created);
        _timeProvider.Advance(TimeSpan.FromSeconds(RetryTimer.InitialDelaySeconds));

        await Polling.UntilAsync(() => Store.Refusals.Count == 1);

        Assert.Equal(OutboxRefusalReason.Deleted, Store.Refusals[0].Reason);
    }

    /// <summary>
    /// Creates an image
    /// </summary>
    /// <returns>The image with bytes that are no valid UTF-8</returns>
    private static CoverUpload CreateCover()
    {
        return new CoverUpload
               {
                   Id = Guid.CreateVersion7(),
                   ContentType = "image/jpeg",
                   Data = [0xFF, 0xD8, 0x80, 0x00, 0x41]
               };
    }

    /// <summary>
    /// Gets the cover a command assigns
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns>The identifier of the cover, or <see langword="null"/> if the command assigns none</returns>
    private static Guid? GetCoverImageId(SyncCommand? command)
    {
        return command switch
               {
                   SetVolumeCoverCommand volume => volume.CoverImageId,
                   SetSeriesCoverCommand series => series.CoverImageId,
                   _ => null
               };
    }

    /// <summary>
    /// Gets the visible cover of a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <returns>The identifier of the cover, or <see langword="null"/> if it has none</returns>
    private Guid? GetCover(VolumeDto volume)
    {
        return Store.FindVolume(volume.Id)?.CoverImageId;
    }

    /// <summary>
    /// Starts the app with a server that answers pulls
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadAsync()
    {
        Assert.True(await _device.SyncService.PullAsync());
    }

    /// <summary>
    /// Chooses a cover for a volume
    /// </summary>
    /// <param name="volume">Volume</param>
    /// <param name="cover">Image</param>
    /// <returns>The command after the first attempt</returns>
    private Task<CommandSubmission> ChooseAsync(VolumeDto volume, CoverUpload cover)
    {
        return _device.Dispatcher.DispatchAsync([VolumeCommands.SetCover(volume, cover.Id)], cover);
    }

    /// <summary>
    /// Chooses a cover for the series or the volume
    /// </summary>
    /// <param name="isSeries">Whether the cover belongs to the series</param>
    /// <param name="cover">Image</param>
    /// <returns>The command after the first attempt</returns>
    private Task<CommandSubmission> ChooseAsync(bool isSeries, CoverUpload cover)
    {
        return isSeries
                   ? _device.Dispatcher.DispatchAsync([SeriesCommands.SetCover(_series, cover.Id)], cover)
                   : ChooseAsync(_volume, cover);
    }

    /// <summary>
    /// Changes the cover of the series or the volume once more, or deletes the entity. The upload of another chosen cover fails at first
    /// </summary>
    /// <param name="isSeries">Whether the cover belongs to the series</param>
    /// <param name="change">Kind of the change</param>
    /// <returns>The identifier of the expected cover, or <see langword="null"/> if there is none</returns>
    private async Task<Guid?> ChangeCoverAsync(bool isSeries, string change)
    {
        if (change == "Chosen")
        {
            var cover = CreateCover();

            AnswerUploads(HttpStatusCode.ServiceUnavailable);

            await ChooseAsync(isSeries, cover);

            return cover.Id;
        }

        Guid? coverImageId = change == "AniList"
                                 ? Guid.CreateVersion7()
                                 : null;
        SyncCommand command = change switch
                              {
                                  "Deletion" => isSeries
                                                    ? SeriesCommands.Delete(_series)
                                                    : VolumeCommands.Delete(_volume),
                                  "DeletionOfEdition" => new DeleteEditionCommand
                                                         {
                                                             EntityId = _edition.Id,
                                                             BaseVersion = _edition.Version
                                                         },
                                  "DeletionOfSeries" => SeriesCommands.Delete(_series),
                                  _ => isSeries
                                           ? SeriesCommands.SetCover(_series, coverImageId)
                                           : VolumeCommands.SetCover(_volume, coverImageId)
                              };

        await _device.Dispatcher.DispatchAsync([command]);

        return coverImageId;
    }

    /// <summary>
    /// Asserts that the later change is the one the server ends with
    /// </summary>
    /// <param name="isSeries">Whether the cover belongs to the series</param>
    /// <param name="change">Kind of the change</param>
    /// <param name="expected">Identifier of the expected cover, or <see langword="null"/> if there is none</param>
    private void AssertCover(bool isSeries, string change, Guid? expected)
    {
        var exists = isSeries
                         ? Store.FindSeries(_series.Id) != null
                         : Store.FindVolume(_volume.Id) != null;
        var coverImageId = isSeries
                               ? Store.FindSeries(_series.Id)?.CoverImageId
                               : GetCover(_volume);

        Assert.Equal((change.StartsWith("Deletion", StringComparison.Ordinal) == false, expected), (exists, coverImageId));
    }

    /// <summary>
    /// Answers all uploads in the same way
    /// </summary>
    /// <param name="statusCode">Status code</param>
    private void AnswerUploads(HttpStatusCode statusCode)
    {
        _server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(statusCode));
    }

    /// <summary>
    /// Holds back the answers to uploads
    /// </summary>
    /// <returns>A <see cref="Task"/> that ends when the server has received an upload, and the answer</returns>
    private (Task Requested, TaskCompletionSource<HttpResponseMessage> Answer) HoldUploads()
    {
        var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);

        _server.RespondToPrefixAsync(HttpMethod.Put,
                                     CoversPath,
                                     _ =>
                                     {
                                         requested.TrySetResult();

                                         return answer.Task;
                                     });

        return (requested.Task, answer);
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
        _server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => throw new HttpRequestException("The server cannot be reached."));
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
        AnswerUploads(HttpStatusCode.Created);
        _device.Connectivity.OnConnectivityChanged(false);
        _device.Connectivity.OnConnectivityChanged(true);

        await Polling.UntilAsync(() => Store.IsLoaded && Store.WaitingCount == 0 && _device.Storage.Records.All(record => record.Refusal != null));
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