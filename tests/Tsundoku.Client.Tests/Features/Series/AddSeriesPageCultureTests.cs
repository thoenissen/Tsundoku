using System.Globalization;
using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Client.Tests.Infrastructure.Localization;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests how the page that adds a series depends on the culture of the user interface
/// </summary>
/// <remarks>
/// Selecting the culture changes the process-wide default, so these tests do not run in parallel with other tests and restore it afterwards.
/// </remarks>
[Collection(nameof(CultureCollection))]
public sealed class AddSeriesPageCultureTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The language of the user interface is preselected for the edition, while its name has to be entered
    /// </summary>
    /// <param name="culture">Culture of the user interface</param>
    /// <param name="expected">Expected language</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("de", "De")]
    [InlineData("en", "En")]
    public async Task EditionLanguageFollowsCulture(string culture, string expected)
    {
        var defaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            JSInterop.Setup<string?>("localStorage.getItem", CultureService.StorageKey).SetResult(culture);
            Server.Respond(HttpMethod.Get, "/api/anilist/search", HttpStatusCode.OK, new[] { AddSeriesTestData.CreateMedia() });

            await Services.GetRequiredService<CultureService>().InitializeAsync();

            var cut = Render<AddSeriesPage>();

            await cut.Find("#add-series-query").ChangeAsync("text");
            await cut.Find("form").SubmitAsync();
            await cut.WaitForElement(".search-results__item").ClickAsync();

            Assert.Equal(expected, cut.Find("#add-series-language").GetAttribute("value"));
            Assert.True(string.IsNullOrEmpty(cut.Find("#add-series-name").GetAttribute("value")));
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = defaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = defaultUICulture;
        }
    }

    #endregion // Methods
}