using System.Security.Claims;

namespace Tsundoku.Server.Infrastructure.Authentication;

/// <summary>
/// Extension methods of <see cref="ClaimsPrincipal"/>
/// </summary>
public static class ClaimsPrincipalExtensions
{
    #region Methods

    /// <summary>
    /// Gets the identifier of the <see cref="Data.Entities.AppUser"/> of an authenticated principal
    /// </summary>
    /// <param name="principal">Principal</param>
    /// <returns>Identifier of the user, or <see langword="null"/> if the principal is not authenticated</returns>
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return Guid.TryParse(principal.FindFirstValue(TsundokuClaimTypes.UserId), out var userId)
                   ? userId
                   : null;
    }

    #endregion // Methods
}