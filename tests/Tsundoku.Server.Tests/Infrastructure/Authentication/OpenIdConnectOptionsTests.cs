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
    /// A configuration reload that leaves the settings of the provider unchanged keeps the cached handler options
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnrelatedSettingsKeepHandler()
    {
        using (var host = CreateHost())
        {
            await host.StartAsync(TestContext.Current.CancellationToken);

            Configure(host, "https://auth.example.com/realms/tsundoku");

            var first = GetOptions(host);

            Configure(host, "https://auth.example.com/realms/tsundoku", new KeyValuePair<string, string>(SystemSettingKeys.GeneralPublicBaseUrl, "https://app.example.com"));

            var second = GetOptions(host);

            Assert.Same(first, second);

            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// A changed client secret resets the handler
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedClientSecretResetsHandler()
    {
        using (var host = CreateHost())
        {
            await host.StartAsync(TestContext.Current.CancellationToken);

            Configure(host, "https://auth.example.com/realms/tsundoku");

            var first = GetOptions(host);

            Configure(host, "https://auth.example.com/realms/tsundoku", new KeyValuePair<string, string>(SystemSettingKeys.OidcClientSecret, "rotated"));

            var second = GetOptions(host);

            Assert.NotSame(first, second);
            Assert.Equal("rotated", second.ClientSecret);

            await host.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// The handler reaches the provider through the registered HTTP client with a limited response size
    /// </summary>
    [Fact]
    public void HandlerUsesRegisteredBackchannel()
    {
        using (var host = CreateHost())
        {
            Configure(host, "https://auth.example.com/realms/tsundoku");

            var backchannel = GetOptions(host).Backchannel;

            Assert.Equal(TsundokuAuthenticationServiceCollectionExtensions.BackchannelMaxResponseSize, backchannel.MaxResponseContentBufferSize);
            Assert.Equal(TsundokuAuthenticationServiceCollectionExtensions.BackchannelTimeout, backchannel.Timeout);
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
    /// <param name="overrides">Additional settings, which replace the defaults of the same key</param>
    private static void Configure(IHost host, string authority, params KeyValuePair<string, string>[] overrides)
    {
        var settings = new Dictionary<string, string>
                       {
                           [SystemSettingKeys.OidcAuthority] = authority,
                           [SystemSettingKeys.OidcClientId] = "tsundoku-web",
                           [SystemSettingKeys.OidcClientSecret] = "secret"
                       };

        foreach (var (key, value) in overrides)
        {
            settings[key] = value;
        }

        host.Services
            .GetRequiredService<SystemSettingsConfigurationProvider>()
            .Update(settings);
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