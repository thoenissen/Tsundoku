using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Infrastructure.DataProtection;
using Tsundoku.Server.Infrastructure.Settings;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTsundokuDatabase();
builder.Services.AddTsundokuDataProtection();
builder.AddTsundokuSystemSettings();

var app = builder.Build();

await app.MigrateDatabaseAsync();
await app.LoadSystemSettingsAsync();

app.MapStaticAssets();
app.MapFallbackToFile("index.html");

await app.RunAsync();