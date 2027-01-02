using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.JSInterop;

using Tsundoku.Client.Features.Sync;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Data of the local store, which is kept in memory in the same way as the JavaScript module keeps it in IndexedDB
/// </summary>
/// <remarks>
/// Every value goes through JSON, so that a value that would not survive the storage is noticed.
/// </remarks>
public sealed class DeviceStorage
{
    #region Fields

    /// <summary>
    /// Functions that wait until they are released
    /// </summary>
    private readonly Dictionary<string, TaskCompletionSource> _held = new(StringComparer.Ordinal);

    /// <summary>
    /// JSON of the records of the outbox in their order
    /// </summary>
    private readonly List<JsonObject> _records = [];

    /// <summary>
    /// Stored collection with its format, or <see langword="null"/> if there is none
    /// </summary>
    private JsonObject? _collection;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceStorage"/> class without data
    /// </summary>
    public DeviceStorage()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DeviceStorage"/> class with the data another one has at this moment
    /// </summary>
    /// <param name="source">Storage of an app that is closed; writes it has not finished are lost</param>
    public DeviceStorage(DeviceStorage source)
    {
        _records.AddRange(source._records.Select(record => record.DeepClone().AsObject()));
        _collection = source._collection?.DeepClone().AsObject();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Records of the outbox in their order
    /// </summary>
    public IReadOnlyList<StoredCommand> Records => _records.Select(record => record.Deserialize<StoredCommand>(JsonSerializerOptions.Web)!).ToList();

    /// <summary>
    /// Identifiers of the commands in the outbox in their order
    /// </summary>
    public IEnumerable<Guid> CommandIds => Records.Select(record => record.CommandId);

    /// <summary>
    /// Whether commands cannot be saved, for example because the storage is full
    /// </summary>
    public bool IsFull { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Lets a function wait
    /// </summary>
    /// <param name="function">Name of the function</param>
    /// <returns>Releases the function</returns>
    public TaskCompletionSource Hold(string function)
    {
        return _held[function] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>
    /// Adds a record
    /// </summary>
    /// <param name="record">Record</param>
    public void Add(StoredCommand record)
    {
        _records.Add(ToJson(record).AsObject());
    }

    /// <summary>
    /// Runs a function of the module as soon as it is not held
    /// </summary>
    /// <typeparam name="TValue">Type of the result</typeparam>
    /// <param name="function">Name of the function</param>
    /// <param name="args">Arguments</param>
    /// <returns>The result</returns>
    public async ValueTask<TValue> CallAsync<TValue>(string function, object?[]? args)
    {
        // Like the arguments of a real call, they are converted before the function waits for anything.
        var arguments = new JsonArray([.. (args ?? []).Select(ToJson)]);

        if (_held.TryGetValue(function, out var held))
        {
            await held.Task;
        }

        var result = Run(function, arguments);

        return result == null
                   ? default!
                   : result.Deserialize<TValue>(JsonSerializerOptions.Web)!;
    }

    /// <summary>
    /// Converts a value to JSON like the JavaScript runtime
    /// </summary>
    /// <param name="value">Value</param>
    /// <returns>The JSON</returns>
    private static JsonNode ToJson(object? value)
    {
        return JsonSerializer.SerializeToNode(value, JsonSerializerOptions.Web)!;
    }

    /// <summary>
    /// Runs a function of the module
    /// </summary>
    /// <param name="function">Name of the function</param>
    /// <param name="arguments">Arguments</param>
    /// <returns>The result, or <see langword="null"/> if there is none</returns>
    private JsonNode? Run(string function, JsonArray arguments)
    {
        switch (function)
        {
            case LocalStore.LoadCollectionFunction:
                {
                    return _collection;
                }

            case LocalStore.LoadOutboxFunction:
                {
                    return new JsonArray([.. _records.Select(record => record.DeepClone())]);
                }

            case LocalStore.SaveChangesFunction:
                {
                    SaveChanges(arguments[0]!.AsObject(), arguments[2]!);
                    Remove(arguments[3]!.AsArray());
                }
                break;

            case LocalStore.SaveCommandsFunction:
                {
                    if (IsFull)
                    {
                        throw new JSException("The storage is full.");
                    }

                    Remove(arguments[1]!.AsArray());

                    _records.AddRange(arguments[0]!.AsArray().Select(record => record!.DeepClone().AsObject()));
                }
                break;

            case LocalStore.DropCoverImageFunction:
                {
                    Change(arguments[0]!.GetValue<Guid>(), record => record["cover"] = null);
                }
                break;

            case LocalStore.RefuseCommandsFunction:
                {
                    foreach (var (commandId, refusal) in arguments[0]!.AsObject())
                    {
                        Change(Guid.Parse(commandId),
                               record =>
                               {
                                   record["cover"] = null;
                                   record["refusal"] = refusal!.DeepClone();
                               });
                    }
                }
                break;

            case LocalStore.RemoveCommandsFunction:
                {
                    Remove(arguments[0]!.AsArray());
                }
                break;

            case LocalStore.ClearFunction:
                {
                    _records.Clear();
                    _collection = null;
                }
                break;
        }

        return null;
    }

    /// <summary>
    /// Merges the changes of a pull into the stored collection
    /// </summary>
    /// <param name="changes">Changes</param>
    /// <param name="format">Format of the entities</param>
    private void SaveChanges(JsonObject changes, JsonNode format)
    {
        var merged = changes.DeepClone().AsObject();

        if (changes["isComplete"]!.GetValue<bool>() == false && _collection != null)
        {
            foreach (var (name, entities) in changes.Where(property => property.Value is JsonArray))
            {
                var changedIds = entities!.AsArray().Select(entity => entity!["id"]!.GetValue<Guid>()).ToHashSet();

                foreach (var entity in _collection["changes"]![name]!.AsArray().Where(entity => changedIds.Contains(entity!["id"]!.GetValue<Guid>()) == false))
                {
                    merged[name]!.AsArray().Add(entity!.DeepClone());
                }
            }
        }

        merged["isComplete"] = true;

        _collection = new JsonObject
                      {
                          ["changes"] = merged,
                          ["format"] = format.DeepClone()
                      };
    }

    /// <summary>
    /// Changes the record of a command if there is one
    /// </summary>
    /// <param name="commandId">Identifier of the command</param>
    /// <param name="change">Changes the record</param>
    private void Change(Guid commandId, Action<JsonObject> change)
    {
        if (_records.Find(record => record["commandId"]!.GetValue<Guid>() == commandId) is { } stored)
        {
            change(stored);
        }
    }

    /// <summary>
    /// Removes the records of commands
    /// </summary>
    /// <param name="commandIds">Identifiers of the commands</param>
    private void Remove(JsonArray commandIds)
    {
        var ids = commandIds.Select(id => id!.GetValue<Guid>()).ToHashSet();

        _records.RemoveAll(record => ids.Contains(record["commandId"]!.GetValue<Guid>()));
    }

    #endregion // Methods
}