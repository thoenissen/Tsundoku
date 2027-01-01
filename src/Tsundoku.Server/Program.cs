using Tsundoku.Server.Features.Account;
using Tsundoku.Server.Features.AniList;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Features.Progress;
using Tsundoku.Server.Features.Settings;
using Tsundoku.Server.Features.Setup;
using Tsundoku.Server.Features.Sync;
using Tsundoku.Server.Infrastructure.Api;
using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Infrastructure.DataProtection;
using Tsundoku.Server.Infrastructure.Health;
using Tsundoku.Server.Infrastructure.Hosting;
using Tsundoku.Server.Infrastructure.Settings;

var builder = WebApplication.CreateBuilder(args);

builder.AddTsundokuLogging();
builder.Services.AddTsundokuDatabase();
builder.Services.AddTsundokuDataProtection();
builder.AddTsundokuSystemSettings();
builder.Services.AddTsundokuForwardedHeaders();
builder.Services.AddTsundokuHealthChecks();
builder.Services.AddLocalization();
builder.Services.AddTsundokuAuthentication();
builder.Services.AddTsundokuSetup();
builder.Services.AddTsundokuCovers();
builder.Services.AddTsundokuAniList();
builder.Services.AddTsundokuMetadata();
builder.Services.AddTsundokuReadingProgress();
builder.Services.AddTsundokuSync();
builder.Services.AddTsundokuSettings();

var app = builder.Build();

await app.MigrateDatabaseAsync();
await app.LoadSystemSettingsAsync();
app.InitializeSetup();

app.UseForwardedHeaders();
app.UseTsundokuSecurityHeaders();
app.UseTsundokuAntiCsrf();
app.UseTsundokuSetupMode();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapTsundokuHealthChecks();
app.MapAccountEndpoints();
app.MapTsundokuApi();
app.MapFallbackToFile("index.html");

await app.RunAsync();