using Tsundoku.Shared.Localization;

namespace Tsundoku.Server.Features.Account;

/// <summary>
/// Determines the preferred supported culture of a browser request
/// </summary>
public static class RequestCultureResolver
{
    #region Methods

    /// <summary>
    /// Gets the supported culture with the highest quality in the <c>Accept-Language</c> header of a request
    /// </summary>
    /// <param name="request">Request</param>
    /// <returns>The preferred supported culture, or <see cref="SupportedCultures.Default"/> if the header contains none</returns>
    public static string Resolve(HttpRequest request)
    {
        var languages = request.GetTypedHeaders()
                               .AcceptLanguage
                               .Where(language => (language.Quality ?? 1) > 0)
                               .OrderByDescending(language => language.Quality ?? 1);

        foreach (var language in languages)
        {
            var culture = SupportedCultures.Match(language.Value.Value);

            if (culture != null)
            {
                return culture;
            }
        }

        return SupportedCultures.Default;
    }

    #endregion // Methods
}