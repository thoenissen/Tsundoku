using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Tests.Infrastructure.Settings;

/// <summary>
/// Tests that <see cref="SystemSettingsService"/> stores the system settings and reloads the configuration
/// </summary>
[Trait("Category", "Integration")]
public sealed class SystemSettingsServiceTests : IClassFixture<PostgreSqlFixture>
{
    #region Constants

    /// <summary>
    /// Plain text secret used by the tests
    /// </summary>
    private const string Secret = "client-secret-0123456789";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsServiceTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SystemSettingsServiceTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// A written setting is visible through <see cref="IOptionsMonitor{TOptions}"/> without a restart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WrittenSettingIsVisibleWithoutRestart()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var monitor = factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();

            Assert.Equal(GeneralOptions.DefaultTimeZone, monitor.CurrentValue.TimeZone);

            await GetService(factory).SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, TestContext.Current.CancellationToken);

            Assert.Equal("Asia/Tokyo", monitor.CurrentValue.TimeZone);

            var stored = await LoadSettingAsync(factory, SystemSettingKeys.GeneralTimeZone);

            Assert.NotNull(stored);
            Assert.Equal("Asia/Tokyo", stored.Value);
            Assert.False(stored.IsSecret);
        }
    }

    /// <summary>
    /// Overwriting a setting updates the stored value and the options
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverwritingSettingUpdatesValue()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);
            var monitor = factory.Services.GetRequiredService<IOptionsMonitor<OidcOptions>>();

            await service.SetAsync(SystemSettingKeys.OidcClientId, "first", false, TestContext.Current.CancellationToken);
            await service.SetAsync(SystemSettingKeys.OidcClientId, "second", false, TestContext.Current.CancellationToken);

            Assert.Equal("second", monitor.CurrentValue.ClientId);
            Assert.Equal("second", (await LoadSettingAsync(factory, SystemSettingKeys.OidcClientId))?.Value);
        }
    }

    /// <summary>
    /// Removing a setting deletes it and restores the default of the options
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RemovingSettingRestoresDefault()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);
            var monitor = factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();

            await service.SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, TestContext.Current.CancellationToken);
            await service.SetAsync(SystemSettingKeys.GeneralTimeZone, null, false, TestContext.Current.CancellationToken);

            Assert.Equal(GeneralOptions.DefaultTimeZone, monitor.CurrentValue.TimeZone);
            Assert.Null(await LoadSettingAsync(factory, SystemSettingKeys.GeneralTimeZone));
        }
    }

    /// <summary>
    /// Several settings written at once are stored together and trigger a single reload
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task WritingSeveralSettingsReloadsOnce()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var monitor = factory.Services.GetRequiredService<IOptionsMonitor<OidcOptions>>();
            var reloads = 0;

            using (monitor.OnChange(_ => Interlocked.Increment(ref reloads)))
            {
                await GetService(factory).SetAsync([
                                                       new SystemSettingChange
                                                       {
                                                           Key = SystemSettingKeys.OidcAuthority,
                                                           Value = "https://auth.example.com/realms/tsundoku"
                                                       },
                                                       new SystemSettingChange
                                                       {
                                                           Key = SystemSettingKeys.OidcClientId,
                                                           Value = "tsundoku-web"
                                                       },
                                                       new SystemSettingChange
                                                       {
                                                           Key = SystemSettingKeys.OidcClientSecret,
                                                           Value = Secret,
                                                           IsSecret = true
                                                       }
                                                   ],
                                                   TestContext.Current.CancellationToken);
            }

            Assert.Equal(1, reloads);
            Assert.Equal("https://auth.example.com/realms/tsundoku", monitor.CurrentValue.Authority);
            Assert.Equal("tsundoku-web", monitor.CurrentValue.ClientId);
            Assert.Equal(Secret, monitor.CurrentValue.ClientSecret);
        }
    }

    /// <summary>
    /// Secret values are stored encrypted and provided decrypted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecretIsStoredEncrypted()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await GetService(factory).SetAsync(SystemSettingKeys.OidcClientSecret, Secret, true, TestContext.Current.CancellationToken);

            var stored = await LoadSettingAsync(factory, SystemSettingKeys.OidcClientSecret);

            Assert.NotNull(stored);
            Assert.True(stored.IsSecret);
            Assert.DoesNotContain(Secret, stored.Value, StringComparison.Ordinal);
            Assert.Equal(Secret, factory.Services.GetRequiredService<IOptionsMonitor<OidcOptions>>().CurrentValue.ClientSecret);
        }
    }

    /// <summary>
    /// Changing a secret setting into a regular setting stores the value in plain text
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecretFlagCanBeChanged()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);

            await service.SetAsync(SystemSettingKeys.AniListClientId, "12345", true, TestContext.Current.CancellationToken);
            await service.SetAsync(SystemSettingKeys.AniListClientId, "67890", false, TestContext.Current.CancellationToken);

            var stored = await LoadSettingAsync(factory, SystemSettingKeys.AniListClientId);

            Assert.NotNull(stored);
            Assert.False(stored.IsSecret);
            Assert.Equal("67890", stored.Value);
            Assert.Equal("67890", factory.Services.GetRequiredService<IOptionsMonitor<AniListOptions>>().CurrentValue.ClientId);
        }
    }

    /// <summary>
    /// Stored settings, including secrets, are loaded on startup
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SettingsAreLoadedOnStartup()
    {
        var connectionString = await _database.CreateDatabaseAsync();

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            await GetService(factory).SetAsync([
                                                   new SystemSettingChange
                                                   {
                                                       Key = SystemSettingKeys.GeneralTimeZone,
                                                       Value = "Asia/Tokyo"
                                                   },
                                                   new SystemSettingChange
                                                   {
                                                       Key = SystemSettingKeys.MetadataGoogleBooksApiKey,
                                                       Value = Secret,
                                                       IsSecret = true
                                                   }
                                               ],
                                               TestContext.Current.CancellationToken);
        }

        await using (var factory = new TsundokuApplicationFactory(connectionString))
        {
            Assert.Equal("Asia/Tokyo", factory.Services.GetRequiredService<IOptions<GeneralOptions>>().Value.TimeZone);
            Assert.Equal(Secret, factory.Services.GetRequiredService<IOptions<MetadataOptions>>().Value.GoogleBooksApiKey);
        }
    }

    /// <summary>
    /// Other configuration sources override stored settings
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConfigurationOverridesStoredSetting()
    {
        var settings = new Dictionary<string, string>
                       {
                           [SystemSettingKeys.GeneralTimeZone] = "UTC"
                       };

        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), settings))
        {
            await GetService(factory).SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, TestContext.Current.CancellationToken);

            Assert.Equal("UTC", factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>().CurrentValue.TimeZone);
            Assert.NotNull(await LoadSettingAsync(factory, SystemSettingKeys.GeneralTimeZone));
        }
    }

    /// <summary>
    /// A secret that cannot be decrypted is ignored without affecting the other settings
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndecryptableSecretIsIgnored()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                context.SystemSettings.Add(new SystemSetting
                                           {
                                               Key = SystemSettingKeys.OidcClientSecret,
                                               Value = "not-a-protected-payload",
                                               IsSecret = true
                                           });
                context.SystemSettings.Add(new SystemSetting
                                           {
                                               Key = SystemSettingKeys.OidcClientId,
                                               Value = "tsundoku-web"
                                           });

                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            await GetService(factory).ReloadAsync(TestContext.Current.CancellationToken);

            var options = factory.Services.GetRequiredService<IOptionsMonitor<OidcOptions>>().CurrentValue;

            Assert.Null(options.ClientSecret);
            Assert.Equal("tsundoku-web", options.ClientId);
        }
    }

    /// <summary>
    /// Gets the settings service of the server
    /// </summary>
    /// <param name="factory">Factory running the server</param>
    /// <returns>The settings service</returns>
    private static SystemSettingsService GetService(TsundokuApplicationFactory factory)
    {
        return factory.Services.GetRequiredService<SystemSettingsService>();
    }

    /// <summary>
    /// Loads the stored state of a setting
    /// </summary>
    /// <param name="factory">Factory running the server</param>
    /// <param name="key">Configuration key of the setting</param>
    /// <returns>The stored setting, or <see langword="null"/> if it does not exist</returns>
    private static async Task<SystemSetting?> LoadSettingAsync(TsundokuApplicationFactory factory, string key)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .SystemSettings
                              .AsNoTracking()
                              .SingleOrDefaultAsync(setting => setting.Key == key, TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods
}