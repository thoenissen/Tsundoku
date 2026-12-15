using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Server.Infrastructure.Settings;

namespace Tsundoku.Server.Tests.Infrastructure.Authentication;

/// <summary>
/// Tests that the OpenID Connect handler is configured from the system settings and follows their changes
/// </summary>
public sealed class OpenIdConnectOptionsTests
{
    #region Methods

    /// <summary>
    /// Without settings the handler gets an empty static configuration, so it can be initialized in setup mode
    /// </summary>
    [Fact]
    public void UnconfiguredHandlerIsInactive()
    {
        using (var host = CreateHost())
        {
            var options = GetOptions(host);

            Assert.Null(options.Authority);
            Assert.NotNull(options.Configuration);
            Assert.NotNull(options.ConfigurationManager);

            options.Validate(OpenIdConnectDefaults.AuthenticationScheme);
        }
    }

    /// <summary>
    /// The handler uses the stored settings with the authorization code flow and PKCE
    /// </summary>
    [Fact]
    public void ConfiguredHandlerUsesSettings()
    {
        using (var host = CreateHost())
        {
            Configure(host, "https://auth.example.com/realms/tsundoku");

            var options = GetOptions(host);

            Assert.Equal("https://auth.example.com/realms/tsundoku", options.Authority);
            Assert.Equal("tsundoku-web", options.ClientId);
            Assert.Equal("secret", options.ClientSecret);
            Assert.Equal(OpenIdConnectResponseType.Code, options.ResponseType);
            Assert.True(options.UsePkce);
            Assert.True(options.RequireHttpsMetadata);
            Assert.False(options.MapInboundClaims);
            Assert.Equal(typeof(TsundokuOpenIdConnectEvents), options.EventsType);
            Assert.Contains(OpenIdConnectScope.OpenIdProfile, options.Scope);
        }
    }

    /// <summary>
    /// Changing the settings clears the cached handler options, which creates a new configuration manager
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedSettingsResetHandler()
    {
        using (var host = CreateHost())
        {
            await host.StartAsync(TestContext.Current.CancellationToken);

            Configure(host, "https://auth.example.com/realms/first");

            var first = GetOptions(host);

            Configure(host, "https://auth.example.com/realms/second");

            var second = GetOptions(host);

            Assert.Equal("https://auth.example.com/realms/first", first.Authority);
            Assert.Equal("https://auth.example.com/realms/second", second.Authority);
            Assert.NotSame(first.ConfigurationManager, second.ConfigurationManager);

            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Creates a host with the system settings and the authentication registered
    /// </summary>
    /// <returns>The host</returns>
    private static IHost CreateHost()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        builder.AddTsundokuSystemSettings();
        builder.Services.AddLogging();
        builder.Services.AddDataProtection();
        builder.Services.AddTsundokuAuthentication();

        return builder.Build();
    }

    /// <summary>
    /// Stores provider settings in the configuration of a host
    /// </summary>
    /// <param name="host">Host</param>
    /// <param name="authority">Authority of the provider</param>
    private static void Configure(IHost host, string authority)
    {
        host.Services
            .GetRequiredService<SystemSettingsConfigurationProvider>()
            .Update([
                        new KeyValuePair<string, string>(SystemSettingKeys.OidcAuthority, authority),
                        new KeyValuePair<string, string>(SystemSettingKeys.OidcClientId, "tsundoku-web"),
                        new KeyValuePair<string, string>(SystemSettingKeys.OidcClientSecret, "secret")
                    ]);
    }

    /// <summary>
    /// Gets the current options of the handler
    /// </summary>
    /// <param name="host">Host</param>
    /// <returns>The options</returns>
    private static OpenIdConnectOptions GetOptions(IHost host)
    {
        return host.Services
                   .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
                   .Get(OpenIdConnectDefaults.AuthenticationScheme);
    }

    #endregion // Methods
}