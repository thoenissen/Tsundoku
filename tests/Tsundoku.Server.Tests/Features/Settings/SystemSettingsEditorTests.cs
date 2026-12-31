using System.Text.Json;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Tsundoku.Server.Features.Settings;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Tests.Features.Settings;

/// <summary>
/// Tests how the settings in effect are returned to the system settings page
/// </summary>
public sealed class SystemSettingsEditorTests
{
    #region Methods

    /// <summary>
    /// The response tells that the secrets exist without containing them
    /// </summary>
    [Fact]
    public void ResponseContainsNoSecret()
    {
        using (var host = CreateHost([]))
        {
            Store(host,
                  (SystemSettingKeys.AniListClientId, "12345"),
                  (SystemSettingKeys.AniListClientSecret, "anilist-secret"),
                  (SystemSettingKeys.MetadataGoogleBooksApiKey, "google-key"),
                  (SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"));

            var settings = GetSettings(host);
            var json = JsonSerializer.Serialize(settings, JsonSerializerOptions.Web);

            Assert.Equal("12345", settings.AniListClientId);
            Assert.True(settings.HasAniListClientSecret);
            Assert.True(settings.HasGoogleBooksApiKey);
            Assert.Equal("Asia/Tokyo", settings.TimeZone);
            Assert.Empty(settings.OverriddenSettings);
            Assert.DoesNotContain("anilist-secret", json, StringComparison.Ordinal);
            Assert.DoesNotContain("google-key", json, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Without stored settings the response contains the defaults
    /// </summary>
    [Fact]
    public void DefaultsAreReturnedWithoutSettings()
    {
        using (var host = CreateHost([]))
        {
            var settings = GetSettings(host);

            Assert.Null(settings.AniListClientId);
            Assert.False(settings.HasAniListClientSecret);
            Assert.False(settings.HasGoogleBooksApiKey);
            Assert.Equal(GeneralOptions.DefaultTimeZone, settings.TimeZone);
            Assert.Contains(GeneralOptions.DefaultTimeZone, settings.TimeZones);
        }
    }

    /// <summary>
    /// Every setting fixed by the server configuration is listed
    /// </summary>
    /// <param name="key">Configuration key of the setting</param>
    /// <param name="expected">Expected setting</param>
    [Theory]
    [InlineData(SystemSettingKeys.AniListClientId, SystemSettingsField.AniListClientId)]
    [InlineData(SystemSettingKeys.AniListClientSecret, SystemSettingsField.AniListClientSecret)]
    [InlineData(SystemSettingKeys.MetadataGoogleBooksApiKey, SystemSettingsField.GoogleBooksApiKey)]
    [InlineData(SystemSettingKeys.GeneralTimeZone, SystemSettingsField.TimeZone)]
    public void OverriddenSettingIsListed(string key, SystemSettingsField expected)
    {
        var configuration = new Dictionary<string, string?>
                            {
                                [key] = "UTC"
                            };

        using (var host = CreateHost(configuration))
        {
            Assert.Equal([expected], GetSettings(host).OverriddenSettings);
        }
    }

    /// <summary>
    /// The redirect URL is based on the public base URL, or on the request if none is configured
    /// </summary>
    [Fact]
    public void RedirectUrlUsesPublicBaseUrlOrRequest()
    {
        using (var host = CreateHost([]))
        {
            Assert.Equal("https://request.example.com:8443/api/anilist/callback", GetSettings(host).AniListRedirectUrl);

            Store(host, (SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com/"));

            Assert.Equal("https://app.example.com/api/anilist/callback", GetSettings(host).AniListRedirectUrl);
        }
    }

    /// <summary>
    /// Gets the settings for a request to another origin than the public base URL
    /// </summary>
    /// <param name="host">Host</param>
    /// <returns>The settings</returns>
    private static SystemSettingsResponse GetSettings(IHost host)
    {
        var context = new DefaultHttpContext();

        context.Request.Scheme = "https";
        context.Request.Host = new HostString("request.example.com", 8443);

        return host.Services
                   .GetRequiredService<SystemSettingsEditor>()
                   .GetSettings(context.Request);
    }

    /// <summary>
    /// Replaces the stored settings of a host
    /// </summary>
    /// <param name="host">Host</param>
    /// <param name="settings">Keys and values</param>
    private static void Store(IHost host, params (string Key, string Value)[] settings)
    {
        host.Services
            .GetRequiredService<SystemSettingsConfigurationProvider>()
            .Update(settings.Select(setting => new KeyValuePair<string, string>(setting.Key, setting.Value)));
    }

    /// <summary>
    /// Creates a host with the system settings registered
    /// </summary>
    /// <param name="configuration">Values of the server configuration</param>
    /// <returns>The host</returns>
    private static IHost CreateHost(Dictionary<string, string?> configuration)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.Configuration.AddInMemoryCollection(configuration);
        builder.AddTsundokuSystemSettings();
        builder.Services.AddLogging();
        builder.Services.AddDataProtection();
        builder.Services.AddTsundokuSettings();

        return builder.Build();
    }

    #endregion // Methods
}