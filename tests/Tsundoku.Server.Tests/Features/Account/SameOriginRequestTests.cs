using Microsoft.AspNetCore.Http;

using Tsundoku.Server.Features.Account;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Tests the detection of requests sent by another origin
/// </summary>
public sealed class SameOriginRequestTests
{
    #region Methods

    /// <summary>
    /// Requests without fetch metadata and origin, or with matching values, are accepted
    /// </summary>
    /// <param name="fetchSite">Value of the <c>Sec-Fetch-Site</c> header, or <see langword="null"/> to omit it</param>
    /// <param name="origin">Value of the <c>Origin</c> header, or <see langword="null"/> to omit it</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData("same-origin", null)]
    [InlineData(null, "https://app.example.com")]
    [InlineData("same-origin", "https://app.example.com")]
    [InlineData("same-origin", "https://APP.example.com:443")]
    public void SameOriginIsAccepted(string? fetchSite, string? origin)
    {
        Assert.True(SameOriginRequest.IsSameOrigin(CreateRequest(fetchSite, origin)));
    }

    /// <summary>
    /// Requests the browser reports as sent by another site, subdomain, scheme or port are rejected
    /// </summary>
    /// <param name="fetchSite">Value of the <c>Sec-Fetch-Site</c> header, or <see langword="null"/> to omit it</param>
    /// <param name="origin">Value of the <c>Origin</c> header, or <see langword="null"/> to omit it</param>
    [Theory]
    [InlineData("same-site", null)]
    [InlineData("cross-site", null)]
    [InlineData("none", null)]
    [InlineData(null, "https://auth.example.com")]
    [InlineData(null, "http://app.example.com")]
    [InlineData(null, "https://app.example.com:8443")]
    [InlineData(null, "null")]
    [InlineData("same-origin", "https://auth.example.com")]
    public void OtherOriginIsRejected(string? fetchSite, string? origin)
    {
        Assert.False(SameOriginRequest.IsSameOrigin(CreateRequest(fetchSite, origin)));
    }

    /// <summary>
    /// Creates a request to <c>https://app.example.com</c>
    /// </summary>
    /// <param name="fetchSite">Value of the <c>Sec-Fetch-Site</c> header, or <see langword="null"/> to omit it</param>
    /// <param name="origin">Value of the <c>Origin</c> header, or <see langword="null"/> to omit it</param>
    /// <returns>The request</returns>
    private static HttpRequest CreateRequest(string? fetchSite, string? origin)
    {
        var context = new DefaultHttpContext();

        context.Request.Scheme = "https";
        context.Request.Host = new HostString("app.example.com");

        if (fetchSite != null)
        {
            context.Request.Headers[SameOriginRequest.FetchSiteHeader] = fetchSite;
        }

        if (origin != null)
        {
            context.Request.Headers.Origin = origin;
        }

        return context.Request;
    }

    #endregion // Methods
}