using Tsundoku.Server.Features.Account;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Tests the validation of return URLs after the sign-in
/// </summary>
public sealed class LocalReturnUrlTests
{
    #region Methods

    /// <summary>
    /// Local paths are kept
    /// </summary>
    /// <param name="returnUrl">Requested return URL</param>
    [Theory]
    [InlineData("/")]
    [InlineData("/series")]
    [InlineData("/series/new?type=manga")]
    public void LocalPathIsKept(string returnUrl)
    {
        Assert.Equal(returnUrl, LocalReturnUrl.Normalize(returnUrl));
    }

    /// <summary>
    /// Missing and external URLs are replaced by the root path, so the sign-in cannot be used as an open redirect
    /// </summary>
    /// <param name="returnUrl">Requested return URL</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("series")]
    [InlineData("https://evil.example.com")]
    [InlineData("//evil.example.com")]
    [InlineData("/\\evil.example.com")]
    [InlineData("/\r\nLocation: https://evil.example.com")]
    public void ExternalUrlIsReplaced(string? returnUrl)
    {
        Assert.Equal(LocalReturnUrl.Default, LocalReturnUrl.Normalize(returnUrl));
    }

    #endregion // Methods
}