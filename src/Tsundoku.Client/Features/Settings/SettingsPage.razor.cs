using System.Reflection;

using Microsoft.AspNetCore.Components;

using Tsundoku.Client.Features.Account;
using Tsundoku.Client.Infrastructure.Localization;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Personal settings of the signed-in user
/// </summary>
public partial class SettingsPage
{
    #region Fields

    /// <summary>
    /// Culture shown as selected; it differs from the current culture while a change is in progress
    /// </summary>
    private string _selectedCulture = SupportedCultures.Default;

    /// <summary>
    /// Whether the culture is being changed
    /// </summary>
    private bool _isBusy;

    /// <summary>
    /// Whether changing the culture failed
    /// </summary>
    private bool _hasError;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Accesses the account of the signed-in user
    /// </summary>
    [Inject]
    public required AccountService AccountService { get; set; }

    /// <summary>
    /// Selects the culture of the user interface
    /// </summary>
    [Inject]
    public required CultureService CultureService { get; set; }

    /// <summary>
    /// Version of the application
    /// </summary>
    private static string Version => typeof(SettingsPage).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Stores the selected culture for the user and reloads the application to apply it
    /// </summary>
    /// <param name="args">Arguments of the change event</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ChangeCultureAsync(ChangeEventArgs args)
    {
        var culture = args.Value as string;

        if (culture == null
            || SupportedCultures.IsSupported(culture) == false
            || culture == CultureService.CurrentCulture)
        {
            _selectedCulture = CultureService.CurrentCulture;

            return;
        }

        // The selection is tracked, so resetting it after a failure changes the rendered value and updates the list.
        _selectedCulture = culture;
        _isBusy = true;
        _hasError = false;

        if (await AccountService.UpdateCultureAsync(culture)
            && await CultureService.SwitchAsync(culture))
        {
            return;
        }

        _selectedCulture = CultureService.CurrentCulture;
        _isBusy = false;
        _hasError = true;
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _selectedCulture = CultureService.CurrentCulture;
    }

    #endregion // ComponentBase
}