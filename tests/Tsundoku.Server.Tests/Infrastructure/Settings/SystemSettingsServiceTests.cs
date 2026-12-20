using System.Globalization;

using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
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
    /// The values of known secret keys are stored encrypted even if the caller does not flag them as secret
    /// </summary>
    /// <param name="key">Known secret key</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(SystemSettingKeys.OidcClientSecret)]
    [InlineData(SystemSettingKeys.AniListClientSecret)]
    [InlineData(SystemSettingKeys.MetadataGoogleBooksApiKey)]
    public async Task KnownSecretIsAlwaysEncrypted(string key)
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await GetService(factory).SetAsync(key, Secret, false, TestContext.Current.CancellationToken);

            var stored = await LoadSettingAsync(factory, key);

            Assert.NotNull(stored);
            Assert.True(stored.IsSecret);
            Assert.DoesNotContain(Secret, stored.Value, StringComparison.Ordinal);
            Assert.Equal(Secret, factory.Services.GetRequiredService<IConfiguration>()[key]);
        }
    }

    /// <summary>
    /// A known secret cannot be downgraded to a plain text value
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KnownSecretCannotBeStoredInPlainText()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);

            await service.SetAsync(SystemSettingKeys.OidcClientSecret, Secret, true, TestContext.Current.CancellationToken);
            await service.SetAsync(SystemSettingKeys.OidcClientSecret.ToLowerInvariant(), "changed-" + Secret, false, TestContext.Current.CancellationToken);

            var stored = await LoadSettingAsync(factory, SystemSettingKeys.OidcClientSecret);

            Assert.NotNull(stored);
            Assert.True(stored.IsSecret);
            Assert.DoesNotContain(Secret, stored.Value, StringComparison.Ordinal);
            Assert.Equal("changed-" + Secret, factory.Services.GetRequiredService<IOptionsMonitor<OidcOptions>>().CurrentValue.ClientSecret);
        }
    }

    /// <summary>
    /// A known key is stored in its canonical casing, whatever casing the caller uses
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KnownKeyIsStoredInCanonicalCasing()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await GetService(factory).SetAsync(SystemSettingKeys.GeneralTimeZone.ToUpperInvariant(), "Asia/Tokyo", false, TestContext.Current.CancellationToken);

            var settings = await LoadAllSettingsAsync(factory);

            var setting = Assert.Single(settings);

            Assert.Equal(SystemSettingKeys.GeneralTimeZone, setting.Key);
            Assert.Equal("Asia/Tokyo", factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>().CurrentValue.TimeZone);
        }
    }

    /// <summary>
    /// Keys that only differ in casing refer to the same setting
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task KeysDifferingInCasingShareOneSetting()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);

            await service.SetAsync("Custom:Key", "first", false, TestContext.Current.CancellationToken);
            await service.SetAsync("custom:KEY", "second", false, TestContext.Current.CancellationToken);
            await service.SetAsync([
                                       new SystemSettingChange
                                       {
                                           Key = "CUSTOM:key",
                                           Value = "third"
                                       },
                                       new SystemSettingChange
                                       {
                                           Key = "custom:key",
                                           Value = "fourth"
                                       }
                                   ],
                                   TestContext.Current.CancellationToken);

            var setting = Assert.Single(await LoadAllSettingsAsync(factory));

            Assert.Equal("Custom:Key", setting.Key);
            Assert.Equal("fourth", setting.Value);
            Assert.Equal("fourth", factory.Services.GetRequiredService<IConfiguration>()["custom:key"]);
        }
    }

    /// <summary>
    /// The database rejects two settings whose keys only differ in casing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DatabaseRejectsKeysDifferingOnlyInCasing()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                context.SystemSettings.Add(new SystemSetting
                                           {
                                               Key = SystemSettingKeys.GeneralTimeZone,
                                               Value = "Asia/Tokyo"
                                           });
                context.SystemSettings.Add(new SystemSetting
                                           {
                                               Key = SystemSettingKeys.GeneralTimeZone.ToLowerInvariant(),
                                               Value = "UTC"
                                           });

                await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }
    }

    /// <summary>
    /// A cancellation after the settings have been stored still reloads the configuration
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationAfterSaveStillReloadsConfiguration()
    {
        using (var interceptor = new CancelAfterSettingsSaveInterceptor())
        {
            await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
            {
                await using (var cancellingFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.ConfigureDbContext<TsundokuDbContext>(options => options.AddInterceptors(interceptor)))))
                {
                    var service = cancellingFactory.Services.GetRequiredService<SystemSettingsService>();
                    var monitor = cancellingFactory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();

                    await service.SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, interceptor.CancellationToken);

                    Assert.True(interceptor.CancellationToken.IsCancellationRequested);
                    Assert.Equal("Asia/Tokyo", monitor.CurrentValue.TimeZone);
                }
            }
        }
    }

    /// <summary>
    /// A change listener of the configuration can write settings itself, because it does not run while the settings are locked
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangeListenerRunsOutsideTheLock()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);
            var monitor = factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();
            var listenerCalls = 0;
            var nestedWriteCompleted = false;

            using (monitor.OnChange(_ =>
                                    {
                                        if (Interlocked.Increment(ref listenerCalls) == 1)
                                        {
                                            var nestedWrite = service.SetAsync(SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com", false, TestContext.Current.CancellationToken);

                                            nestedWriteCompleted = SpinWait.SpinUntil(() => nestedWrite.IsCompleted, TimeSpan.FromSeconds(10));
                                        }
                                    }))
            {
                await Task.Run(() => service.SetAsync(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo", false, TestContext.Current.CancellationToken),
                               TestContext.Current.CancellationToken);
            }

            Assert.True(nestedWriteCompleted);
            Assert.Equal("Asia/Tokyo", monitor.CurrentValue.TimeZone);
            Assert.Equal("https://app.example.com", monitor.CurrentValue.PublicBaseUrl);
        }
    }

    /// <summary>
    /// After concurrent writes, the configuration reflects the stored state
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ConcurrentWritesLeaveLatestStateInConfiguration()
    {
        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            var service = GetService(factory);

            var writes = Enumerable.Range(0, 10)
                                   .Select(index => Task.Run(() => service.SetAsync(SystemSettingKeys.GeneralTimeZone, $"Zone/{index}", false, TestContext.Current.CancellationToken),
                                                             TestContext.Current.CancellationToken))
                                   .ToList();

            await Task.WhenAll(writes);

            var stored = await LoadSettingAsync(factory, SystemSettingKeys.GeneralTimeZone);

            Assert.NotNull(stored);
            Assert.Equal(stored.Value, factory.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>().CurrentValue.TimeZone);
        }
    }

    /// <summary>
    /// The secret flag of a setting that is not a known secret follows the caller
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecretFlagOfRegularSettingCanBeChanged()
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
    /// A secret that cannot be decrypted is reported by a single warning that names only its key, never the stored payload
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UndecryptableSecretLogsOnlyKey()
    {
        var payload = $"not-a-protected-payload-{Guid.NewGuid():N}";

        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync()))
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<TsundokuDbContext>();

                context.SystemSettings.Add(new SystemSetting
                                           {
                                               Key = SystemSettingKeys.OidcClientSecret,
                                               Value = payload,
                                               IsSecret = true
                                           });

                await context.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            await GetService(factory).ReloadAsync(TestContext.Current.CancellationToken);

            var warning = Assert.Single(factory.Logs.Entries,
                                        entry => entry.Category == typeof(SystemSettingsService).FullName
                                                 && entry.Level == LogLevel.Warning);

            Assert.Equal(SystemSettingKeys.OidcClientSecret, warning.Properties.GetValueOrDefault("Key"));
            Assert.Contains(SystemSettingKeys.OidcClientSecret, warning.Message, StringComparison.Ordinal);

            Assert.All(factory.Logs.Entries,
                       entry =>
                       {
                           Assert.DoesNotContain(payload, entry.Message, StringComparison.Ordinal);
                           Assert.DoesNotContain(payload, entry.Exception?.ToString() ?? string.Empty, StringComparison.Ordinal);
                           Assert.All(entry.Properties.Values,
                                      value => Assert.DoesNotContain(payload, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, StringComparison.Ordinal));
                       });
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

    /// <summary>
    /// Loads the stored state of all settings
    /// </summary>
    /// <param name="factory">Factory running the server</param>
    /// <returns>The stored settings</returns>
    private static async Task<List<SystemSetting>> LoadAllSettingsAsync(TsundokuApplicationFactory factory)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .SystemSettings
                              .AsNoTracking()
                              .ToListAsync(TestContext.Current.CancellationToken);
        }
    }

    #endregion // Methods
}