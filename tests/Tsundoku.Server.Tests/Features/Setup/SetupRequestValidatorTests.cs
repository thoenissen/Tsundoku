using Tsundoku.Server.Features.Setup;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Tests.Features.Setup;

/// <summary>
/// Tests the validation of the settings entered in the setup wizard
/// </summary>
public sealed class SetupRequestValidatorTests
{
    #region Methods

    /// <summary>
    /// Valid settings are trimmed and the URLs lose their trailing slash
    /// </summary>
    [Fact]
    public void ValidSettingsAreNormalized()
    {
        var request = new SetupRequest
                      {
                          PublicBaseUrl = " https://app.example.com/ ",
                          Authority = "https://auth.example.com/realms/tsundoku/",
                          ClientId = " tsundoku-web ",
                          ClientSecret = " secret "
                      };

        var error = SetupRequestValidator.Validate(request, true, out var settings);

        Assert.Null(error);
        Assert.NotNull(settings);
        Assert.Equal("https://app.example.com", settings.PublicBaseUrl);
        Assert.Equal("https://auth.example.com/realms/tsundoku", settings.Authority);
        Assert.Equal("tsundoku-web", settings.ClientId);
        Assert.Equal("secret", settings.ClientSecret);
    }

    /// <summary>
    /// Invalid public base URLs are rejected
    /// </summary>
    /// <param name="publicBaseUrl">Entered public base URL</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("app.example.com")]
    [InlineData("ftp://app.example.com")]
    [InlineData("https://app.example.com/?query=1")]
    [InlineData("https://app.example.com/#fragment")]
    [InlineData("https://app.example.com/tsundoku")]
    [InlineData("https://user:password@app.example.com")]
    [InlineData("http://app.example.com")]
    public void InvalidPublicBaseUrlIsRejected(string? publicBaseUrl)
    {
        var request = CreateRequest();

        request.PublicBaseUrl = publicBaseUrl;

        Assert.Equal(SetupError.InvalidPublicBaseUrl, SetupRequestValidator.Validate(request, true, out _));
    }

    /// <summary>
    /// The public base URL keeps a port and loses the trailing slash
    /// </summary>
    [Fact]
    public void PublicBaseUrlWithPortIsAccepted()
    {
        var request = CreateRequest();

        request.PublicBaseUrl = "https://app.example.com:8443/";

        Assert.Null(SetupRequestValidator.Validate(request, true, out var settings));
        Assert.Equal("https://app.example.com:8443", settings?.PublicBaseUrl);
    }

    /// <summary>
    /// A public base URL without TLS is only accepted when HTTPS is not required, for example for development
    /// </summary>
    [Fact]
    public void HttpPublicBaseUrlIsAcceptedWhenHttpsIsNotRequired()
    {
        var request = CreateRequest();

        request.PublicBaseUrl = "http://localhost:8080";

        Assert.Equal(SetupError.InvalidPublicBaseUrl, SetupRequestValidator.Validate(request, true, out _));
        Assert.Null(SetupRequestValidator.Validate(request, false, out _));
    }

    /// <summary>
    /// Invalid authorities are rejected
    /// </summary>
    /// <param name="authority">Entered authority</param>
    [Theory]
    [InlineData(null)]
    [InlineData("auth.example.com")]
    [InlineData("http://auth.example.com/realms/tsundoku")]
    [InlineData("https://auth.example.com/realms/tsundoku#fragment")]
    public void InvalidAuthorityIsRejected(string? authority)
    {
        var request = CreateRequest();

        request.Authority = authority;

        Assert.Equal(SetupError.InvalidAuthority, SetupRequestValidator.Validate(request, true, out _));
    }

    /// <summary>
    /// An authority without TLS is accepted when HTTPS is not required
    /// </summary>
    [Fact]
    public void HttpAuthorityIsAcceptedWhenHttpsIsNotRequired()
    {
        var request = CreateRequest();

        request.Authority = "http://localhost:8081/realms/tsundoku";

        Assert.Null(SetupRequestValidator.Validate(request, false, out _));
    }

    /// <summary>
    /// A missing client ID or client secret is rejected
    /// </summary>
    [Fact]
    public void MissingClientCredentialsAreRejected()
    {
        var withoutClientId = CreateRequest();
        var withoutClientSecret = CreateRequest();

        withoutClientId.ClientId = " ";
        withoutClientSecret.ClientSecret = null;

        Assert.Equal(SetupError.MissingClientId, SetupRequestValidator.Validate(withoutClientId, true, out _));
        Assert.Equal(SetupError.MissingClientSecret, SetupRequestValidator.Validate(withoutClientSecret, true, out _));
    }

    /// <summary>
    /// Creates valid settings
    /// </summary>
    /// <returns>The settings</returns>
    private static SetupRequest CreateRequest()
    {
        return new SetupRequest
               {
                   PublicBaseUrl = "https://app.example.com",
                   Authority = "https://auth.example.com/realms/tsundoku",
                   ClientId = "tsundoku-web",
                   ClientSecret = "secret"
               };
    }

    #endregion // Methods
}