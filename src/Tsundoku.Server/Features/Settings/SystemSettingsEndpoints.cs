using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Features.Settings;

/// <summary>
/// API of the system settings page
/// </summary>
public static class SystemSettingsEndpoints
{
    #region Constants

    /// <summary>
    /// Path of the endpoints within the API
    /// </summary>
    private const string Path = "/settings/system";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Maps the endpoints of the system settings, which every signed-in user can use
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the API</returns>
    public static RouteGroupBuilder MapSystemSettingsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet(Path, GetSettings);
        api.MapPut(Path, UpdateAsync);

        return api;
    }

    /// <summary>
    /// Gets the settings that are currently in effect
    /// </summary>
    /// <param name="request">Current request</param>
    /// <param name="editor">Reads the settings</param>
    /// <returns>The settings without the secrets</returns>
    private static IResult GetSettings(HttpRequest request, SystemSettingsEditor editor)
    {
        return Results.Ok(editor.GetSettings(request));
    }

    /// <summary>
    /// Stores edited settings
    /// </summary>
    /// <param name="request">Current request</param>
    /// <param name="settings">Edited settings</param>
    /// <param name="editor">Stores the settings</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>200 with the settings in effect after the change; 400 with the reason if the settings are rejected</returns>
    private static async Task<IResult> UpdateAsync(HttpRequest request, UpdateSystemSettingsRequest settings, SystemSettingsEditor editor, CancellationToken cancellationToken)
    {
        var error = await editor.UpdateAsync(request, settings, cancellationToken);

        if (error == null)
        {
            return Results.Ok(editor.GetSettings(request));
        }

        return Results.BadRequest(new SystemSettingsErrorResponse
                                  {
                                      Error = error.Value
                                  });
    }

    #endregion // Methods
}