using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Validates and normalizes the settings entered in the setup wizard
/// </summary>
public static class SetupRequestValidator
{
    #region Methods

    /// <summary>
    /// Validates the settings of a setup request
    /// </summary>
    /// <param name="request">Setup request</param>
    /// <param name="requireHttps">Whether the public base URL and the authority have to use HTTPS</param>
    /// <param name="settings">Normalized settings if the request is valid; otherwise <see langword="null"/></param>
    /// <returns><see langword="null"/> if the request is valid; otherwise the first error found</returns>
    public static SetupError? Validate(SetupRequest request, bool requireHttps, out SetupSettings? settings)
    {
        settings = null;

        if (TryNormalizeUrl(request.PublicBaseUrl, requireHttps, false, out var publicBaseUrl) == false)
        {
            return SetupError.InvalidPublicBaseUrl;
        }

        if (TryNormalizeUrl(request.Authority, requireHttps, true, out var authority) == false)
        {
            return SetupError.InvalidAuthority;
        }

        var clientId = request.ClientId?.Trim();

        if (string.IsNullOrEmpty(clientId))
        {
            return SetupError.MissingClientId;
        }

        var clientSecret = request.ClientSecret?.Trim();

        if (string.IsNullOrEmpty(clientSecret))
        {
            return SetupError.MissingClientSecret;
        }

        settings = new SetupSettings
                   {
                       PublicBaseUrl = publicBaseUrl,
                       Authority = authority,
                       ClientId = clientId,
                       ClientSecret = clientSecret
                   };

        return null;
    }

    /// <summary>
    /// Validates an absolute HTTP or HTTPS URL without user information, query and fragment and removes the trailing slash
    /// </summary>
    /// <param name="value">Entered URL</param>
    /// <param name="requireHttps">Whether the URL has to use HTTPS</param>
    /// <param name="allowPath">Whether the URL may contain a path</param>
    /// <param name="url">Normalized URL</param>
    /// <returns><see langword="true"/> if the URL is valid</returns>
    private static bool TryNormalizeUrl(string? value, bool requireHttps, bool allowPath, out string url)
    {
        url = string.Empty;

        if (Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) == false
            || string.IsNullOrEmpty(uri.Host)
            || string.IsNullOrEmpty(uri.UserInfo) == false
            || string.IsNullOrEmpty(uri.Query) == false
            || string.IsNullOrEmpty(uri.Fragment) == false
            || (allowPath == false && uri.AbsolutePath != "/"))
        {
            return false;
        }

        var isHttps = uri.Scheme == Uri.UriSchemeHttps;

        if (isHttps == false && (requireHttps || uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        url = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');

        return true;
    }

    #endregion // Methods
}