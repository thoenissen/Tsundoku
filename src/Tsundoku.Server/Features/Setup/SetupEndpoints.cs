using System.Text.Json;

using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Server.Features.Setup;

/// <summary>
/// Anonymous API of the first-run setup wizard
/// </summary>
/// <remarks>
/// The endpoints only exist in setup mode and answer 404 once the setup is complete.
/// Changing settings requires the one-time setup token in the <see cref="ApiHeaders.SetupToken"/> header.
/// </remarks>
public static class SetupEndpoints
{
    #region Constants

    /// <summary>
    /// Path of the setup API
    /// </summary>
    public const string Path = "/api/setup";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Maps the setup endpoints below <see cref="Path"/>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the setup endpoints</returns>
    public static RouteGroupBuilder MapSetupEndpoints(this RouteGroupBuilder api)
    {
        var setup = api.MapGroup("/setup")
                       .AllowAnonymous()
                       .AddEndpointFilter(RequireSetupModeAsync);

        setup.MapGet(string.Empty, GetStatus);
        setup.MapPost("/token", VerifyToken);
        setup.MapPost(string.Empty, CompleteAsync);

        return setup;
    }

    /// <summary>
    /// Answers 404 unless the setup is available
    /// </summary>
    /// <param name="context">Context of the endpoint invocation</param>
    /// <param name="next">Next filter of the endpoint</param>
    /// <returns>The result of the endpoint, or 404</returns>
    /// <remarks>
    /// The endpoints read their request body themselves, so this check runs before the body is parsed.
    /// </remarks>
    private static async ValueTask<object?> RequireSetupModeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var setupService = context.HttpContext.RequestServices.GetRequiredService<SetupService>();

        if (setupService.IsSetupAvailable == false)
        {
            return Error(SetupError.SetupCompleted);
        }

        return await next(context);
    }

    /// <summary>
    /// Gets the state of the setup
    /// </summary>
    /// <param name="request">Current request</param>
    /// <returns>The state of the setup</returns>
    private static IResult GetStatus(HttpRequest request)
    {
        var response = new SetupStatusResponse
                       {
                           SuggestedPublicBaseUrl = $"{request.Scheme}://{request.Host}{request.PathBase}"
                       };

        return Results.Ok(response);
    }

    /// <summary>
    /// Checks the setup token before the settings are entered
    /// </summary>
    /// <param name="request">Current request</param>
    /// <param name="setupService">Setup service</param>
    /// <returns>204 if the token is valid; otherwise 401</returns>
    private static IResult VerifyToken(HttpRequest request, SetupService setupService)
    {
        return setupService.IsTokenValid(request.Headers[ApiHeaders.SetupToken])
                   ? Results.NoContent()
                   : Error(SetupError.InvalidSetupToken);
    }

    /// <summary>
    /// Validates and stores the settings and ends the setup mode
    /// </summary>
    /// <param name="request">Current request carrying the entered settings</param>
    /// <param name="setupService">Setup service</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>204 if the settings were stored; 415 or 400 for a malformed body; otherwise the response of the rejection</returns>
    private static async Task<IResult> CompleteAsync(HttpRequest request, SetupService setupService, CancellationToken cancellationToken)
    {
        if (request.HasJsonContentType() == false)
        {
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        }

        SetupRequest? settings;

        try
        {
            settings = await request.ReadFromJsonAsync<SetupRequest>(cancellationToken);
        }
        catch (JsonException)
        {
            return Results.BadRequest();
        }

        if (settings == null)
        {
            return Results.BadRequest();
        }

        var error = await setupService.CompleteAsync(request.Headers[ApiHeaders.SetupToken], settings, cancellationToken);

        return error == null
                   ? Results.NoContent()
                   : Error(error.Value);
    }

    /// <summary>
    /// Creates the response of a rejected request
    /// </summary>
    /// <param name="error">Reason of the rejection</param>
    /// <returns>401 for an invalid setup token, 404 for a completed setup; otherwise 400</returns>
    private static IResult Error(SetupError error)
    {
        var response = new SetupErrorResponse
                       {
                           Error = error
                       };

        return error switch
               {
                   SetupError.InvalidSetupToken => Results.Json(response, statusCode: StatusCodes.Status401Unauthorized),
                   SetupError.SetupCompleted => Results.NotFound(response),
                   _ => Results.BadRequest(response)
               };
    }

    #endregion // Methods
}