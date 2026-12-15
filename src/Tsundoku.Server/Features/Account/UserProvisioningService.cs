using System.Security.Claims;

using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Server.Infrastructure.Authentication;

namespace Tsundoku.Server.Features.Account;

/// <summary>
/// Creates and updates the <see cref="AppUser"/> of a user signing in
/// </summary>
public sealed class UserProvisioningService
{
    #region Constants

    /// <summary>
    /// Maximum length of <see cref="AppUser.DisplayName"/>
    /// </summary>
    public const int MaxDisplayNameLength = 200;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="UserProvisioningService"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    public UserProvisioningService(TsundokuDbContext context)
    {
        _context = context;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates the user of a principal on the first sign-in and updates the display name on later sign-ins
    /// </summary>
    /// <param name="principal">Principal issued by the OpenID Connect provider</param>
    /// <param name="culture">Culture of the user interface used when the user is created</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The user</returns>
    public async Task<AppUser> ProvisionAsync(ClaimsPrincipal principal, string culture, CancellationToken cancellationToken = default)
    {
        var subject = principal.FindFirstValue(TsundokuClaimTypes.Subject);

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new InvalidOperationException("The principal does not contain a subject.");
        }

        var displayName = GetDisplayName(principal, subject);
        var user = await _context.AppUsers
                                 .IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])
                                 .SingleOrDefaultAsync(user => user.KeycloakSubject == subject, cancellationToken);

        if (user == null)
        {
            user = new AppUser
                   {
                       KeycloakSubject = subject,
                       DisplayName = displayName,
                       Culture = culture
                   };

            _context.AppUsers.Add(user);
        }
        else
        {
            user.DisplayName = displayName;
            user.IsDeleted = false;
        }

        if (_context.ChangeTracker.HasChanges())
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    /// <summary>
    /// Gets the display name of a principal
    /// </summary>
    /// <param name="principal">Principal issued by the OpenID Connect provider</param>
    /// <param name="subject">Subject of the principal, used when no name is issued</param>
    /// <returns>The display name</returns>
    private static string GetDisplayName(ClaimsPrincipal principal, string subject)
    {
        var name = principal.FindFirstValue(TsundokuClaimTypes.Name);

        if (string.IsNullOrWhiteSpace(name))
        {
            name = principal.FindFirstValue(TsundokuClaimTypes.PreferredUserName);
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            name = subject;
        }

        name = name.Trim();

        return name.Length > MaxDisplayNameLength
                   ? name[..MaxDisplayNameLength]
                   : name;
    }

    #endregion // Methods
}