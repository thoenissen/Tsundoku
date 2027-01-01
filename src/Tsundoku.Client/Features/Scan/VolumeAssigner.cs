using Tsundoku.Client.Features.Metadata;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Assigns the ISBN of an unresolved scan to a volume and then receives the volume
/// </summary>
/// <remarks>
/// As a service it finishes an assignment after the user has left the page or scanned the next book. The volume is received after the
/// answer, so a rejected assignment never receives a volume.
/// </remarks>
public sealed class VolumeAssigner
{
    #region Fields

    /// <summary>
    /// Collection containing the volumes
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Changes the collection
    /// </summary>
    private readonly CommandDispatcher _dispatcher;

    /// <summary>
    /// Stores the covers of the lookup
    /// </summary>
    private readonly MetadataClient _metadataClient;

    /// <summary>
    /// Keeps the running and unanswered assignments
    /// </summary>
    private readonly UnresolvedScanQueue _queue;

    /// <summary>
    /// Receives the volumes
    /// </summary>
    private readonly ScanSession _session;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeAssigner"/> class
    /// </summary>
    /// <param name="store">Collection containing the volumes</param>
    /// <param name="dispatcher">Changes the collection</param>
    /// <param name="metadataClient">Stores the covers of the lookup</param>
    /// <param name="queue">Keeps the running and unanswered assignments</param>
    /// <param name="session">Receives the volumes</param>
    public VolumeAssigner(CollectionStore store, CommandDispatcher dispatcher, MetadataClient metadataClient, UnresolvedScanQueue queue, ScanSession session)
    {
        _store = store;
        _dispatcher = dispatcher;
        _metadataClient = metadataClient;
        _queue = queue;
        _session = session;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets a release date of which the source knows the day
    /// </summary>
    /// <param name="date">Release date of the lookup</param>
    /// <returns>The date, or <see langword="null"/> if it is unknown or incomplete</returns>
    public static DateOnly? GetFullDate(MetadataReleaseDate? date)
    {
        return date is { Month: { } month, Day: { } day }
                   ? new DateOnly(date.Year, month, day)
                   : null;
    }

    /// <summary>
    /// Assigns an ISBN to an existing volume, which only gets a cover and a release date of the lookup if it has none and keeps all its other values
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="volume">Volume in the version the user has seen</param>
    /// <param name="takesCover">Whether the volume should get the cover of the lookup</param>
    /// <param name="releaseDate">Release date the volume should get, or <see langword="null"/> if there is none</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The cover is stored first: if the app is closed while a slow cover is loading, the scan is still open. A cover that cannot be stored
    /// does not stop the assignment.
    /// </remarks>
    public async Task AssignAsync(string isbn, VolumeDto volume, bool takesCover, DateOnly? releaseDate)
    {
        if (_queue.BeginAssignment(isbn, volume.Id, takesCover) is not { } assignment)
        {
            return;
        }

        await _queue.WaitUntilSentAsync(isbn);

        if (takesCover)
        {
            var coverImageId = Guid.CreateVersion7();

            if (await _metadataClient.StoreCoverAsync(isbn, coverImageId))
            {
                assignment.CoverImageId = coverImageId;
            }
        }

        // Storing the cover takes time in which the volume can have changed, so the command carries the current values. It is still based on the
        // version the user has seen: the server logs the conflict, also if the volume has got another ISBN, which the confirmed one replaces.
        var current = _store.FindVolume(volume.Id) ?? volume;
        var command = VolumeCommands.AssignIsbn(current, isbn, releaseDate) with
                                                                            {
                                                                                BaseVersion = volume.Version
                                                                            };

        assignment.Commands = [command, .. _queue.CreateResolveCommands(isbn, volume.Id)];

        await SendAsync(isbn, assignment);
    }

    /// <summary>
    /// Creates a volume with an ISBN and, as far as the lookup has found them, its cover and its release date
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="number">Number of the volume</param>
    /// <param name="metadata">Result of the lookup, or <see langword="null"/> if there is none</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task CreateAsync(string isbn, Guid editionId, decimal number, IsbnMetadataResponse? metadata)
    {
        var volumeId = Guid.CreateVersion7();

        if (_queue.BeginAssignment(isbn, volumeId, metadata?.CoverImageUrl != null) is not { } assignment)
        {
            return;
        }

        await _queue.WaitUntilSentAsync(isbn);

        var commands = new List<SyncCommand>
                       {
                           new CreateVolumeCommand
                           {
                               EntityId = volumeId,
                               BaseVersion = 0,
                               EditionId = editionId,
                               Number = number,
                               Isbn = isbn,
                               ReleaseDate = GetFullDate(metadata?.ReleaseDate)
                           }
                       };

        if (assignment.IsCoverExpected)
        {
            var coverImageId = Guid.CreateVersion7();

            // The server rejects a command with a cover that is not stored. Without the cover the volume is created all the same.
            if (await _metadataClient.StoreCoverAsync(isbn, coverImageId))
            {
                commands.Add(new SetVolumeCoverCommand
                             {
                                 EntityId = volumeId,
                                 BaseVersion = 1,
                                 CoverImageId = coverImageId
                             });
            }
        }

        commands.AddRange(_queue.CreateResolveCommands(isbn, volumeId));

        assignment.Commands = commands;

        await SendAsync(isbn, assignment);
    }

    /// <summary>
    /// Sends the commands of an unanswered assignment again
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task RetryAsync(string isbn)
    {
        if (_queue.RepeatAssignment(isbn) is { } assignment)
        {
            await SendAsync(isbn, assignment);
        }
    }

    /// <summary>
    /// Sends the commands of an assignment, and if the volume has got the ISBN, adds its cover and receives it
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="assignment">Running assignment</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Only the command of the volume decides about the success. Without an answer, the pull after it can show that the ISBN was assigned.
    /// The cover of an existing volume has a request of its own, because the server executes every command of a request, also after a rejected one:
    /// the volume would get the cover of an ISBN it did not get. The assignment is running until then, so a scan of the same ISBN changes nothing.
    /// </remarks>
    private async Task SendAsync(string isbn, UnresolvedScanAssignment assignment)
    {
        var results = await _dispatcher.DispatchAsync(assignment.Commands);
        var isAssigned = results == null
                             ? _store.FindVolume(assignment.VolumeId)?.Isbn == isbn
                             : results[0].Status != SyncCommandStatus.Rejected;

        if (isAssigned
            && assignment.CoverImageId is { } coverImageId
            && _store.FindVolume(assignment.VolumeId) is { CoverImageId: null } volume)
        {
            await _dispatcher.DispatchAsync([VolumeCommands.SetCover(volume, coverImageId)]);
        }

        _queue.EndAssignment(isbn, results, isAssigned);

        if (isAssigned)
        {
            _session.ReceiveAssigned(isbn, assignment.IsCoverExpected && _store.FindVolume(assignment.VolumeId)?.CoverImageId == null);
        }
    }

    #endregion // Methods
}