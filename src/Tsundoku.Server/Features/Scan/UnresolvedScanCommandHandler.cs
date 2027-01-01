using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Scan;

/// <summary>
/// Applies the commands of unresolved scans to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes. Every user
/// can resolve and dismiss the scans of all users.
/// </remarks>
public sealed class UnresolvedScanCommandHandler
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Provides the user who sent the command
    /// </summary>
    private readonly IAuditUserProvider _auditUserProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UnresolvedScanCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="auditUserProvider">Provides the user who sent the command</param>
    public UnresolvedScanCommandHandler(TsundokuDbContext context, IAuditUserProvider auditUserProvider)
    {
        _context = context;
        _auditUserProvider = auditUserProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Stores a scan of the signed-in user
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> CreateAsync(CreateUnresolvedScanCommand command, CancellationToken cancellationToken)
    {
        if (_auditUserProvider.GetCurrentUserId() is not { } userId
            || await _context.AppUsers.AnyAsync(user => user.Id == userId, cancellationToken) == false)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (await _context.UnresolvedScans.FindIncludingDeletedAsync(command.EntityId, cancellationToken) != null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        _context.UnresolvedScans.Add(new UnresolvedScan
                                     {
                                         Id = command.EntityId,
                                         Isbn = command.Isbn,

                                         // The database driver only accepts points in time without an offset.
                                         ScannedAt = command.ScannedAt.ToUniversalTime(),
                                         UserId = userId
                                     });

        return SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Resolves a scan with the volume that has its ISBN
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    /// <remarks>
    /// The commands of a request are not atomic together. The check of the ISBN keeps the scan open if the assignment before it was rejected.
    /// </remarks>
    public async Task<SyncCommandOutcome> ResolveAsync(ResolveUnresolvedScanCommand command, CancellationToken cancellationToken)
    {
        var scan = await _context.UnresolvedScans.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (scan == null || scan.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(scan);
        }

        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.VolumeId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        if (volume.Isbn != scan.Isbn)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.IsbnMismatch);
        }

        scan.ResolvedVolumeId = volume.Id;

        return SyncCommandOutcome.Changed(command, scan);
    }

    /// <summary>
    /// Deletes a scan without resolving it
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    public async Task<SyncCommandOutcome> DismissAsync(DismissUnresolvedScanCommand command, CancellationToken cancellationToken)
    {
        var scan = await _context.UnresolvedScans.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (scan == null)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        if (scan.IsDeleted)
        {
            return SyncCommandOutcome.Applied();
        }

        _context.UnresolvedScans.Remove(scan);

        return SyncCommandOutcome.Changed(command, scan);
    }

    #endregion // Methods
}