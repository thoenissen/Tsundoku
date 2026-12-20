using System.Security.Cryptography;
using System.Text;

using Microsoft.Extensions.Options;

using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Detects the setup mode, manages the one-time setup token and stores the settings of the first-run setup
/// </summary>
/// <remarks>
/// The application is in setup mode while the OpenID Connect settings are incomplete. The setup token is generated on startup
/// in setup mode and written to the log. It protects the setup while no sign-in is possible yet.
/// </remarks>
public sealed class SetupService : IDisposable
{
    #region Constants

    /// <summary>
    /// Number of characters of the setup token
    /// </summary>
    public const int TokenLength = 32;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Settings of the OpenID Connect provider
    /// </summary>
    private readonly IOptionsMonitor<OidcOptions> _oidcOptions;

    /// <summary>
    /// Creates the scopes providing the discovery validator
    /// </summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>
    /// Stores the settings
    /// </summary>
    private readonly SystemSettingsService _settingsService;

    /// <summary>
    /// Logger of the service
    /// </summary>
    private readonly ILogger<SetupService> _logger;

    /// <summary>
    /// Serializes the completion of the setup
    /// </summary>
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>
    /// Current setup token, or <see langword="null"/> if no setup is possible
    /// </summary>
    private volatile string? _token;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupService"/> class
    /// </summary>
    /// <param name="oidcOptions">Settings of the OpenID Connect provider</param>
    /// <param name="scopeFactory">Creates the scopes providing the discovery validator</param>
    /// <param name="settingsService">Stores the settings</param>
    /// <param name="logger">Logger of the service</param>
    public SetupService(IOptionsMonitor<OidcOptions> oidcOptions,
                        IServiceScopeFactory scopeFactory,
                        SystemSettingsService settingsService,
                        ILogger<SetupService> logger)
    {
        _oidcOptions = oidcOptions;
        _scopeFactory = scopeFactory;
        _settingsService = settingsService;
        _logger = logger;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Whether the application is in setup mode
    /// </summary>
    public bool IsSetupRequired => _oidcOptions.CurrentValue.IsConfigured() == false;

    /// <summary>
    /// Whether the setup wizard is available, which requires setup mode and a setup token
    /// </summary>
    public bool IsSetupAvailable => _token != null && IsSetupRequired;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Generates the setup token and writes it to the log if the application is in setup mode
    /// </summary>
    public void Initialize()
    {
        if (IsSetupRequired == false)
        {
            return;
        }

        var token = RandomNumberGenerator.GetHexString(TokenLength, true);

        _token = token;

        _logger.LogWarning("Tsundoku is running in setup mode. Open /setup in the browser and enter the setup token {SetupToken} to configure the sign-in.", token);
    }

    /// <summary>
    /// Checks a setup token
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <returns><see langword="true"/> if the setup is available and the token matches</returns>
    public bool IsTokenValid(string? token)
    {
        var expected = _token;

        if (expected == null || string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token.Trim()), Encoding.UTF8.GetBytes(expected));
    }

    /// <summary>
    /// Validates and stores the settings of the setup
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <param name="request">Entered settings</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="null"/> if the settings were stored; otherwise the reason of the rejection</returns>
    /// <remarks>
    /// Storing the settings reloads the configuration, which ends the setup mode and resets the OpenID Connect handler.
    /// The setup token becomes invalid. Of simultaneous requests only the first one is stored; the others are rejected
    /// with <see cref="SetupError.SetupCompleted"/>.
    /// </remarks>
    public async Task<SetupError?> CompleteAsync(string? token, SetupRequest request, CancellationToken cancellationToken)
    {
        var error = CheckToken(token);

        if (error != null)
        {
            return error;
        }

        error = SetupRequestValidator.Validate(request, _oidcOptions.CurrentValue.RequireHttpsMetadata, out var settings);

        if (settings == null)
        {
            return error;
        }

        await using (var scope = _scopeFactory.CreateAsyncScope())
        {
            error = await scope.ServiceProvider
                               .GetRequiredService<OidcDiscoveryValidator>()
                               .ValidateAsync(settings.Authority, cancellationToken);
        }

        if (error != null)
        {
            return error;
        }

        await _lock.WaitAsync(cancellationToken);

        try
        {
            error = CheckToken(token);

            if (error != null)
            {
                return error;
            }

            await _settingsService.SetAsync([
                                                new SystemSettingChange
                                                {
                                                    Key = SystemSettingKeys.GeneralPublicBaseUrl,
                                                    Value = settings.PublicBaseUrl
                                                },
                                                new SystemSettingChange
                                                {
                                                    Key = SystemSettingKeys.OidcAuthority,
                                                    Value = settings.Authority
                                                },
                                                new SystemSettingChange
                                                {
                                                    Key = SystemSettingKeys.OidcClientId,
                                                    Value = settings.ClientId
                                                },
                                                new SystemSettingChange
                                                {
                                                    Key = SystemSettingKeys.OidcClientSecret,
                                                    Value = settings.ClientSecret,
                                                    IsSecret = true
                                                }
                                            ],
                                            cancellationToken);

            _token = null;
        }
        finally
        {
            _lock.Release();
        }

        _logger.LogInformation("The setup is complete. Sign-in uses the authority {Authority}.", settings.Authority);

        return null;
    }

    /// <summary>
    /// Checks a setup token before the settings are stored
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <returns><see langword="null"/> if the token is valid; otherwise the reason of the rejection</returns>
    private SetupError? CheckToken(string? token)
    {
        if (_token == null)
        {
            return SetupError.SetupCompleted;
        }

        return IsTokenValid(token)
                   ? null
                   : SetupError.InvalidSetupToken;
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _lock.Dispose();
    }

    #endregion // IDisposable
}