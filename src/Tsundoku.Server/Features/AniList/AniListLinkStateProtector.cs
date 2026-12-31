using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Creates pending links and checks whether a return from AniList belongs to one
/// </summary>
/// <remarks>
/// The browser keeps the encrypted pending link in a cookie. The <c>state</c> alone would not be enough: another person could let the
/// browser of a user finish a link that person has started.
/// </remarks>
public sealed class AniListLinkStateProtector
{
    #region Constants

    /// <summary>
    /// Data Protection purpose of the pending link
    /// </summary>
    private const string ProtectorPurpose = "Tsundoku.AniListLinkState";

    /// <summary>
    /// Length of the random value in bytes
    /// </summary>
    private const int StateLength = 32;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time a user has to grant the access at AniList
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Encrypts and decrypts the pending link
    /// </summary>
    private readonly IDataProtector _protector;

    /// <summary>
    /// Provides the current time
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkStateProtector"/> class
    /// </summary>
    /// <param name="dataProtectionProvider">Provides the protector of the pending link</param>
    /// <param name="timeProvider">Provides the current time</param>
    public AniListLinkStateProtector(IDataProtectionProvider dataProtectionProvider, TimeProvider timeProvider)
    {
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Creates a pending link with a new random <c>state</c>
    /// </summary>
    /// <param name="userId">Identifier of the user who starts the link</param>
    /// <param name="redirectUrl">Redirect URL sent to AniList</param>
    /// <returns>The pending link</returns>
    public AniListPendingLink Create(Guid userId, string redirectUrl)
    {
        return new AniListPendingLink
               {
                   State = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(StateLength)),
                   UserId = userId,
                   RedirectUrl = redirectUrl,
                   ExpiresAt = _timeProvider.GetUtcNow() + Lifetime
               };
    }

    /// <summary>
    /// Encrypts a pending link
    /// </summary>
    /// <param name="link">Pending link</param>
    /// <returns>Value of the cookie</returns>
    public string Protect(AniListPendingLink link)
    {
        return _protector.Protect(JsonSerializer.Serialize(link));
    }

    /// <summary>
    /// Finds the pending link a return from AniList belongs to
    /// </summary>
    /// <param name="protectedLink">Value of the cookie, or <see langword="null"/> if the browser sent none</param>
    /// <param name="state">Value returned by AniList, or <see langword="null"/> if it is missing</param>
    /// <returns>The pending link, or <see langword="null"/> if there is none, it has expired or its <c>state</c> is another one</returns>
    public AniListPendingLink? Find(string? protectedLink, string? state)
    {
        if (string.IsNullOrEmpty(protectedLink)
            || string.IsNullOrEmpty(state)
            || Unprotect(protectedLink) is not { } link)
        {
            return null;
        }

        return link.ExpiresAt > _timeProvider.GetUtcNow()
               && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(link.State), Encoding.UTF8.GetBytes(state))
                   ? link
                   : null;
    }

    /// <summary>
    /// Decrypts a pending link
    /// </summary>
    /// <param name="protectedLink">Value of the cookie</param>
    /// <returns>The pending link, or <see langword="null"/> if the value was not created by this application</returns>
    private AniListPendingLink? Unprotect(string protectedLink)
    {
        try
        {
            return JsonSerializer.Deserialize<AniListPendingLink>(_protector.Unprotect(protectedLink));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    #endregion // Methods
}