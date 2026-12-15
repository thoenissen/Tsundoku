using System.Security.Claims;

using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Server.Infrastructure.Authentication;
using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Localization;

namespace Tsundoku.Server.Features.Account;

/// <summary>
/// API endpoints of the signed-in user
/// </summary>
public static class AccountApiEndpoints
{
    #region Methods

    /// <summary>
    /// Maps the account endpoints below <c>/api/account</c>
    /// </summary>
    /// <param name="api">Route group of the API</param>
    /// <returns>The route group of the account endpoints</returns>
    public static RouteGroupBuilder MapAccountApiEndpoints(this RouteGroupBuilder api)
    {
        var account = api.MapGroup("/account");

        account.MapGet("/me", GetCurrentUserAsync);
        account.MapPut("/culture", UpdateCultureAsync);

        return account;
    }

    /// <summary>
    /// Gets the signed-in user
    /// </summary>
    /// <param name="principal">Principal of the request</param>
    /// <param name="context">Database context</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The user, or 401 if the user no longer exists</returns>
    private static async Task<IResult> GetCurrentUserAsync(ClaimsPrincipal principal, TsundokuDbContext context, CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId();
        var user = userId == null
                       ? null
                       : await context.AppUsers
                                      .AsNoTracking()
                                      .Where(user => user.Id == userId)
                                      .Select(user => new CurrentUserResponse
                                                      {
                                                          Id = user.Id,
                                                          DisplayName = user.DisplayName,
                                                          Culture = user.Culture
                                                      })
                                      .SingleOrDefaultAsync(cancellationToken);

        return user == null
                   ? Results.Unauthorized()
                   : Results.Ok(user);
    }

    /// <summary>
    /// Changes the culture of the user interface of the signed-in user
    /// </summary>
    /// <param name="request">New culture</param>
    /// <param name="principal">Principal of the request</param>
    /// <param name="context">Database context</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>204 if the culture was changed, 400 if the culture is not supported, or 401 if the user no longer exists</returns>
    private static async Task<IResult> UpdateCultureAsync(UpdateCultureRequest request, ClaimsPrincipal principal, TsundokuDbContext context, CancellationToken cancellationToken)
    {
        if (SupportedCultures.IsSupported(request.Culture) == false)
        {
            return Results.BadRequest();
        }

        var userId = principal.GetUserId();
        var user = userId == null
                       ? null
                       : await context.AppUsers.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (user == null)
        {
            return Results.Unauthorized();
        }

        user.Culture = request.Culture;

        await context.SaveChangesAsync(cancellationToken);

        return Results.NoContent();
    }

    #endregion // Methods
}