namespace Tsundoku.Server.Features.Account;

/// <summary>
/// Validates URLs the user is redirected to after signing in
/// </summary>
public static class LocalReturnUrl
{
    #region Constants

    /// <summary>
    /// URL used when no valid return URL is given
    /// </summary>
    public const string Default = "/";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Gets a return URL if it is a local path, so the sign-in cannot be abused as an open redirect
    /// </summary>
    /// <param name="returnUrl">Requested return URL</param>
    /// <returns>The return URL if it is local; otherwise <see cref="Default"/></returns>
    public static string Normalize(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl)
            || returnUrl[0] != '/'
            || returnUrl.StartsWith("//", StringComparison.Ordinal)
            || returnUrl.StartsWith("/\\", StringComparison.Ordinal)
            || returnUrl.Any(char.IsControl))
        {
            return Default;
        }

        return returnUrl;
    }

    #endregion // Methods
}