using Microsoft.JSInterop;

using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Features.Sync;

/// <summary>
/// Keeps the collection and the signed-in user on the device, so that the app starts without a connection
/// </summary>
/// <remarks>
/// <para>
/// Errors are ignored, for example if the browser offers no storage or it is full. The app then works from memory. Content that cannot be
/// read counts as not stored.
/// </para>
/// <para>
/// Pages do not use this class. They read from the <see cref="CollectionStore"/>, which <see cref="SyncService"/> fills from here.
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
    /// JavaScript function that saves the changes of a pull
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
    /// Saves the changes of a pull
    /// </summary>
    /// <param name="changes">Changes returned by the server</param>
    /// <param name="since">Cursor of the request</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// Changes that do not continue the stored collection are skipped, for example because another tab has replaced it.
    /// </remarks>
    public Task SaveChangesAsync(SyncChangesResponse changes, long since)
    {
        return SaveAsync(SaveChangesFunction, changes, since, Format);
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
    /// Saves data unless everything was removed in the meantime
    /// </summary>
    /// <param name="function">Function of the module</param>
    /// <param name="arguments">Arguments</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task SaveAsync(string function, params object[] arguments)
    {
        return WriteInOrderAsync(() => _isCleared
                                           ? Task.CompletedTask
                                           : InvokeAsync(function, arguments));
    }

    /// <summary>
    /// Runs a write after all earlier writes have finished
    /// </summary>
    /// <param name="write">Write</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task WriteInOrderAsync(Func<Task> write)
    {
        var previousWrite = _lastWrite;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        _lastWrite = completion.Task;

        await previousWrite;

        try
        {
            await write();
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
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task InvokeAsync(string function, params object[] arguments)
    {
        try
        {
            _module ??= await _runtime.InvokeAsync<IJSObjectReference>("import", ModulePath);

            await _module.InvokeVoidAsync(function, arguments);
        }
        catch (JSException)
        {
            // The app works from memory, and the next start with a connection loads what is missing.
        }
    }

    #endregion // Methods
}