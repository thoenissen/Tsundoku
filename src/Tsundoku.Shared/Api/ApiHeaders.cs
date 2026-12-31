namespace Tsundoku.Shared.Api;

/// <summary>
/// HTTP headers exchanged between the client and the server API
/// </summary>
public static class ApiHeaders
{
    #region Constants

    /// <summary>
    /// Anti-CSRF header every request to <c>/api</c> has to carry, except <c>GET</c> requests for cover images and the return from AniList
    /// </summary>
    public const string Csrf = "X-CSRF";

    /// <summary>
    /// Required value of <see cref="Csrf"/>
    /// </summary>
    public const string CsrfValue = "1";

    /// <summary>
    /// Header marking responses rejected because the first-run setup is not complete
    /// </summary>
    public const string SetupRequired = "X-Setup-Required";

    /// <summary>
    /// Header carrying the one-time setup token
    /// </summary>
    public const string SetupToken = "X-Setup-Token";

    #endregion // Constants
}