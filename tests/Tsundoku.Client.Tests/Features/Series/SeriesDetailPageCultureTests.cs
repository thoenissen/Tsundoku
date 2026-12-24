using System.Globalization;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Client.Tests.Infrastructure.Localization;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests how the page of a series depends on the culture of the user interface
/// </summary>
/// <remarks>
/// Selecting the culture changes the process-wide default, so these tests do not run in parallel with other tests and restore it afterwards.
/// </remarks>
[Collection(nameof(CultureCollection))]
public sealed class SeriesDetailPageCultureTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The language of the user interface is preselected for a new edition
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

            var series = SyncTestData.CreateSeries();

            new CollectionServerStub(Server).Store(series);

            await Services.GetRequiredService<CultureService>().InitializeAsync();

            await Services.GetRequiredService<SyncService>().PullAsync();

            var cut = Render<SeriesDetailPage>(parameters => parameters.Add(page => page.Id, series.Id));

            await cut.Find("#series-detail-add-edition").ClickAsync();

            Assert.Equal(expected, cut.Find("#edition-form-language").GetAttribute("value"));
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = defaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = defaultUICulture;
        }
    }

    #endregion // Methods
}