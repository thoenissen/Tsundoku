using System.Globalization;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Infrastructure.Localization;

/// <summary>
/// Tests the selection of the culture of the user interface
/// </summary>
/// <remarks>
/// The service changes the process-wide default culture, so these tests do not run in parallel with other tests and restore the culture afterwards.
/// </remarks>
[Collection(nameof(CultureCollection))]
public sealed class CultureServiceTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The culture stored in the browser wins over the browser language
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public Task StoredCultureIsApplied()
    {
        return WithRestoredCultureAsync(async () =>
                                        {
                                            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
                                            JSInterop.Setup<string?>("localStorage.getItem", CultureService.StorageKey).SetResult("de");

                                            var service = Services.GetRequiredService<CultureService>();

                                            await service.InitializeAsync();

                                            Assert.Equal("de", service.CurrentCulture);
                                            Assert.Equal("de", CultureInfo.DefaultThreadCurrentCulture?.Name);
                                            Assert.Equal("de", CultureInfo.DefaultThreadCurrentUICulture?.Name);
                                            Assert.Equal(["de"], JSInterop.VerifyInvoke(CultureService.SetLanguageFunction).Arguments);
                                        });
    }

    /// <summary>
    /// Without a stored culture the first supported language of the browser is used, falling back to English
    /// </summary>
    /// <param name="languages">Languages of the browser, separated by commas</param>
    /// <param name="expected">Expected culture</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("fr-FR,de-DE,en", "de")]
    [InlineData("en-US,de", "en")]
    [InlineData("fr,ja", "en")]
    public Task FirstSupportedBrowserLanguageIsUsed(string languages, string expected)
    {
        return WithRestoredCultureAsync(async () =>
                                        {
                                            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-AT");
                                            JSInterop.Setup<string?>("localStorage.getItem", CultureService.StorageKey).SetResult(null);
                                            JSInterop.Setup<string[]?>(CultureService.GetBrowserLanguagesFunction).SetResult(languages.Split(','));

                                            var service = Services.GetRequiredService<CultureService>();

                                            await service.InitializeAsync();

                                            Assert.Equal(expected, service.CurrentCulture);
                                        });
    }

    /// <summary>
    /// Without a stored culture and without the languages of the browser, the culture of the runtime is used, falling back to English
    /// </summary>
    /// <param name="browserCulture">Culture of the browser</param>
    /// <param name="expected">Expected culture</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("de-AT", "de")]
    [InlineData("en-GB", "en")]
    [InlineData("fr-FR", "en")]
    public Task BrowserCultureIsUsedWithoutStoredCulture(string browserCulture, string expected)
    {
        return WithRestoredCultureAsync(async () =>
                                        {
                                            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(browserCulture);
                                            JSInterop.Setup<string?>("localStorage.getItem", CultureService.StorageKey).SetResult(null);

                                            var service = Services.GetRequiredService<CultureService>();

                                            await service.InitializeAsync();

                                            Assert.Equal(expected, service.CurrentCulture);
                                        });
    }

    /// <summary>
    /// The stored culture is removed, and a browser without storage raises no error
    /// </summary>
    /// <param name="isStorageFailing">Whether the browser refuses the access to its storage</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StoredCultureIsForgotten(bool isStorageFailing)
    {
        if (isStorageFailing)
        {
            JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetException(new JSException("The storage is not available."));
        }

        await Services.GetRequiredService<CultureService>().ForgetAsync();

        Assert.Equal([CultureService.StorageKey], JSInterop.VerifyInvoke("localStorage.removeItem").Arguments);
    }

    /// <summary>
    /// Runs a test and restores the cultures changed by it
    /// </summary>
    /// <param name="test">Test</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task WithRestoredCultureAsync(Func<Task> test)
    {
        var defaultCulture = CultureInfo.DefaultThreadCurrentCulture;
        var defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;

        try
        {
            await test();
        }
        finally
        {
            CultureInfo.DefaultThreadCurrentCulture = defaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = defaultUICulture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    #endregion // Methods
}