using System.Net;
using System.Text.Json;

using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Tests.Features.Settings;

/// <summary>
/// System settings used by several tests
/// </summary>
public static class SystemSettingsTestData
{
    #region Constants

    /// <summary>
    /// Path of the system settings
    /// </summary>
    public const string Path = "/api/settings/system";

    /// <summary>
    /// Redirect URL reported by the stubbed server
    /// </summary>
    public const string RedirectUrl = "https://app.example.com/api/anilist/callback";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Creates settings returned by the server
    /// </summary>
    /// <param name="clientId">Client ID of AniList</param>
    /// <param name="hasSecrets">Whether the client secret of AniList and the API key of Google Books exist</param>
    /// <param name="timeZone">Time zone</param>
    /// <param name="overridden">Settings fixed by the server configuration</param>
    /// <returns>The settings</returns>
    public static SystemSettingsResponse CreateSettings(string? clientId = null, bool hasSecrets = false, string timeZone = "Europe/Berlin", params SystemSettingsField[] overridden)
    {
        return new SystemSettingsResponse
               {
                   AniListRedirectUrl = RedirectUrl,
                   AniListClientId = clientId,
                   HasAniListClientSecret = hasSecrets,
                   HasGoogleBooksApiKey = hasSecrets,
                   TimeZone = timeZone,
                   TimeZones = ["Asia/Tokyo", "Europe/Berlin", "UTC"],
                   OverriddenSettings = overridden
               };
    }

    /// <summary>
    /// Lets the server return settings
    /// </summary>
    /// <param name="server">Stubbed server</param>
    /// <param name="method">HTTP method</param>
    /// <param name="settings">Settings</param>
    public static void Respond(StubHttpMessageHandler server, HttpMethod method, SystemSettingsResponse settings)
    {
        server.Respond(method, Path, HttpStatusCode.OK, settings);
    }

    /// <summary>
    /// Lets the server reject edited settings
    /// </summary>
    /// <param name="server">Stubbed server</param>
    /// <param name="error">Reason of the rejection</param>
    public static void Reject(StubHttpMessageHandler server, SystemSettingsError error)
    {
        server.Respond(HttpMethod.Put,
                       Path,
                       HttpStatusCode.BadRequest,
                       new SystemSettingsErrorResponse
                       {
                           Error = error
                       });
    }

    /// <summary>
    /// Gets the edited settings of every request to save them
    /// </summary>
    /// <param name="server">Stubbed server</param>
    /// <returns>The edited settings</returns>
    public static IReadOnlyList<UpdateSystemSettingsRequest> GetSavedSettings(StubHttpMessageHandler server)
    {
        return server.Requests
                     .Where(request => request.Method == HttpMethod.Put && request.Path == Path)
                     .Select(request => JsonSerializer.Deserialize<UpdateSystemSettingsRequest>(request.Body ?? string.Empty, JsonSerializerOptions.Web))
                     .OfType<UpdateSystemSettingsRequest>()
                     .ToList();
    }

    #endregion // Methods
}