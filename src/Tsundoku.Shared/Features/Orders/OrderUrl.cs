namespace Tsundoku.Shared.Features.Orders;

/// <summary>
/// Checks the address of an order in the shop
/// </summary>
/// <remarks>
/// The client reports an invalid address before it sends a command, so both sides use the same rule.
/// </remarks>
public static class OrderUrl
{
    #region Methods

    /// <summary>
    /// Checks an address
    /// </summary>
    /// <param name="url">Address</param>
    /// <returns><see langword="true"/> if the text is an absolute <c>http</c> or <c>https</c> address that can be stored</returns>
    /// <remarks>
    /// The address is displayed as a link, so a scheme that runs a script must never be stored. PostgreSQL cannot store the NUL character,
    /// which <see cref="Uri"/> accepts.
    /// </remarks>
    public static bool IsValid(string url)
    {
        return url.Length <= OrderLimits.UrlLength
               && url.Contains('\0') == false
               && Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    #endregion // Methods
}