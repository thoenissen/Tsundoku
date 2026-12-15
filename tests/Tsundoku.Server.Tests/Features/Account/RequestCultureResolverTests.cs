using Microsoft.AspNetCore.Http;

using Tsundoku.Server.Features.Account;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Server.Tests.Features.Account;

/// <summary>
/// Tests the culture taken from the <c>Accept-Language</c> header of the browser
/// </summary>
public sealed class RequestCultureResolverTests
{
    #region Methods

    /// <summary>
    /// The supported language with the highest quality wins
    /// </summary>
    /// <param name="acceptLanguage">Value of the header</param>
    /// <param name="expected">Expected culture</param>
    [Theory]
    [InlineData("de-DE,de;q=0.9,en;q=0.8", SupportedCultures.German)]
    [InlineData("en-US,en;q=0.9,de;q=0.8", SupportedCultures.English)]
    [InlineData("fr-FR,fr;q=0.9,de;q=0.8,en;q=0.5", SupportedCultures.German)]
    [InlineData("en;q=0.2,de-AT;q=0.7", SupportedCultures.German)]
    [InlineData("de;q=0,en;q=0.1", SupportedCultures.English)]
    public void PreferredSupportedLanguageWins(string acceptLanguage, string expected)
    {
        Assert.Equal(expected, RequestCultureResolver.Resolve(CreateRequest(acceptLanguage)));
    }

    /// <summary>
    /// Without a supported language the default culture is used
    /// </summary>
    /// <param name="acceptLanguage">Value of the header</param>
    [Theory]
    [InlineData(null)]
    [InlineData("fr-FR,ja;q=0.5")]
    public void DefaultCultureIsUsedWithoutSupportedLanguage(string? acceptLanguage)
    {
        Assert.Equal(SupportedCultures.Default, RequestCultureResolver.Resolve(CreateRequest(acceptLanguage)));
    }

    /// <summary>
    /// Creates a request with an <c>Accept-Language</c> header
    /// </summary>
    /// <param name="acceptLanguage">Value of the header, or <see langword="null"/> to omit it</param>
    /// <returns>The request</returns>
    private static HttpRequest CreateRequest(string? acceptLanguage)
    {
        var context = new DefaultHttpContext();

        if (acceptLanguage != null)
        {
            context.Request.Headers.AcceptLanguage = acceptLanguage;
        }

        return context.Request;
    }

    #endregion // Methods
}