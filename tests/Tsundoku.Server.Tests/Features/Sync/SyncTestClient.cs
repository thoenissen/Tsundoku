using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Features.Sync;

/// <summary>
/// Data layer of a client connected to the server under test
/// </summary>
public sealed class SyncTestClient
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncTestClient"/> class
    /// </summary>
    /// <param name="client">Client of the signed-in user</param>
    public SyncTestClient(HttpClient client)
    {
        var runtime = new NoStorageJSRuntime();

        Store = new CollectionStore();
        Connectivity = new ConnectivityService(runtime);
        SyncService = new SyncService(new SyncClient(client), Store, new LocalStore(runtime), new CoverClient(client, runtime), Connectivity, TimeProvider.System);
        Dispatcher = new CommandDispatcher(Store, SyncService, TimeProvider.System);
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Store of the client
    /// </summary>
    public CollectionStore Store { get; }

    /// <summary>
    /// Connection of the device, which a test can lose and restore
    /// </summary>
    public ConnectivityService Connectivity { get; }

    /// <summary>
    /// Pulls the changes of the server
    /// </summary>
    public SyncService SyncService { get; }

    /// <summary>
    /// Dispatches the commands of the client
    /// </summary>
    public CommandDispatcher Dispatcher { get; }

    #endregion // Properties
}