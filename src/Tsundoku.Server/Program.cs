using Tsundoku.Server.Infrastructure.Database;
using Tsundoku.Server.Infrastructure.DataProtection;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTsundokuDatabase();
builder.Services.AddTsundokuDataProtection();

var app = builder.Build();

await app.MigrateDatabaseAsync();

app.MapStaticAssets();
app.MapFallbackToFile("index.html");

await app.RunAsync();