using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Features.Volumes;

/// <summary>
/// Applies the commands of volumes to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class VolumeCommandHandler
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Provides the point in time at which a volume is received
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="VolumeCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="timeProvider">Provides the point in time at which a volume is received</param>
    public VolumeCommandHandler(TsundokuDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateVolumeCommand command, CancellationToken cancellationToken)
    {
        if (await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        var edition = await _context.Editions.FindIncludingDeletedAsync(command.EditionId, cancellationToken);

        if (edition == null || edition.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(edition);
        }

        if (await IsIsbnUsedByOtherVolumeAsync(command, cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.DuplicateIsbn);
        }

        _context.Volumes.Add(new Volume
                             {
                                 Id = command.EntityId,
                                 EditionId = command.EditionId,
                                 Number = command.Number,
                                 Label = command.Label,
                                 Isbn = command.Isbn,
                                 ReleaseDate = command.ReleaseDate,
                                 ListPrice = command.ListPrice,
                                 Status = VolumeStatus.NotOwned
                             });

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Replaces the editable values of a volume except its status
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> UpdateAsync(UpdateVolumeCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        if (await IsIsbnUsedByOtherVolumeAsync(command, cancellationToken))
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.DuplicateIsbn);
        }

        volume.Number = command.Number;
        volume.Label = command.Label;
        volume.Isbn = command.Isbn;
        volume.ReleaseDate = command.ReleaseDate;
        volume.ListPrice = command.ListPrice;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Deletes a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DeleteAsync(DeleteVolumeCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (volume.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        _context.Volumes.Remove(volume);

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Changes the status of a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> SetStatusAsync(SetVolumeStatusCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        volume.ReceivedAt = VolumeReceipt.GetReceivedAt(volume.Status, volume.ReceivedAt, command.Status, _timeProvider.GetUtcNow());
        volume.Status = command.Status;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Assigns, replaces or removes the cover of a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> SetCoverAsync(SetVolumeCoverCommand command, CancellationToken cancellationToken)
    {
        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        if (command.CoverImageId != null
            && await _context.CoverImages.AnyAsync(image => image.Id == command.CoverImageId, cancellationToken) == false)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.CoverNotFound);
        }

        volume.CoverImageId = command.CoverImageId;

        return SyncCommandOutcome.Changed(command, volume);
    }

    /// <summary>
    /// Checks whether another volume that is not deleted has the ISBN of a command
    /// </summary>
    /// <param name="command">Command carrying the ISBN</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="true"/> if the ISBN is already used</returns>
    private async Task<bool> IsIsbnUsedByOtherVolumeAsync(VolumeDataCommand command, CancellationToken cancellationToken)
    {
        return command.Isbn != null
               && await _context.Volumes.AnyAsync(volume => volume.Isbn == command.Isbn && volume.Id != command.EntityId, cancellationToken);
    }

    #endregion // Methods
}