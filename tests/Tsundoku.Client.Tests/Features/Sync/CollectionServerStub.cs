using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Orders;
using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Scan;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Stubbed server that stores a collection, executes commands and returns the changes
/// </summary>
public sealed class CollectionServerStub
{
    #region Constants

    /// <summary>
    /// Path of the change feed
    /// </summary>
    public const string ChangesPath = "/api/sync/changes";

    /// <summary>
    /// Path of the commands
    /// </summary>
    public const string CommandsPath = "/api/sync/commands";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Answers the requests
    /// </summary>
    private readonly StubHttpMessageHandler _server;

    /// <summary>
    /// Collection stored on the server
    /// </summary>
    private readonly CollectionState _stored = new();

    /// <summary>
    /// Identifiers of the applied commands
    /// </summary>
    private readonly HashSet<Guid> _appliedCommandIds = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CollectionServerStub"/> class that applies every command
    /// </summary>
    /// <param name="server">Answers the requests</param>
    public CollectionServerStub(StubHttpMessageHandler server)
    {
        _server = server;

        StubCommands(_ => null);
        StubChanges();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Commands of every request that sent some
    /// </summary>
    public IReadOnlyList<IReadOnlyList<SyncCommand>> SentCommands => _server.Requests
                                                                            .Where(request => request.Path == CommandsPath)
                                                                            .Select(request => ReadCommands(request.Body))
                                                                            .ToList();

    /// <summary>
    /// Point in time at which the server applies commands, which only changes when a test changes it and limits the one of a receipt
    /// </summary>
    public DateTimeOffset Time { get; set; } = DateTimeOffset.UnixEpoch;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Stores entities, which replace the ones with the same identifier
    /// </summary>
    /// <param name="entities">Entities</param>
    public void Store(params SyncEntityDto[] entities)
    {
        foreach (var entity in entities)
        {
            switch (entity)
            {
                case SeriesDto series:
                    {
                        _stored.Series[series.Id] = series;
                    }
                    break;

                case EditionDto edition:
                    {
                        _stored.Editions[edition.Id] = edition;
                    }
                    break;

                case VolumeDto volume:
                    {
                        _stored.Volumes[volume.Id] = volume;
                    }
                    break;

                case OrderDto order:
                    {
                        _stored.Orders[order.Id] = order;
                    }
                    break;

                case OrderItemDto item:
                    {
                        _stored.OrderItems[item.Id] = item;
                    }
                    break;

                case ReadingProgressDto progress:
                    {
                        _stored.ReadingProgress[progress.Id] = progress;
                    }
                    break;

                case VolumeReadOverrideDto readOverride:
                    {
                        _stored.VolumeReadOverrides[readOverride.Id] = readOverride;
                    }
                    break;

                case UnresolvedScanDto scan:
                    {
                        _stored.UnresolvedScans[scan.Id] = scan;
                    }
                    break;

                case UserDto user:
                    {
                        _stored.Users[user.Id] = user;
                    }
                    break;

                default:
                    {
                        throw new NotSupportedException($"The entity type '{entity.GetType().Name}' is not supported.");
                    }
            }
        }
    }

    /// <summary>
    /// Lets the server execute commands
    /// </summary>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply it</param>
    public void StubCommands(Func<SyncCommand, SyncCommandError?> reject)
    {
        _server.Respond(HttpMethod.Post, CommandsPath, _ => CreateResponse(SentCommands[^1], reject));
    }

    /// <summary>
    /// Lets the server apply commands without the answer reaching the client
    /// </summary>
    /// <param name="onApplied">Called with the applied commands before the answer is lost</param>
    public void LoseAnswers(Action<IReadOnlyList<SyncCommand>>? onApplied = null)
    {
        _server.Respond(HttpMethod.Post,
                        CommandsPath,
                        _ =>
                        {
                            var commands = SentCommands[^1];

                            Apply(commands);
                            onApplied?.Invoke(commands);

                            throw new HttpRequestException("The answer is lost.");
                        });
    }

    /// <summary>
    /// Lets the change feed return the stored collection
    /// </summary>
    public void StubChanges()
    {
        _server.Respond(HttpMethod.Get,
                        ChangesPath,
                        _ => new HttpResponseMessage(HttpStatusCode.OK)
                             {
                                 Content = JsonContent.Create(SyncTestData.CreateChanges(1,
                                                                                         [
                                                                                             .. _stored.Series.Values,
                                                                                             .. _stored.Editions.Values,
                                                                                             .. _stored.Volumes.Values,
                                                                                             .. _stored.Orders.Values,
                                                                                             .. _stored.OrderItems.Values,
                                                                                             .. _stored.ReadingProgress.Values,
                                                                                             .. _stored.VolumeReadOverrides.Values,
                                                                                             .. _stored.UnresolvedScans.Values,
                                                                                             .. _stored.Users.Values
                                                                                         ]))
                             });
    }

    /// <summary>
    /// Executes commands and creates the answer. Like the server, it reports commands applied before as duplicates, and commands based on
    /// another version than the stored one as conflicts.
    /// </summary>
    /// <param name="commands">Commands</param>
    /// <param name="reject">Returns the reason of rejecting a command, or <see langword="null"/> to apply it</param>
    /// <returns>The answer</returns>
    public HttpResponseMessage CreateResponse(IReadOnlyList<SyncCommand> commands, Func<SyncCommand, SyncCommandError?> reject)
    {
        var results = new List<SyncCommandResult>();

        foreach (var command in commands)
        {
            var isDuplicate = _appliedCommandIds.Contains(command.CommandId);
            var isConflict = FindVersion(command.EntityId) is { } version && version != command.BaseVersion;
            var error = isDuplicate ? null : reject(command);

            if (isDuplicate == false && error == null)
            {
                Apply([command]);
            }

            results.Add(new SyncCommandResult
                        {
                            CommandId = command.CommandId,
                            Status = (isDuplicate, error) switch
                                     {
                                         (true, _) => SyncCommandStatus.Duplicate,
                                         (_, null) => isConflict ? SyncCommandStatus.Conflict : SyncCommandStatus.Applied,
                                         _ => SyncCommandStatus.Rejected
                                     },
                            Error = error
                        });
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
               {
                   Content = JsonContent.Create(new SyncCommandsResponse
                                                {
                                                    Results = results
                                                })
               };
    }

    /// <summary>
    /// Changes the stored collection
    /// </summary>
    /// <param name="commands">Commands</param>
    public void Apply(IReadOnlyList<SyncCommand> commands)
    {
        foreach (var command in commands)
        {
            CommandProjection.Apply(_stored, LimitTime(command), Time);

            _appliedCommandIds.Add(command.CommandId);
        }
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
    /// Limits the time of a receipt like the server to its own
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns>The command with a time that is not in the future</returns>
    private SyncCommand LimitTime(SyncCommand command)
    {
        return command switch
               {
                   MarkVolumeReceivedCommand received when received.ReceivedAt > Time => received with
                                                                                                  {
                                                                                                      ReceivedAt = Time
                                                                                                  },
                   SetVolumeStatusCommand status when status.ReceivedAt > Time => status with
                                                                                         {
                                                                                             ReceivedAt = Time
                                                                                         },
                   _ => command
               };
    }

    /// <summary>
    /// Finds the version of a stored entity
    /// </summary>
    /// <param name="id">Identifier of the entity</param>
    /// <returns>The version, or <see langword="null"/> if the entity is not stored</returns>
    private long? FindVersion(Guid id)
    {
        IEnumerable<SyncEntityDto> entities = [
                                                  .. _stored.Series.Values,
                                                  .. _stored.Editions.Values,
                                                  .. _stored.Volumes.Values,
                                                  .. _stored.Orders.Values,
                                                  .. _stored.OrderItems.Values,
                                                  .. _stored.VolumeReadOverrides.Values,
                                                  .. _stored.UnresolvedScans.Values
                                              ];

        return entities.FirstOrDefault(entity => entity.Id == id)?.Version;
    }

    #endregion // Methods
}