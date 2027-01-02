using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

using Tsundoku.Client;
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

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddLocalization();
builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddScoped(services => new HttpClient(new UnauthorizedRedirectHandler(services.GetRequiredService<NavigationManager>())
                                                      {
                                                          InnerHandler = new CsrfHeaderHandler
                                                                         {
                                                                             InnerHandler = new HttpClientHandler()
                                                                         }
                                                      })
                                       {
                                           BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
                                       });

builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
builder.Services.AddScoped<SetupClient>();
builder.Services.AddScoped<AniListSearchClient>();
builder.Services.AddScoped<AniListLinkClient>();
builder.Services.AddScoped<ReadingProgressClient>();
builder.Services.AddScoped<CoverClient>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<LocalStore>();
builder.Services.AddScoped<SyncClient>();
builder.Services.AddScoped<CollectionStore>();
builder.Services.AddScoped<CollectionCalendar>();
builder.Services.AddScoped<SyncService>();
builder.Services.AddScoped<CommandDispatcher>();
builder.Services.AddScoped<SystemSettingsClient>();
builder.Services.AddScoped<SeriesFilter>();
builder.Services.AddScoped<OrderFilter>();
builder.Services.AddScoped<MetadataClient>();
builder.Services.AddScoped<UnresolvedScanTracker>();
builder.Services.AddScoped<ScanSession>();
builder.Services.AddScoped<VolumeAssigner>();
builder.Services.AddScoped<ScanFeedback>();
builder.Services.AddSingleton<CultureService>();
builder.Services.AddSingleton<ConnectivityService>();

var host = builder.Build();

await host.Services
          .GetRequiredService<CultureService>()
          .InitializeAsync();

await host.Services
          .GetRequiredService<ConnectivityService>()
          .InitializeAsync();

await host.RunAsync();