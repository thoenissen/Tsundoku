using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Applies the commands of manual read states to the tracked entities
/// </summary>
/// <remarks>
/// The <see cref="SyncCommandExecutor"/> validates the commands, serializes them with every other writer and saves the changes.
/// </remarks>
public sealed class VolumeReadOverrideCommandHandler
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
    /// Initializes a new instance of the <see cref="VolumeReadOverrideCommandHandler"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="auditUserProvider">Provides the user who sent the command</param>
    public VolumeReadOverrideCommandHandler(TsundokuDbContext context, IAuditUserProvider auditUserProvider)
    {
        _context = context;
        _auditUserProvider = auditUserProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Sets, changes or removes the override of the signed-in user for a volume
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    /// <remarks>
    /// An existing override is found by the user and the volume instead of its identifier. If two devices of a user each create an
    /// override, the later command therefore changes the first override and is a conflict.
    /// </remarks>
    public async Task<SyncCommandOutcome> SetAsync(SetVolumeReadOverrideCommand command, CancellationToken cancellationToken)
    {
        // Users only decide about their own read state.
        if (command.UserId != _auditUserProvider.GetCurrentUserId())
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.Invalid);
        }

        if (await _context.AppUsers.AnyAsync(user => user.Id == command.UserId, cancellationToken) == false)
        {
            return SyncCommandOutcome.Rejected(SyncCommandError.NotFound);
        }

        var volume = await _context.Volumes.FindIncludingDeletedAsync(command.VolumeId, cancellationToken);

        if (volume == null || volume.IsDeleted)
        {
            return SyncCommandOutcome.Unavailable(volume);
        }

        var current = await _context.VolumeReadOverrides
                                    .SingleOrDefaultAsync(readOverride => readOverride.UserId == command.UserId && readOverride.VolumeId == command.VolumeId, cancellationToken);

        if (current != null)
        {
            return Change(current, command);
        }

        return command.IsRead is { } isRead
                   ? await AddAsync(command, isRead, cancellationToken)
                   : SyncCommandOutcome.Applied();
    }

    /// <summary>
    /// Changes or removes an override
    /// </summary>
    /// <param name="current">Override</param>
    /// <param name="command">Command</param>
    /// <returns>The outcome</returns>
    private SyncCommandOutcome Change(VolumeReadOverride current, SetVolumeReadOverrideCommand command)
    {
        if (command.IsRead is { } isRead)
        {
            current.IsRead = isRead;
        }
        else
        {
            _context.VolumeReadOverrides.Remove(current);
        }

        return SyncCommandOutcome.Changed(command, current);
    }

    /// <summary>
    /// Adds an override unless its identifier is already used
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="isRead">Whether the user has read the volume</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    /// <remarks>
    /// The identifier of a removed override means that the user changed it without knowing about the removal, which stands.
    /// </remarks>
    private async Task<SyncCommandOutcome> AddAsync(SetVolumeReadOverrideCommand command, bool isRead, CancellationToken cancellationToken)
    {
        var existing = await _context.VolumeReadOverrides.FindIncludingDeletedAsync(command.EntityId, cancellationToken);

        if (existing != null)
        {
            return existing.IsDeleted
                       ? SyncCommandOutcome.Unavailable(existing)
                       : SyncCommandOutcome.Rejected(SyncCommandError.AlreadyExists);
        }

        _context.VolumeReadOverrides.Add(new VolumeReadOverride
                                         {
                                             Id = command.EntityId,
                                             UserId = command.UserId,
                                             VolumeId = command.VolumeId,
                                             IsRead = isRead
                                         });

        return SyncCommandOutcome.Applied();
    }

    #endregion // Methods
}