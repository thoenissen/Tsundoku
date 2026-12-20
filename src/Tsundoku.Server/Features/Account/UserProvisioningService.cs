using System.Security.Claims;

using Microsoft.EntityFrameworkCore;

using Npgsql;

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
    /// <remarks>
    /// Two simultaneous first sign-ins of the same user both try to create it. The one that loses the race on the unique subject
    /// loads the user created by the other one instead.
    /// </remarks>
    public async Task<AppUser> ProvisionAsync(ClaimsPrincipal principal, string culture, CancellationToken cancellationToken = default)
    {
        var subject = principal.FindFirstValue(TsundokuClaimTypes.Subject);

        if (string.IsNullOrWhiteSpace(subject))
        {
            throw new InvalidOperationException("The principal does not contain a subject.");
        }

        var displayName = GetDisplayName(principal, subject);
        var user = await FindUserAsync(subject, cancellationToken);

        if (user != null)
        {
            return await UpdateUserAsync(user, displayName, cancellationToken);
        }

        user = new AppUser
               {
                   KeycloakSubject = subject,
                   DisplayName = displayName,
                   Culture = culture
               };

        _context.AppUsers.Add(user);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);

            return user;
        }
        catch (DbUpdateException exception) when (IsSubjectConflict(exception))
        {
            _context.Entry(user).State = EntityState.Detached;
        }

        user = await FindUserAsync(subject, cancellationToken) ?? throw new InvalidOperationException("The user created by a simultaneous sign-in cannot be found.");

        return await UpdateUserAsync(user, displayName, cancellationToken);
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

    /// <summary>
    /// Finds the user of a subject, including a deleted one
    /// </summary>
    /// <param name="subject">Subject issued by the OpenID Connect provider</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The user, or <see langword="null"/> if the subject has never signed in</returns>
    private Task<AppUser?> FindUserAsync(string subject, CancellationToken cancellationToken)
    {
        return _context.AppUsers
                       .IgnoreQueryFilters([TsundokuDbContext.SoftDeleteFilter])
                       .SingleOrDefaultAsync(user => user.KeycloakSubject == subject, cancellationToken);
    }

    /// <summary>
    /// Updates the display name of an existing user and restores a deleted one
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="displayName">Current display name</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The user</returns>
    private async Task<AppUser> UpdateUserAsync(AppUser user, string displayName, CancellationToken cancellationToken)
    {
        user.DisplayName = displayName;
        user.IsDeleted = false;

        if (_context.ChangeTracker.HasChanges())
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return user;
    }

    /// <summary>
    /// Checks whether saving failed because another user with the same subject was created in the meantime
    /// </summary>
    /// <param name="exception">Exception thrown while saving</param>
    /// <returns><see langword="true"/> if the unique index on the subject was violated</returns>
    private bool IsSubjectConflict(DbUpdateException exception)
    {
        if (exception.InnerException is not PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } postgresException)
        {
            return false;
        }

        var subjectIndexName = _context.Model
                                       .FindEntityType(typeof(AppUser))
                                       ?.GetIndexes()
                                       .FirstOrDefault(index => index.Properties.Count == 1 && index.Properties[0].Name == nameof(AppUser.KeycloakSubject))
                                       ?.GetDatabaseName();

        return subjectIndexName != null
               && string.Equals(postgresException.ConstraintName, subjectIndexName, StringComparison.Ordinal);
    }

    #endregion // Methods
}