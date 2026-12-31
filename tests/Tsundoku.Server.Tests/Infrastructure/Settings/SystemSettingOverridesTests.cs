using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Tests.Infrastructure.Settings;

/// <summary>
/// Tests the detection of settings fixed by the server configuration
/// </summary>
public sealed class SystemSettingOverridesTests
{
    #region Methods

    /// <summary>
    /// Only a value of another source counts, regardless of whether the source is added before or after the stored settings
    /// </summary>
    /// <param name="addBefore">Whether the other source is added before the system settings are registered</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyOtherSourcesOverride(bool addBefore)
    {
        var values = new Dictionary<string, string?>
                     {
                         [SystemSettingKeys.GeneralTimeZone] = "UTC",
                         [SystemSettingKeys.AniListClientId] = string.Empty
                     };

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        if (addBefore)
        {
            builder.Configuration.AddInMemoryCollection(values);
        }

        builder.AddTsundokuSystemSettings();

        if (addBefore == false)
        {
            builder.Configuration.AddInMemoryCollection(values);
        }

        using (var host = builder.Build())
        {
            host.Services
                .GetRequiredService<SystemSettingsConfigurationProvider>()
                .Update([
                            new KeyValuePair<string, string>(SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"),
                            new KeyValuePair<string, string>(SystemSettingKeys.MetadataGoogleBooksApiKey, "key")
                        ]);

            var overrides = new SystemSettingOverrides(host.Services.GetRequiredService<IConfiguration>());

            Assert.True(overrides.IsOverridden(SystemSettingKeys.GeneralTimeZone));
            Assert.True(overrides.IsOverridden(SystemSettingKeys.AniListClientId));
            Assert.False(overrides.IsOverridden(SystemSettingKeys.MetadataGoogleBooksApiKey));
            Assert.False(overrides.IsOverridden(SystemSettingKeys.AniListClientSecret));
        }
    }

    #endregion // Methods
}