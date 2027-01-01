using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Orders;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Scan;
using Tsundoku.Server.Features.Series;
using Tsundoku.Server.Features.Volumes;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Server.Features.Sync;

/// <summary>
/// Executes the commands sent by the clients
/// </summary>
/// <remarks>
/// Every command runs in its own transaction, which first takes the lock shared by all writers of synchronized entities.
/// The checks of a command are therefore free of races, and a command never fails because of a simultaneous change.
/// </remarks>
public sealed class SyncCommandExecutor
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Executes the commands of series
    /// </summary>
    private readonly SeriesCommandHandler _seriesHandler;

    /// <summary>
    /// Executes the commands of editions
    /// </summary>
    private readonly EditionCommandHandler _editionHandler;

    /// <summary>
    /// Executes the commands of volumes
    /// </summary>
    private readonly VolumeCommandHandler _volumeHandler;

    /// <summary>
    /// Executes the commands of orders
    /// </summary>
    private readonly OrderCommandHandler _orderHandler;

    /// <summary>
    /// Executes the commands of manual read states
    /// </summary>
    private readonly VolumeReadOverrideCommandHandler _readOverrideHandler;

    /// <summary>
    /// Executes the commands of unresolved scans
    /// </summary>
    private readonly UnresolvedScanCommandHandler _unresolvedScanHandler;

    /// <summary>
    /// Provides the point in time at which a command is applied
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Provides the user written to the log
    /// </summary>
    private readonly IAuditUserProvider _auditUserProvider;

    /// <summary>
    /// Logger of the executor
    /// </summary>
    private readonly ILogger<SyncCommandExecutor> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncCommandExecutor"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="seriesHandler">Executes the commands of series</param>
    /// <param name="editionHandler">Executes the commands of editions</param>
    /// <param name="volumeHandler">Executes the commands of volumes</param>
    /// <param name="orderHandler">Executes the commands of orders</param>
    /// <param name="readOverrideHandler">Executes the commands of manual read states</param>
    /// <param name="unresolvedScanHandler">Executes the commands of unresolved scans</param>
    /// <param name="timeProvider">Provides the point in time at which a command is applied</param>
    /// <param name="auditUserProvider">Provides the user written to the log</param>
    /// <param name="logger">Logger of the executor</param>
    public SyncCommandExecutor(TsundokuDbContext context,
                               SeriesCommandHandler seriesHandler,
                               EditionCommandHandler editionHandler,
                               VolumeCommandHandler volumeHandler,
                               OrderCommandHandler orderHandler,
                               VolumeReadOverrideCommandHandler readOverrideHandler,
                               UnresolvedScanCommandHandler unresolvedScanHandler,
                               TimeProvider timeProvider,
                               IAuditUserProvider auditUserProvider,
                               ILogger<SyncCommandExecutor> logger)
    {
        _context = context;
        _seriesHandler = seriesHandler;
        _editionHandler = editionHandler;
        _volumeHandler = volumeHandler;
        _orderHandler = orderHandler;
        _readOverrideHandler = readOverrideHandler;
        _unresolvedScanHandler = unresolvedScanHandler;
        _timeProvider = timeProvider;
        _auditUserProvider = auditUserProvider;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Executes commands one after another
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>One result per command, in the order of the commands</returns>
    /// <remarks>
    /// If the execution fails unexpectedly, the commands finished before stay applied. Repeating all commands reports them as
    /// <see cref="SyncCommandStatus.Duplicate"/>.
    /// </remarks>
    public async Task<IReadOnlyList<SyncCommandResult>> ExecuteAsync(IReadOnlyList<SyncCommand> commands, CancellationToken cancellationToken = default)
    {
        var results = new List<SyncCommandResult>(commands.Count);

        foreach (var command in commands)
        {
            var outcome = await ExecuteAsync(command, cancellationToken);

            LogOverruledChange(command, outcome);

            results.Add(new SyncCommandResult
                        {
                            CommandId = command.CommandId,
                            Status = outcome.Status,
                            Error = outcome.Error
                        });
        }

        return results;
    }

    /// <summary>
    /// Validates and executes a command
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    private async Task<SyncCommandOutcome> ExecuteAsync(SyncCommand command, CancellationToken cancellationToken)
    {
        if (SyncCommandValidator.Validate(command) is { } error)
        {
            return SyncCommandOutcome.Rejected(error);
        }

        try
        {
            return await ExecuteInTransactionAsync(command, cancellationToken);
        }
        finally
        {
            // Entities of a command must not leak into the next one, which reads the current state again.
            _context.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Executes a valid command unless it was already applied, and records it together with its change
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    private async Task<SyncCommandOutcome> ExecuteInTransactionAsync(SyncCommand command, CancellationToken cancellationToken)
    {
        await using (var transaction = await _context.Database.BeginTransactionAsync(cancellationToken))
        {
            await _context.Database.AcquireChangeSequenceLockAsync(cancellationToken);

            if (await _context.CommandLogs.AnyAsync(entry => entry.CommandId == command.CommandId, cancellationToken))
            {
                return SyncCommandOutcome.Duplicate();
            }

            var outcome = await HandleAsync(command, cancellationToken);

            if (outcome.Status == SyncCommandStatus.Rejected)
            {
                return outcome;
            }

            _context.CommandLogs.Add(new CommandLog
                                     {
                                         CommandId = command.CommandId,
                                         AppliedAt = _timeProvider.GetUtcNow()
                                     });

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return outcome;
        }
    }

    /// <summary>
    /// Applies a command to the tracked entities
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome</returns>
    private Task<SyncCommandOutcome> HandleAsync(SyncCommand command, CancellationToken cancellationToken)
    {
        return command switch
               {
                   CreateSeriesCommand create => _seriesHandler.CreateAsync(create, cancellationToken),
                   UpdateSeriesCommand update => _seriesHandler.UpdateAsync(update, cancellationToken),
                   DeleteSeriesCommand delete => _seriesHandler.DeleteAsync(delete, cancellationToken),
                   SetSeriesCoverCommand cover => _seriesHandler.SetCoverAsync(cover, cancellationToken),
                   CreateEditionCommand create => _editionHandler.CreateAsync(create, cancellationToken),
                   UpdateEditionCommand update => _editionHandler.UpdateAsync(update, cancellationToken),
                   DeleteEditionCommand delete => _editionHandler.DeleteAsync(delete, cancellationToken),
                   CreateVolumeCommand create => _volumeHandler.CreateAsync(create, cancellationToken),
                   UpdateVolumeCommand update => _volumeHandler.UpdateAsync(update, cancellationToken),
                   DeleteVolumeCommand delete => _volumeHandler.DeleteAsync(delete, cancellationToken),
                   SetVolumeStatusCommand status => _volumeHandler.SetStatusAsync(status, cancellationToken),
                   SetVolumeCoverCommand cover => _volumeHandler.SetCoverAsync(cover, cancellationToken),
                   MarkVolumeReceivedCommand received => _volumeHandler.MarkReceivedAsync(received, cancellationToken),
                   SetVolumeReadOverrideCommand readOverride => _readOverrideHandler.SetAsync(readOverride, cancellationToken),
                   CreateOrderCommand create => _orderHandler.CreateAsync(create, cancellationToken),
                   UpdateOrderCommand update => _orderHandler.UpdateAsync(update, cancellationToken),
                   DeleteOrderCommand delete => _orderHandler.DeleteAsync(delete, cancellationToken),
                   AddOrderItemCommand add => _orderHandler.AddItemAsync(add, cancellationToken),
                   UpdateOrderItemCommand update => _orderHandler.UpdateItemAsync(update, cancellationToken),
                   CancelOrderItemCommand cancel => _orderHandler.CancelItemAsync(cancel, cancellationToken),
                   CreateUnresolvedScanCommand create => _unresolvedScanHandler.CreateAsync(create, cancellationToken),
                   ResolveUnresolvedScanCommand resolve => _unresolvedScanHandler.ResolveAsync(resolve, cancellationToken),
                   DismissUnresolvedScanCommand dismiss => _unresolvedScanHandler.DismissAsync(dismiss, cancellationToken),
                   _ => throw new NotSupportedException($"The command type '{command.GetType().Name}' is not supported.")
               };
    }

    /// <summary>
    /// Logs a command that overwrote a newer change or was refused because of a deletion
    /// </summary>
    /// <param name="command">Command</param>
    /// <param name="outcome">Outcome of the command</param>
    private void LogOverruledChange(SyncCommand command, SyncCommandOutcome outcome)
    {
        if (outcome.Status == SyncCommandStatus.Conflict)
        {
            _logger.LogWarning("The command {CommandType} ({CommandId}) of the user {UserId} overwrote a newer change of the entity {EntityId}. It is based on version {BaseVersion}, the current version was {CurrentVersion}.",
                               command.GetType().Name,
                               command.CommandId,
                               _auditUserProvider.GetCurrentUserId(),
                               command.EntityId,
                               command.BaseVersion,
                               outcome.CurrentVersion);
        }
        else if (outcome.Error == SyncCommandError.Deleted)
        {
            _logger.LogWarning("The command {CommandType} ({CommandId}) of the user {UserId} for the entity {EntityId} was refused, because the entity, its parent or a volume to order is deleted. It is based on version {BaseVersion}, the deleted version is {CurrentVersion}.",
                               command.GetType().Name,
                               command.CommandId,
                               _auditUserProvider.GetCurrentUserId(),
                               command.EntityId,
                               command.BaseVersion,
                               outcome.CurrentVersion);
        }
    }

    #endregion // Methods
}