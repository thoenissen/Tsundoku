using Bunit.TestDoubles;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Features.AniList;
using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Features.Metadata;
using Tsundoku.Client.Features.Orders;
using Tsundoku.Client.Features.Progress;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Features.Setup;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Infrastructure.Http;
using Tsundoku.Client.Infrastructure.Localization;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Test context registering the services of the client with a stubbed server
/// </summary>
public abstract class ClientTestContext : BunitContext
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientTestContext"/> class with a server of its own
    /// </summary>
    protected ClientTestContext()
        : this(new StubHttpMessageHandler())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientTestContext"/> class
    /// </summary>
    /// <param name="server">Stubbed server answering the requests of the client</param>
    protected ClientTestContext(StubHttpMessageHandler server)
    {
        Server = server;
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddLocalization();
        Services.AddSingleton(services => new HttpClient(new UnauthorizedRedirectHandler(services.GetRequiredService<NavigationManager>())
                                                         {
                                                             InnerHandler = new CsrfHeaderHandler
                                                                            {
                                                                                InnerHandler = Server
                                                                            }
                                                         })
                                          {
                                              BaseAddress = new Uri("http://localhost/")
                                          });
        Services.AddScoped<AccountService>();
        Services.AddScoped<SetupClient>();
        Services.AddScoped<AniListSearchClient>();
        Services.AddScoped<AniListLinkClient>();
        Services.AddScoped<ReadingProgressClient>();
        Services.AddScoped<CoverClient>();
        Services.AddSingleton(TimeProvider.System);
        Services.AddScoped<LocalStore>();
        Services.AddScoped<SyncClient>();
        Services.AddScoped<CollectionStore>();
        Services.AddScoped<CollectionCalendar>();
        Services.AddScoped<SyncService>();
        Services.AddScoped<CommandDispatcher>();
        Services.AddScoped<SystemSettingsClient>();
        Services.AddScoped<SeriesFilter>();
        Services.AddScoped<OrderFilter>();
        Services.AddScoped<MetadataClient>();
        Services.AddScoped<UnresolvedScanTracker>();
        Services.AddScoped<ScanSession>();
        Services.AddScoped<VolumeAssigner>();
        Services.AddScoped<ScanFeedback>();
        Services.AddSingleton<CultureService>();
        Services.AddSingleton<ConnectivityService>();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Stubbed server answering the requests of the client
    /// </summary>
    protected StubHttpMessageHandler Server { get; }

    /// <summary>
    /// Navigation manager recording the navigations
    /// </summary>
    protected BunitNavigationManager Navigation => Services.GetRequiredService<BunitNavigationManager>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Loses the connection and restores it, which sends all waiting changes at once, and waits for the answers
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    protected async Task ReconnectAsync()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();

        connectivity.OnConnectivityChanged(false);
        connectivity.OnConnectivityChanged(true);

        await Polling.UntilAsync(() => Services.GetRequiredService<CollectionStore>().WaitingCount == 0);
    }

    #endregion // Methods
}