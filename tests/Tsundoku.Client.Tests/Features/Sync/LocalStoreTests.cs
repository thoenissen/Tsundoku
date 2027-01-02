using System.Text.Json;
using System.Text.Json.Nodes;

using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Scan;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the access to the data stored on the device
/// </summary>
public sealed class LocalStoreTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Format of another version of the app
    /// </summary>
    private const string OtherFormat = "other format";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Signed-in user
    /// </summary>
    private static readonly CurrentUserResponse _user = new()
                                                        {
                                                            Id = Guid.CreateVersion7(),
                                                            DisplayName = "Alice",
                                                            Culture = "en"
                                                        };

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Store under test
    /// </summary>
    private LocalStore Store => Services.GetRequiredService<LocalStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Changes are saved with the cursor of their request and the current format
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangesAreSavedWithCursorAndFormat()
    {
        var module = JSInterop.SetupModule(LocalStore.ModulePath);
        var changes = SyncTestData.CreateChanges(5, SyncTestData.CreateSeries());

        Guid[] acknowledged = [Guid.CreateVersion7()];

        await Store.SaveChangesAsync(changes, 3, acknowledged);

        Assert.Equal([changes, 3L, LocalStore.Format, acknowledged], module.VerifyInvoke(LocalStore.SaveChangesFunction).Arguments);
    }

    /// <summary>
    /// A collection saved with another format is returned with the cursor 0, so that the next pull replaces it, and with the same one as it is
    /// </summary>
    /// <param name="isSameFormat">Whether the collection was saved with the current format</param>
    /// <param name="expectedCursor">Expected cursor</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 0)]
    public async Task OtherFormatResetsCursor(bool isSameFormat, long expectedCursor)
    {
        var series = SyncTestData.CreateSeries();

        SetupStoredCollection(SyncTestData.CreateCompleteChanges(5, series), isSameFormat ? LocalStore.Format : OtherFormat);

        var collection = await Store.LoadCollectionAsync();

        Assert.NotNull(collection);
        Assert.Equal(expectedCursor, collection.Cursor);
        Assert.Equal(SyncTestData.DatabaseId, collection.DatabaseId);
        Assert.True(collection.IsComplete);
        Assert.Equal([series], collection.Series);
    }

    /// <summary>
    /// Without the module nothing is stored, and no error is raised
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailingImportCountsAsNotStored()
    {
        JSInterop.AddInvocationHandler(new FailingImportHandler());

        await AssertNothingIsStoredAsync();
    }

    /// <summary>
    /// If the browser refuses the access to the storage, nothing is stored, and no error is raised
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailingFunctionCountsAsNotStored()
    {
        var module = JSInterop.SetupModule(LocalStore.ModulePath);
        var exception = new JSException("The storage is not available.");

        module.Setup<StoredCollection?>(LocalStore.LoadCollectionFunction).SetException(exception);
        module.Setup<CurrentUserResponse?>(LocalStore.LoadUserFunction).SetException(exception);
        module.SetupVoid(LocalStore.SaveChangesFunction, _ => true).SetException(exception);
        module.SetupVoid(LocalStore.SaveUserFunction, _ => true).SetException(exception);
        module.SetupVoid(LocalStore.ClearFunction).SetException(exception);

        await AssertNothingIsStoredAsync();

        module.VerifyInvoke(LocalStore.SaveChangesFunction);
        module.VerifyInvoke(LocalStore.SaveUserFunction);
        module.VerifyInvoke(LocalStore.ClearFunction);
    }

    /// <summary>
    /// Data of another version that lacks a required property counts as not stored, and complete data is read
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnreadableDataCountsAsNotStored()
    {
        var runtime = new JsonJSRuntime();
        var store = new LocalStore(runtime);
        var collection = JsonSerializer.SerializeToNode(new StoredCollection
                                                        {
                                                            Changes = SyncTestData.CreateCompleteChanges(5, SyncTestData.CreateSeries()),
                                                            Format = OtherFormat
                                                        },
                                                        JsonSerializerOptions.Web)!;
        var user = JsonSerializer.SerializeToNode(_user, JsonSerializerOptions.Web)!;

        runtime.Results[LocalStore.LoadCollectionFunction] = collection.ToJsonString();
        runtime.Results[LocalStore.LoadUserFunction] = user.ToJsonString();

        Assert.Single((await store.LoadCollectionAsync())!.Series);
        Assert.Equal(_user.Id, (await store.LoadUserAsync())?.Id);

        Assert.True(collection["changes"]!["series"]![0]!.AsObject().Remove("titleRomaji"));
        Assert.True(user.AsObject().Remove("culture"));

        runtime.Results[LocalStore.LoadCollectionFunction] = collection.ToJsonString();
        runtime.Results[LocalStore.LoadUserFunction] = user.ToJsonString();

        Assert.Null(await store.LoadCollectionAsync());
        Assert.Null(await store.LoadUserAsync());
        Assert.Equal(2, runtime.Calls.Count(call => call == LocalStore.LoadCollectionFunction));
        Assert.Equal(2, runtime.Calls.Count(call => call == LocalStore.LoadUserFunction));
    }

    /// <summary>
    /// After everything was removed, a pull that ends later does not write the collection back
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NothingIsSavedAfterClear()
    {
        var module = JSInterop.SetupModule(LocalStore.ModulePath);

        await Store.ClearAsync();
        await Store.SaveChangesAsync(SyncTestData.CreateChanges(1), 0, []);
        await Store.SaveUserAsync(_user);

        var pending = new PendingCommand
                      {
                          Command = SyncTestData.CreateCommandsOfEveryType()[0],
                          DispatchedAt = DateTimeOffset.UnixEpoch
                      };
        var refusal = new OutboxRefusal
                      {
                          CommandId = pending.Command.CommandId,
                          Command = pending.Command,
                          Reason = OutboxRefusalReason.Deleted
                      };

        Assert.True(await Store.SaveCommandsAsync([pending], []));

        await Store.SaveRefusalAsync(refusal, DateTimeOffset.UnixEpoch);
        await Store.RefuseCommandsAsync([refusal]);
        await Store.DropCoverImageAsync(refusal.CommandId);
        await Store.RemoveCommandsAsync([refusal.CommandId]);

        Assert.Equal([LocalStore.ClearFunction], GetCalls(module));
    }

    /// <summary>
    /// A running save ends before everything is removed, also if it fails, and a save that waits behind it is dropped
    /// </summary>
    /// <param name="isSaveFailing">Whether the running save fails</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearWaitsForRunningSave(bool isSaveFailing)
    {
        var module = JSInterop.SetupModule(LocalStore.ModulePath);
        var save = module.SetupVoid(LocalStore.SaveChangesFunction, _ => true);

        var running = Store.SaveChangesAsync(SyncTestData.CreateChanges(1), 0, []);
        var waiting = Store.SaveUserAsync(_user);
        var clearing = Store.ClearAsync();

        Assert.Equal([LocalStore.SaveChangesFunction], GetCalls(module));
        Assert.False(clearing.IsCompleted);

        if (isSaveFailing)
        {
            save.SetException(new JSException("The storage is full."));
        }
        else
        {
            save.SetVoidResult();
        }

        await Task.WhenAll(running, waiting, clearing);

        Assert.Equal([LocalStore.SaveChangesFunction, LocalStore.ClearFunction], GetCalls(module));
    }

    /// <summary>
    /// The module has an object store for every list of the change feed and for the outbox, and the functions the service calls
    /// </summary>
    [Fact]
    public void ModuleMatchesService()
    {
        var module = File.ReadAllText(Path.Combine(RepositoryPaths.ClientSourceDirectory, "wwwroot", "js", "local-store.js"));
        var lists = typeof(SyncChangesResponse).GetProperties()
                                               .Where(property => property.PropertyType.IsGenericType)
                                               .Select(property => JsonNamingPolicy.CamelCase.ConvertName(property.Name))
                                               .ToList();
        string[] functions = [
                                 LocalStore.LoadCollectionFunction,
                                 LocalStore.SaveChangesFunction,
                                 LocalStore.LoadUserFunction,
                                 LocalStore.SaveUserFunction,
                                 LocalStore.LoadOutboxFunction,
                                 LocalStore.SaveCommandsFunction,
                                 LocalStore.DropCoverImageFunction,
                                 LocalStore.RefuseCommandsFunction,
                                 LocalStore.RemoveCommandsFunction,
                                 LocalStore.ClearFunction
                             ];

        Assert.NotEmpty(lists);
        Assert.All(lists, name => Assert.Contains($"    '{name}'", module, StringComparison.Ordinal));
        Assert.All(functions, name => Assert.Contains($"export function {name}(", module, StringComparison.Ordinal));

        // The module reads these properties of a record by their names.
        Assert.Contains($"createIndex(outboxIndex, '{JsonNamingPolicy.CamelCase.ConvertName(nameof(StoredCommand.CommandId))}', {{ unique: true }})", module, StringComparison.Ordinal);
        Assert.Contains($"{JsonNamingPolicy.CamelCase.ConvertName(nameof(StoredCommand.Cover))}: null", module, StringComparison.Ordinal);
        Assert.Contains($", {JsonNamingPolicy.CamelCase.ConvertName(nameof(StoredCommand.Refusal))} }}", module, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the names of the called functions of the module
    /// </summary>
    /// <param name="module">Module</param>
    /// <returns>The names in the order of the calls</returns>
    private static IEnumerable<string> GetCalls(BunitJSModuleInterop module)
    {
        return module.Invocations.Select(invocation => invocation.Identifier);
    }

    /// <summary>
    /// Lets the module return a collection
    /// </summary>
    /// <param name="changes">Entities and cursor</param>
    /// <param name="format">Format of the entities</param>
    private void SetupStoredCollection(SyncChangesResponse changes, string format)
    {
        JSInterop.SetupModule(LocalStore.ModulePath)
                 .Setup<StoredCollection?>(LocalStore.LoadCollectionFunction)
                 .SetResult(new StoredCollection
                            {
                                Changes = changes,
                                Format = format
                            });
    }

    /// <summary>
    /// Checks that every method ends without an error and nothing is returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task AssertNothingIsStoredAsync()
    {
        await Store.SaveUserAsync(_user);
        await Store.SaveChangesAsync(SyncTestData.CreateChanges(1), 0, []);

        Assert.Null(await Store.LoadCollectionAsync());
        Assert.Null(await Store.LoadUserAsync());

        await Store.ClearAsync();
    }

    #endregion // Methods
}