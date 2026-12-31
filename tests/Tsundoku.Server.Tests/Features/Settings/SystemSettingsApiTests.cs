using System.Net;
using System.Net.Http.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Settings;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Settings;

/// <summary>
/// Tests the API of the system settings page within the whole application
/// </summary>
[Trait("Category", "Integration")]
public sealed class SystemSettingsApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Path of the system settings
    /// </summary>
    private const string SettingsPath = "/api/settings/system";

    /// <summary>
    /// Path of the change feed
    /// </summary>
    private const string ChangesPath = "/api/sync/changes";

    /// <summary>
    /// Client secret of AniList
    /// </summary>
    private const string ClientSecret = "anilist-client-secret";

    /// <summary>
    /// API key of Google Books
    /// </summary>
    private const string ApiKey = "google-books-api-key";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider configured for the server
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public SystemSettingsApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Saved settings are in effect as soon as the request is answered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SavedSettingsTakeEffectWithoutRestart()
    {
        using (var client = await CreateSignedInClientAsync(Factory))
        {
            Assert.Equal(GeneralOptions.DefaultTimeZone, (await GetSettingsAsync(client)).TimeZone);

            var saved = await SaveAsync(client, CreateCompleteRequest());
            var loaded = await GetSettingsAsync(client);

            Assert.All([saved, loaded],
                       settings =>
                       {
                           Assert.Equal("12345", settings.AniListClientId);
                           Assert.True(settings.HasAniListClientSecret);
                           Assert.True(settings.HasGoogleBooksApiKey);
                           Assert.Equal("Asia/Tokyo", settings.TimeZone);
                       });

            Assert.Equal("Asia/Tokyo", GetOptions<GeneralOptions>().TimeZone);
            Assert.Equal(("12345", ClientSecret), (GetOptions<AniListOptions>().ClientId, GetOptions<AniListOptions>().ClientSecret));
            Assert.Equal(ApiKey, GetOptions<MetadataOptions>().GoogleBooksApiKey);

            var changes = await client.GetFromJsonAsync<SyncChangesResponse>(ChangesPath, TestContext.Current.CancellationToken);

            Assert.Equal("Asia/Tokyo", changes?.TimeZone);
        }
    }

    /// <summary>
    /// No response and no log entry contains a secret, and the secrets are stored encrypted
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecretsAreNeverReturned()
    {
        var rejected = CreateCompleteRequest();

        rejected.TimeZone = "Europe/Unknown";

        using (var client = await CreateSignedInClientAsync(Factory))
        {
            var bodies = new List<string>();

            foreach (var (request, expected) in new[] { (CreateCompleteRequest(), HttpStatusCode.OK), (rejected, HttpStatusCode.BadRequest) })
            {
                using (var response = await client.PutAsJsonAsync(SettingsPath, request, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(expected, response.StatusCode);

                    bodies.Add(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                }
            }

            bodies.Add(await client.GetStringAsync(SettingsPath, TestContext.Current.CancellationToken));
            bodies.Add(await client.GetStringAsync(ChangesPath, TestContext.Current.CancellationToken));

            Assert.All(bodies, AssertContainsNoSecret);
        }

        Assert.All(Factory.Logs.Entries,
                   entry =>
                   {
                       AssertContainsNoSecret(entry.Message);
                       AssertContainsNoSecret(entry.Exception?.ToString() ?? string.Empty);
                       Assert.All(entry.Properties.Values, value => AssertContainsNoSecret(value?.ToString() ?? string.Empty));
                   });

        var stored = await GetStoredSettingsAsync();

        Assert.All(stored.Values, setting => AssertContainsNoSecret(setting.Value));
        Assert.True(stored[SystemSettingKeys.AniListClientSecret].IsSecret);
        Assert.True(stored[SystemSettingKeys.MetadataGoogleBooksApiKey].IsSecret);
    }

    /// <summary>
    /// Values missing in a request keep what was stored in the meantime, for example by another device
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingValuesAreKept()
    {
        using (var client = await CreateSignedInClientAsync(Factory))
        {
            var request = CreateCompleteRequest();

            request.GoogleBooksApiKey = null;

            await SaveAsync(client, request);

            var before = await GetStoredSettingsAsync();

            await SaveAsync(client,
                            new UpdateSystemSettingsRequest
                            {
                                TimeZone = "America/New_York"
                            });
            await SaveAsync(client,
                            new UpdateSystemSettingsRequest
                            {
                                GoogleBooksApiKey = ApiKey
                            });

            var after = await GetStoredSettingsAsync();

            Assert.Equal("12345", after[SystemSettingKeys.AniListClientId].Value);
            Assert.Equal(before[SystemSettingKeys.AniListClientSecret].Value, after[SystemSettingKeys.AniListClientSecret].Value);
            Assert.Equal("America/New_York", after[SystemSettingKeys.GeneralTimeZone].Value);
            Assert.Equal(ApiKey, GetOptions<MetadataOptions>().GoogleBooksApiKey);
        }
    }

    /// <summary>
    /// Clearing the client ID removes the AniList client completely, and the flag removes the API key
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SecretsCanBeRemoved()
    {
        using (var client = await CreateSignedInClientAsync(Factory))
        {
            await SaveAsync(client, CreateCompleteRequest());

            var settings = await SaveAsync(client,
                                           new UpdateSystemSettingsRequest
                                           {
                                               AniListClientId = string.Empty,
                                               RemoveGoogleBooksApiKey = true
                                           });

            Assert.Null(settings.AniListClientId);
            Assert.False(settings.HasAniListClientSecret);
            Assert.False(settings.HasGoogleBooksApiKey);
        }

        Assert.Equal([SystemSettingKeys.GeneralTimeZone], (await GetStoredSettingsAsync()).Keys);
        Assert.Null(GetOptions<AniListOptions>().ClientId);
        Assert.Null(GetOptions<AniListOptions>().ClientSecret);
        Assert.Null(GetOptions<MetadataOptions>().GoogleBooksApiKey);
    }

    /// <summary>
    /// The redirect URL to register is based on the public base URL instead of the address of the request
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RedirectUrlUsesPublicBaseUrl()
    {
        using (var client = await CreateSignedInClientAsync(Factory))
        {
            Assert.Equal("https://localhost/api/anilist/callback", (await GetSettingsAsync(client)).AniListRedirectUrl);

            await Factory.Services
                         .GetRequiredService<SystemSettingsService>()
                         .SetAsync(SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com", false, TestContext.Current.CancellationToken);

            Assert.Equal("https://app.example.com/api/anilist/callback", (await GetSettingsAsync(client)).AniListRedirectUrl);
        }
    }

    /// <summary>
    /// A setting fixed by the server configuration is reported and not stored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task OverriddenSettingIsNotStored()
    {
        var configuration = _provider.CreateSettings();

        configuration[SystemSettingKeys.GeneralTimeZone] = "UTC";

        await using (var factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), configuration))
        {
            using (var client = await CreateSignedInClientAsync(factory))
            {
                var settings = await SaveAsync(client, CreateCompleteRequest());

                Assert.Equal("UTC", settings.TimeZone);
                Assert.Equal([SystemSettingsField.TimeZone], settings.OverriddenSettings);
            }

            var stored = await GetStoredSettingsAsync(factory);

            Assert.DoesNotContain(SystemSettingKeys.GeneralTimeZone, stored.Keys);
            Assert.Contains(SystemSettingKeys.AniListClientId, stored.Keys);
        }
    }

    /// <summary>
    /// A rejected request names the reason and stores nothing
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectedSettingsAreNotStored()
    {
        var request = CreateCompleteRequest();

        request.AniListClientSecret = null;

        using (var client = await CreateSignedInClientAsync(Factory))
        {
            using (var response = await client.PutAsJsonAsync(SettingsPath, request, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

                var rejection = await response.Content.ReadFromJsonAsync<SystemSettingsErrorResponse>(TestContext.Current.CancellationToken);

                Assert.Equal(SystemSettingsError.MissingAniListClientSecret, rejection?.Error);
            }
        }

        Assert.Empty(await GetStoredSettingsAsync());
    }

    /// <summary>
    /// Reading and saving the settings require a signed-in user
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AnonymousRequestsAreRejected()
    {
        using (var client = Factory.CreateBrowserClient())
        {
            client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

            using (var response = await client.GetAsync(SettingsPath, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }

            using (var response = await client.PutAsJsonAsync(SettingsPath, CreateCompleteRequest(), TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }

        Assert.Empty(await GetStoredSettingsAsync());
    }

    /// <summary>
    /// Saving the settings requires the anti-CSRF header
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MissingCsrfHeaderIsRejected()
    {
        using (var client = await CreateSignedInClientAsync(Factory))
        {
            client.DefaultRequestHeaders.Remove(ApiHeaders.Csrf);

            using (var response = await client.PutAsJsonAsync(SettingsPath, CreateCompleteRequest(), TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        Assert.Empty(await GetStoredSettingsAsync());
    }

    /// <summary>
    /// Creates a request that changes every setting
    /// </summary>
    /// <returns>The request</returns>
    private static UpdateSystemSettingsRequest CreateCompleteRequest()
    {
        return new UpdateSystemSettingsRequest
               {
                   AniListClientId = "12345",
                   AniListClientSecret = ClientSecret,
                   GoogleBooksApiKey = ApiKey,
                   TimeZone = "Asia/Tokyo"
               };
    }

    /// <summary>
    /// Asserts that a text contains none of the secrets
    /// </summary>
    /// <param name="text">Text</param>
    private static void AssertContainsNoSecret(string text)
    {
        Assert.DoesNotContain(ClientSecret, text, StringComparison.Ordinal);
        Assert.DoesNotContain(ApiKey, text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Loads the settings
    /// </summary>
    /// <param name="client">Client of a signed-in user</param>
    /// <returns>The settings</returns>
    private static async Task<SystemSettingsResponse> GetSettingsAsync(HttpClient client)
    {
        var settings = await client.GetFromJsonAsync<SystemSettingsResponse>(SettingsPath, TestContext.Current.CancellationToken);

        Assert.NotNull(settings);

        return settings;
    }

    /// <summary>
    /// Saves settings and asserts that they are accepted
    /// </summary>
    /// <param name="client">Client of a signed-in user</param>
    /// <param name="request">Edited settings</param>
    /// <returns>The returned settings</returns>
    private static async Task<SystemSettingsResponse> SaveAsync(HttpClient client, UpdateSystemSettingsRequest request)
    {
        using (var response = await client.PutAsJsonAsync(SettingsPath, request, TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var settings = await response.Content.ReadFromJsonAsync<SystemSettingsResponse>(TestContext.Current.CancellationToken);

            Assert.NotNull(settings);

            return settings;
        }
    }

    /// <summary>
    /// Gets the stored settings by key
    /// </summary>
    /// <param name="factory">Factory of the server</param>
    /// <returns>The settings</returns>
    private static async Task<Dictionary<string, SystemSetting>> GetStoredSettingsAsync(TsundokuApplicationFactory factory)
    {
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            return await scope.ServiceProvider
                              .GetRequiredService<TsundokuDbContext>()
                              .SystemSettings
                              .AsNoTracking()
                              .ToDictionaryAsync(setting => setting.Key, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gets the stored settings of the default server by key
    /// </summary>
    /// <returns>The settings</returns>
    private Task<Dictionary<string, SystemSetting>> GetStoredSettingsAsync()
    {
        return GetStoredSettingsAsync(Factory);
    }

    /// <summary>
    /// Gets the options currently used by the default server
    /// </summary>
    /// <typeparam name="TOptions">Type of the options</typeparam>
    /// <returns>The options</returns>
    private TOptions GetOptions<TOptions>()
    {
        return Factory.Services
                      .GetRequiredService<IOptionsMonitor<TOptions>>()
                      .CurrentValue;
    }

    /// <summary>
    /// Creates a client of a signed-in user, which sends the anti-CSRF header
    /// </summary>
    /// <param name="factory">Factory of the server</param>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync(TsundokuApplicationFactory factory)
    {
        var client = factory.CreateBrowserClient();

        await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), _provider.CreateSettings());
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        _provider.Dispose();
    }

    #endregion // IAsyncDisposable
}