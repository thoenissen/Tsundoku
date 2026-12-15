using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Tests.Infrastructure.Settings;

/// <summary>
/// Tests the configuration source of the system settings and the binding of the typed options
/// </summary>
public sealed class SystemSettingsConfigurationTests
{
    #region Methods

    /// <summary>
    /// An update replaces all previous values of the provider
    /// </summary>
    [Fact]
    public void UpdateReplacesAllValues()
    {
        var provider = new SystemSettingsConfigurationProvider();

        provider.Update([Setting("First", "1"), Setting("Second", "2")]);
        provider.Update([Setting("Second", "3")]);

        Assert.False(provider.TryGet("First", out _));
        Assert.True(provider.TryGet("Second", out var value));
        Assert.Equal("3", value);
    }

    /// <summary>
    /// Configuration keys of the provider are case-insensitive
    /// </summary>
    [Fact]
    public void KeysAreCaseInsensitive()
    {
        var provider = new SystemSettingsConfigurationProvider();

        provider.Update([Setting(SystemSettingKeys.OidcAuthority, "https://auth.example.com/realms/tsundoku")]);

        Assert.True(provider.TryGet(SystemSettingKeys.OidcAuthority.ToUpperInvariant(), out var value));
        Assert.Equal("https://auth.example.com/realms/tsundoku", value);
    }

    /// <summary>
    /// An update triggers the reload token of the provider
    /// </summary>
    [Fact]
    public void UpdateTriggersReload()
    {
        var provider = new SystemSettingsConfigurationProvider();
        var token = provider.GetReloadToken();

        provider.Update([Setting("Key", "Value")]);

        Assert.True(token.HasChanged);
    }

    /// <summary>
    /// The source returns the same provider every time it is built, so loaded values survive a rebuild of the configuration
    /// </summary>
    [Fact]
    public void SourceReturnsSameProvider()
    {
        var provider = new SystemSettingsConfigurationProvider();
        var source = new SystemSettingsConfigurationSource(provider);
        var builder = new ConfigurationBuilder();

        Assert.Same(provider, source.Build(builder));
        Assert.Same(provider, source.Build(builder));
    }

    /// <summary>
    /// Without stored settings the options use their defaults
    /// </summary>
    [Fact]
    public void OptionsUseDefaultsWithoutSettings()
    {
        using (var host = CreateHost())
        {
            var general = host.Services.GetRequiredService<IOptions<GeneralOptions>>().Value;
            var oidc = host.Services.GetRequiredService<IOptions<OidcOptions>>().Value;

            Assert.Equal("Europe/Berlin", general.TimeZone);
            Assert.Null(general.PublicBaseUrl);
            Assert.Null(oidc.Authority);
            Assert.Null(oidc.ClientId);
            Assert.Null(oidc.ClientSecret);
        }
    }

    /// <summary>
    /// Every typed option is bound to its system setting key
    /// </summary>
    [Fact]
    public void OptionsAreBoundToSettingKeys()
    {
        using (var host = CreateHost())
        {
            host.Services
                .GetRequiredService<SystemSettingsConfigurationProvider>()
                .Update([
                            Setting(SystemSettingKeys.OidcAuthority, "https://auth.example.com/realms/tsundoku"),
                            Setting(SystemSettingKeys.OidcClientId, "tsundoku-web"),
                            Setting(SystemSettingKeys.OidcClientSecret, "oidc-secret"),
                            Setting(SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com"),
                            Setting(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"),
                            Setting(SystemSettingKeys.AniListClientId, "12345"),
                            Setting(SystemSettingKeys.AniListClientSecret, "anilist-secret"),
                            Setting(SystemSettingKeys.MetadataGoogleBooksApiKey, "google-key")
                        ]);

            var oidc = host.Services.GetRequiredService<IOptions<OidcOptions>>().Value;
            var general = host.Services.GetRequiredService<IOptions<GeneralOptions>>().Value;
            var aniList = host.Services.GetRequiredService<IOptions<AniListOptions>>().Value;
            var metadata = host.Services.GetRequiredService<IOptions<MetadataOptions>>().Value;

            Assert.Equal("https://auth.example.com/realms/tsundoku", oidc.Authority);
            Assert.Equal("tsundoku-web", oidc.ClientId);
            Assert.Equal("oidc-secret", oidc.ClientSecret);
            Assert.Equal("https://app.example.com", general.PublicBaseUrl);
            Assert.Equal("Asia/Tokyo", general.TimeZone);
            Assert.Equal("12345", aniList.ClientId);
            Assert.Equal("anilist-secret", aniList.ClientSecret);
            Assert.Equal("google-key", metadata.GoogleBooksApiKey);
        }
    }

    /// <summary>
    /// An update of the provider is visible through <see cref="IOptionsMonitor{TOptions}"/>
    /// </summary>
    [Fact]
    public void UpdateIsVisibleThroughOptionsMonitor()
    {
        using (var host = CreateHost())
        {
            var monitor = host.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();
            var provider = host.Services.GetRequiredService<SystemSettingsConfigurationProvider>();

            Assert.Equal(GeneralOptions.DefaultTimeZone, monitor.CurrentValue.TimeZone);

            provider.Update([Setting(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo")]);

            Assert.Equal("Asia/Tokyo", monitor.CurrentValue.TimeZone);

            provider.Update([]);

            Assert.Equal(GeneralOptions.DefaultTimeZone, monitor.CurrentValue.TimeZone);
        }
    }

    /// <summary>
    /// Other configuration sources override stored settings, regardless of the order in which they are added
    /// </summary>
    /// <param name="addBefore">Whether the other source is added before the system settings are registered</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OtherSourcesOverrideStoredSettings(bool addBefore)
    {
        var overrides = new Dictionary<string, string?>
                        {
                            [SystemSettingKeys.GeneralTimeZone] = "UTC"
                        };

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        if (addBefore)
        {
            builder.Configuration.AddInMemoryCollection(overrides);
        }

        builder.AddTsundokuSystemSettings();

        if (addBefore == false)
        {
            builder.Configuration.AddInMemoryCollection(overrides);
        }

        using (var host = builder.Build())
        {
            var monitor = host.Services.GetRequiredService<IOptionsMonitor<GeneralOptions>>();

            host.Services
                .GetRequiredService<SystemSettingsConfigurationProvider>()
                .Update([
                            Setting(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"),
                            Setting(SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com")
                        ]);

            Assert.Equal("UTC", monitor.CurrentValue.TimeZone);
            Assert.Equal("https://app.example.com", monitor.CurrentValue.PublicBaseUrl);
        }
    }

    /// <summary>
    /// Creates a setting value for the provider
    /// </summary>
    /// <param name="key">Configuration key</param>
    /// <param name="value">Value</param>
    /// <returns>The setting value</returns>
    private static KeyValuePair<string, string> Setting(string key, string value)
    {
        return new KeyValuePair<string, string>(key, value);
    }

    /// <summary>
    /// Creates a host with the system settings registered
    /// </summary>
    /// <returns>The host</returns>
    private static IHost CreateHost()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.AddTsundokuSystemSettings();

        return builder.Build();
    }

    #endregion // Methods
}