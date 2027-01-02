using System.Text.Json;

using Microsoft.JSInterop;

using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Keeps the collection, the changes the server has not answered yet and the signed-in user on the device, so that the app starts without a
/// connection and loses no change when it is closed
/// </summary>
/// <remarks>
/// <para>
/// Errors are ignored, for example if the browser offers no storage or it is full. The app then works from memory. Content that cannot be
/// read counts as not stored. Only for the changes it is reported whether they are stored, because the user has to know it.
/// </para>
/// <para>
/// Pages do not use this class. They read from the <see cref="CollectionStore"/>, which <see cref="SyncService"/> fills from here. All writes
/// run in the order of the calls, so a later change is never stored before an earlier one.
/// </para>
/// </remarks>
public sealed class LocalStore
{
    #region Constants

    /// <summary>
    /// Path of the JavaScript module that accesses IndexedDB
    /// </summary>
    public const string ModulePath = "./js/local-store.js";

    /// <summary>
    /// JavaScript function that returns the stored collection
    /// </summary>
    public const string LoadCollectionFunction = "loadCollection";

    /// <summary>
    /// JavaScript function that saves the changes of a pull and removes the commands whose effect they contain
    /// </summary>
    public const string SaveChangesFunction = "saveChanges";

    /// <summary>
    /// JavaScript function that returns the stored user
    /// </summary>
    public const string LoadUserFunction = "loadUser";

    /// <summary>
    /// JavaScript function that saves the signed-in user
    /// </summary>
    public const string SaveUserFunction = "saveUser";

    /// <summary>
    /// JavaScript function that returns the stored commands
    /// </summary>
    public const string LoadOutboxFunction = "loadOutbox";

    /// <summary>
    /// JavaScript function that saves commands and removes the covers they replace
    /// </summary>
    public const string SaveCommandsFunction = "saveCommands";

    /// <summary>
    /// JavaScript function that removes the image from a command
    /// </summary>
    public const string DropCoverImageFunction = "dropCoverImage";

    /// <summary>
    /// JavaScript function that marks commands as refused
    /// </summary>
    public const string RefuseCommandsFunction = "refuseCommands";

    /// <summary>
    /// JavaScript function that removes commands
    /// </summary>
    public const string RemoveCommandsFunction = "removeCommands";

    /// <summary>
    /// JavaScript function that removes everything
    /// </summary>
    public const string ClearFunction = "clear";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    private readonly IJSRuntime _runtime;

    /// <summary>
    /// JavaScript module, or <see langword="null"/> until it is loaded
    /// </summary>
    private IJSObjectReference? _module;

    /// <summary>
    /// Completes when the last write has finished
    /// </summary>
    private Task _lastWrite = Task.CompletedTask;

    /// <summary>
    /// Whether the data was removed, after which nothing is saved anymore
    /// </summary>
    private bool _isCleared;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalStore"/> class
    /// </summary>
    /// <param name="runtime">JavaScript runtime of the browser</param>
    public LocalStore(IJSRuntime runtime)
    {
        _runtime = runtime;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Format of the entities, which differs for every build of the assembly that defines them
    /// </summary>
    /// <remarks>
    /// A later version can add values to the entities. Entities stored before would lack them until they change on the server.
    /// </remarks>
    public static string Format { get; } = typeof(SyncChangesResponse).Module.ModuleVersionId.ToString();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Loads the stored collection
    /// </summary>
    /// <returns>The collection as a complete change feed, or <see langword="null"/> if none is stored or it cannot be read</returns>
    /// <remarks>
    /// A collection saved with another format gets the cursor <c>0</c>, so that the next pull returns the whole collection and replaces it.
    /// </remarks>
    public async Task<SyncChangesResponse?> LoadCollectionAsync()
    {
        var stored = await LoadAsync<StoredCollection>(LoadCollectionFunction);

        if (stored == null
            || stored.Format == Format)
        {
            return stored?.Changes;
        }

        return stored.Changes with
                              {
                                  Cursor = 0
                              };
    }

    /// <summary>
    /// Saves the changes of a pull and removes the commands whose effect they contain
    /// </summary>
    /// <param name="changes">Changes returned by the server</param>
    /// <param name="since">Cursor of the request</param>
    /// <param name="acknowledgedCommands">Identifiers of the commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Changes that do not continue the stored collection are skipped, for example because another tab has replaced it. The commands are
    /// removed all the same, because the server has applied them.
    /// </remarks>
    public Task SaveChangesAsync(SyncChangesResponse changes, long since, IReadOnlyList<Guid> acknowledgedCommands)
    {
        return SaveAsync(SaveChangesFunction, changes, since, Format, acknowledgedCommands);
    }

    /// <summary>
    /// Loads the stored commands
    /// </summary>
    /// <returns>The commands in the order in which they were dispatched, including refused ones</returns>
    public async Task<IReadOnlyList<StoredCommand>> LoadOutboxAsync()
    {
        return await LoadAsync<List<StoredCommand>>(LoadOutboxFunction) ?? [];
    }

    /// <summary>
    /// Saves dispatched commands
    /// </summary>
    /// <param name="pending">Commands in the order in which they were dispatched</param>
    /// <param name="droppedCovers">Identifiers of stored commands that are removed in the same step, because their cover is no longer wanted</param>
    /// <returns><see langword="true"/> if the commands are stored, or if nothing is saved anymore because everything was removed</returns>
    public Task<bool> SaveCommandsAsync(IReadOnlyList<PendingCommand> pending, IReadOnlyList<Guid> droppedCovers)
    {
        // The images are taken now, because they are removed from memory as soon as they are uploaded.
        var commands = pending.Select(entry => new StoredCommand
                                               {
                                                   CommandId = entry.Command.CommandId,
                                                   Command = Serialize(entry.Command),
                                                   DispatchedAt = entry.DispatchedAt,
                                                   Cover = entry.Cover
                                               })
                              .ToList();

        return SaveAsync(SaveCommandsFunction, commands, droppedCovers);
    }

    /// <summary>
    /// Saves the refusal of a command that was never stored
    /// </summary>
    /// <param name="refusal">Refusal</param>
    /// <param name="refusedAt">Point in time of the refusal</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task SaveRefusalAsync(OutboxRefusal refusal, DateTimeOffset refusedAt)
    {
        var command = new StoredCommand
                      {
                          CommandId = refusal.CommandId,
                          Command = Serialize(refusal.Command),
                          DispatchedAt = refusedAt,
                          Refusal = refusal.Reason.ToString()
                      };

        return SaveAsync(SaveCommandsFunction, new[] { command }, Array.Empty<Guid>());
    }

    /// <summary>
    /// Removes the image from a stored command after the upload; the command keeps its place in the order
    /// </summary>
    /// <param name="commandId">Identifier of the command</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task DropCoverImageAsync(Guid commandId)
    {
        return SaveAsync(DropCoverImageFunction, commandId);
    }

    /// <summary>
    /// Marks stored commands as refused, so that they are no longer sent but still reported after a restart; their images are removed
    /// </summary>
    /// <param name="refusals">Refusals</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task RefuseCommandsAsync(IReadOnlyList<OutboxRefusal> refusals)
    {
        return SaveAsync(RefuseCommandsFunction, refusals.ToDictionary(refusal => refusal.CommandId, refusal => refusal.Reason.ToString()));
    }

    /// <summary>
    /// Removes stored commands
    /// </summary>
    /// <param name="commandIds">Identifiers of the commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task RemoveCommandsAsync(IReadOnlyList<Guid> commandIds)
    {
        return SaveAsync(RemoveCommandsFunction, commandIds);
    }

    /// <summary>
    /// Loads the stored user
    /// </summary>
    /// <returns>The user, or <see langword="null"/> if none is stored or it cannot be read</returns>
    public Task<CurrentUserResponse?> LoadUserAsync()
    {
        return LoadAsync<CurrentUserResponse>(LoadUserFunction);
    }

    /// <summary>
    /// Saves the signed-in user
    /// </summary>
    /// <param name="user">User</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public Task SaveUserAsync(CurrentUserResponse user)
    {
        return SaveAsync(SaveUserFunction, user);
    }

    /// <summary>
    /// Removes everything stored on the device; later calls do not save anything until the app is loaded again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// A running save ends first. It could otherwise write the data back.
    /// </remarks>
    public Task ClearAsync()
    {
        _isCleared = true;

        return WriteInOrderAsync(() => InvokeAsync(ClearFunction));
    }

    /// <summary>
    /// Writes a command as text with its type
    /// </summary>
    /// <param name="command">Command</param>
    /// <returns>The JSON, which is read through the same base type</returns>
    private static string Serialize(SyncCommand? command)
    {
        return JsonSerializer.Serialize(command, JsonSerializerOptions.Web);
    }

    /// <summary>
    /// Saves data unless everything was removed in the meantime
    /// </summary>
    /// <param name="function">Function of the module</param>
    /// <param name="arguments">Arguments</param>
    /// <returns><see langword="false"/> if the data could not be saved</returns>
    private Task<bool> SaveAsync(string function, params object[] arguments)
    {
        return WriteInOrderAsync(() => _isCleared
                                           ? Task.FromResult(true)
                                           : InvokeAsync(function, arguments));
    }

    /// <summary>
    /// Runs a write after all earlier writes have finished
    /// </summary>
    /// <param name="write">Write</param>
    /// <returns>The result of the write</returns>
    private async Task<bool> WriteInOrderAsync(Func<Task<bool>> write)
    {
        var previousWrite = _lastWrite;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _lastWrite = completion.Task;

        await previousWrite;

        try
        {
            return await write();
        }
        finally
        {
            completion.SetResult();
        }
    }

    /// <summary>
    /// Calls a function of the module that returns stored data
    /// </summary>
    /// <typeparam name="TData">Type of the data</typeparam>
    /// <param name="function">Function</param>
    /// <returns>The data, or <see langword="null"/> if there is none or it cannot be read</returns>
    private async Task<TData?> LoadAsync<TData>(string function)
        where TData : class
    {
        try
        {
            _module ??= await _runtime.InvokeAsync<IJSObjectReference>("import", ModulePath);

            return await _module.InvokeAsync<TData?>(function);
        }
        catch (JSException)
        {
            // Data that lacks a required property is reported this way as well.
            return null;
        }
    }

    /// <summary>
    /// Calls a function of the module that returns nothing
    /// </summary>
    /// <param name="function">Function</param>
    /// <param name="arguments">Arguments</param>
    /// <returns><see langword="false"/> if the call failed</returns>
    private async Task<bool> InvokeAsync(string function, params object[] arguments)
    {
        try
        {
            _module ??= await _runtime.InvokeAsync<IJSObjectReference>("import", ModulePath);

            await _module.InvokeVoidAsync(function, arguments);

            return true;
        }
        catch (JSException)
        {
            // The app works from memory, and the next start with a connection loads what is missing.
            return false;
        }
    }

    #endregion // Methods
}