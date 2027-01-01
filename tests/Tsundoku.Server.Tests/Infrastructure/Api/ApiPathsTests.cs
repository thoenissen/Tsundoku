using Microsoft.AspNetCore.Http;

using Tsundoku.Server.Infrastructure.Api;

namespace Tsundoku.Server.Tests.Infrastructure.Api;

/// <summary>
/// Tests which requests <see cref="ApiPaths"/> recognizes
/// </summary>
public sealed class ApiPathsTests
{
    #region Methods

    /// <summary>
    /// Only requests that read a cover are recognized as such, because they are exempt from the anti-CSRF header
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Path</param>
    /// <param name="expected">Expected result</param>
    [Theory]
    [InlineData("GET", "/api/covers/0193e4a0-0000-7000-8000-000000000001", true)]
    [InlineData("PUT", "/api/covers/0193e4a0-0000-7000-8000-000000000001", false)]
    [InlineData("GET", "/api/covers", false)]
    [InlineData("GET", "/api/covers/", false)]
    [InlineData("GET", "/api/coversx/1", false)]
    [InlineData("GET", "/api/anilist/covers/large/a.jpg", true)]
    [InlineData("PUT", "/api/anilist/covers/large/a.jpg", false)]
    [InlineData("GET", "/api/anilist/search", false)]
    [InlineData("GET", "/api/metadata/covers/9783551756367", true)]
    [InlineData("PUT", "/api/metadata/covers/9783551756367/0193e4a0-0000-7000-8000-000000000001", false)]
    [InlineData("GET", "/api/metadata/covers", false)]
    [InlineData("GET", "/api/metadata/isbn/9783551756367", false)]
    [InlineData("GET", "/api/account/me", false)]
    public void CoverImageRequestIsRecognized(string method, string path, bool expected)
    {
        var request = new DefaultHttpContext().Request;

        request.Method = method;
        request.Path = path;

        Assert.Equal(expected, ApiPaths.IsCoverImageRequest(request));
    }

    /// <summary>
    /// Only the return from AniList is recognized as such, because it is exempt from the anti-CSRF header
    /// </summary>
    /// <param name="method">HTTP method</param>
    /// <param name="path">Path</param>
    /// <param name="expected">Expected result</param>
    [Theory]
    [InlineData("GET", "/api/anilist/callback", true)]
    [InlineData("POST", "/api/anilist/callback", false)]
    [InlineData("DELETE", "/api/anilist/callback", false)]
    [InlineData("GET", "/api/anilist/callback/", false)]
    [InlineData("GET", "/api/anilist/callback/1", false)]
    [InlineData("GET", "/api/anilist/callbackx", false)]
    [InlineData("GET", "/api/anilist/link", false)]
    [InlineData("GET", "/api", false)]
    public void AniListCallbackRequestIsRecognized(string method, string path, bool expected)
    {
        var request = new DefaultHttpContext().Request;

        request.Method = method;
        request.Path = path;

        Assert.Equal(expected, ApiPaths.IsAniListCallbackRequest(request));
    }

    #endregion // Methods
}