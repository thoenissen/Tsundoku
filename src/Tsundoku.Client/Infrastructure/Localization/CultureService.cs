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
/// browser storage, which caches the culture stored for the user on the server, or from the browser language. When the culture
/// of the user differs, it is stored and the application is reloaded.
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

        var culture = SupportedCultures.Match(stored) ?? SupportedCultures.Resolve(CultureInfo.CurrentUICulture.Name);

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
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// If the browser storage is not available, the application is not reloaded, because the culture could not be applied anyway.
    /// </remarks>
    public async Task SwitchAsync(string culture)
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", StorageKey, SupportedCultures.Resolve(culture));
        }
        catch (JSException)
        {
            return;
        }

        _navigation.Refresh(true);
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