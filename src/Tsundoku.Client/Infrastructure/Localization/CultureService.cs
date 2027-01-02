using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Infrastructure.Localization;

/// <summary>
/// Selects the culture of the user interface
/// </summary>
/// <remarks>
/// The culture is chosen once on startup, because WebAssembly loads the localized resources only then. It is taken from the
/// browser storage, which caches the culture stored for the user on the server, or from the first supported language in the
/// language list of the browser, like the server does with the <c>Accept-Language</c> header. When the culture of the user
/// differs, it is stored and the application is reloaded.
/// </remarks>
public sealed class CultureService
{
    #region Constants

    /// <summary>
    /// Key of the culture in the browser storage
    /// </summary>
    public const string StorageKey = "tsundoku.culture";

    /// <summary>
    /// JavaScript function setting the language of the document
    /// </summary>
    public const string SetLanguageFunction = "tsundoku.setLanguage";

    /// <summary>
    /// JavaScript function returning the languages of the browser in the order of preference
    /// </summary>
    public const string GetBrowserLanguagesFunction = "tsundoku.getBrowserLanguages";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// JavaScript runtime of the browser
    /// </summary>
    private readonly IJSRuntime _jsRuntime;

    /// <summary>
    /// Reloads the application
    /// </summary>
    private readonly NavigationManager _navigation;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CultureService"/> class
    /// </summary>
    /// <param name="jsRuntime">JavaScript runtime of the browser</param>
    /// <param name="navigation">Reloads the application</param>
    public CultureService(IJSRuntime jsRuntime, NavigationManager navigation)
    {
        _jsRuntime = jsRuntime;
        _navigation = navigation;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Current culture of the user interface
    /// </summary>
    public string CurrentCulture { get; private set; } = SupportedCultures.Default;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Selects the culture on startup, before the application is rendered
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task InitializeAsync()
    {
        string? stored;

        try
        {
            stored = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            stored = null;
        }

        var culture = SupportedCultures.Match(stored) ?? await GetBrowserCultureAsync();

        Apply(culture);

        try
        {
            await _jsRuntime.InvokeVoidAsync(SetLanguageFunction, culture);
        }
        catch (JSException)
        {
            // The language of the document only affects assistive technologies and the browser's spell checking.
        }
    }

    /// <summary>
    /// Switches to the culture stored for the user if it differs from the current culture
    /// </summary>
    /// <param name="culture">Culture stored for the user</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task SynchronizeAsync(string culture)
    {
        var resolved = SupportedCultures.Resolve(culture);

        if (resolved != CurrentCulture)
        {
            await SwitchAsync(resolved);
        }
    }

    /// <summary>
    /// Stores a culture and reloads the application to apply it
    /// </summary>
    /// <param name="culture">New culture</param>
    /// <returns><see langword="true"/> if the application is reloaded; <see langword="false"/> if the browser storage is not available</returns>
    /// <remarks>
    /// If the browser storage is not available, the application is not reloaded, because the culture could not be applied anyway.
    /// </remarks>
    public async Task<bool> SwitchAsync(string culture)
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", StorageKey, SupportedCultures.Resolve(culture));
        }
        catch (JSException)
        {
            return false;
        }

        _navigation.Refresh(true);

        return true;
    }

    /// <summary>
    /// Removes the stored culture, so that the next start takes the one of the browser
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public async Task ForgetAsync()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", StorageKey);
        }
        catch (JSException)
        {
            // Without the browser storage no culture is stored.
        }
    }

    /// <summary>
    /// Gets the culture of the first supported language of the browser
    /// </summary>
    /// <returns>The supported culture, or <see cref="SupportedCultures.Default"/> if no language of the browser is supported</returns>
    private async Task<string> GetBrowserCultureAsync()
    {
        string[]? languages;

        try
        {
            languages = await _jsRuntime.InvokeAsync<string[]?>(GetBrowserLanguagesFunction);
        }
        catch (JSException)
        {
            languages = null;
        }

        if (languages == null
            || languages.Length == 0)
        {
            // The runtime derives the culture from the browser language as well.
            return SupportedCultures.Resolve(CultureInfo.CurrentUICulture.Name);
        }

        return SupportedCultures.MatchFirst(languages) ?? SupportedCultures.Default;
    }

    /// <summary>
    /// Applies a culture to the formatting and the localized texts
    /// </summary>
    /// <param name="culture">Supported culture</param>
    private void Apply(string culture)
    {
        var info = CultureInfo.GetCultureInfo(culture);

        CultureInfo.DefaultThreadCurrentCulture = info;
        CultureInfo.DefaultThreadCurrentUICulture = info;

        CurrentCulture = culture;
    }

    #endregion // Methods
}