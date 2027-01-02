using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Running app with a storage that outlives it, so that a test can close and start it again
/// </summary>
public sealed class ClientInstance : ClientTestContext
{
    #region Fields

    /// <summary>
    /// Clock
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientInstance"/> class
    /// </summary>
    /// <param name="server">Stubbed server</param>
    /// <param name="timeProvider">Clock</param>
    /// <param name="storage">Storage of the device</param>
    public ClientInstance(StubHttpMessageHandler server, TimeProvider timeProvider, DeviceStorage storage)
        : base(server)
    {
        _timeProvider = timeProvider;
        Storage = storage;

        Services.AddSingleton(timeProvider);
        Services.AddScoped(_ => new LocalStore(new StorageJSRuntime(storage)));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Storage of the device
    /// </summary>
    public DeviceStorage Storage { get; }

    /// <summary>
    /// Store read by the pages
    /// </summary>
    public CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    /// <summary>
    /// Sends and pulls
    /// </summary>
    public SyncService SyncService => Services.GetRequiredService<SyncService>();

    /// <summary>
    /// Changes the collection
    /// </summary>
    public CommandDispatcher Dispatcher => Services.GetRequiredService<CommandDispatcher>();

    /// <summary>
    /// Connection of the device
    /// </summary>
    public ConnectivityService Connectivity => Services.GetRequiredService<ConnectivityService>();

    /// <summary>
    /// Scans and receipts
    /// </summary>
    public ScanSession Session => Services.GetRequiredService<ScanSession>();

    /// <summary>
    /// Local state of the unresolved scans
    /// </summary>
    public UnresolvedScanTracker Tracker => Services.GetRequiredService<UnresolvedScanTracker>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Closes the app and starts it again. Writes that have not finished are lost.
    /// </summary>
    /// <returns>The new instance, which has not loaded anything yet</returns>
    public ClientInstance Restart()
    {
        var storage = new DeviceStorage(Storage);

        Dispose();

        return new ClientInstance(Server, _timeProvider, storage);
    }

    #endregion // Methods
}