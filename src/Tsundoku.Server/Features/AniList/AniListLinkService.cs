using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.AniList;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Links the users with their AniList accounts
/// </summary>
/// <remarks>
/// Name and avatar are the ones from the time of linking. The access token is stored encrypted, never returned and never logged.
/// </remarks>
public sealed class AniListLinkService
{
    #region Constants

    /// <summary>
    /// Data Protection purpose of the access tokens
    /// </summary>
    public const string TokenProtectorPurpose = "Tsundoku.AniListToken";

    /// <summary>
    /// Maximum length of <see cref="AppUser.AniListUserName"/>
    /// </summary>
    public const int MaxUserNameLength = 100;

    /// <summary>
    /// Start of the address of every image on AniList
    /// </summary>
    private const string ImageAddress = "https://s4.anilist.co/";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Time in which AniList has to provide the token and the account
    /// </summary>
    /// <remarks>
    /// The browser shows a blank page in the meantime. Without this limit, a rate limit of AniList could keep the request open for longer
    /// than a reverse proxy waits.
    /// </remarks>
    public static readonly TimeSpan AccountTimeout = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Time after which the account is linked without its avatar
    /// </summary>
    public static readonly TimeSpan AvatarTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Client of the authorization server
    /// </summary>
    private readonly AniListOAuthClient _oauthClient;

    /// <summary>
    /// Client of the GraphQL API
    /// </summary>
    private readonly AniListClient _client;

    /// <summary>
    /// Stores the avatars
    /// </summary>
    private readonly CoverImageService _imageService;

    /// <summary>
    /// Encrypts the access tokens
    /// </summary>
    private readonly IDataProtector _protector;

    /// <summary>
    /// Settings of the API client
    /// </summary>
    private readonly IOptionsMonitor<AniListOptions> _options;

    /// <summary>
    /// Provides the current time and measures the time limits
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger of the service
    /// </summary>
    private readonly ILogger<AniListLinkService> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkService"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="oauthClient">Client of the authorization server</param>
    /// <param name="client">Client of the GraphQL API</param>
    /// <param name="imageService">Stores the avatars</param>
    /// <param name="dataProtectionProvider">Provides the protector of the access tokens</param>
    /// <param name="options">Settings of the API client</param>
    /// <param name="timeProvider">Provides the current time and measures the time limits</param>
    /// <param name="logger">Logger of the service</param>
    public AniListLinkService(TsundokuDbContext context,
                              AniListOAuthClient oauthClient,
                              AniListClient client,
                              CoverImageService imageService,
                              IDataProtectionProvider dataProtectionProvider,
                              IOptionsMonitor<AniListOptions> options,
                              TimeProvider timeProvider,
                              ILogger<AniListLinkService> logger)
    {
        _context = context;
        _oauthClient = oauthClient;
        _client = client;
        _imageService = imageService;
        _protector = dataProtectionProvider.CreateProtector(TokenProtectorPurpose);
        _options = options;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the link of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The link, or <see langword="null"/> if the user does not exist</returns>
    public async Task<AniListLinkResponse?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
                                 .AsNoTracking()
                                 .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        return user == null
                   ? null
                   : new AniListLinkResponse
                     {
                         IsConfigured = _options.CurrentValue.IsConfigured,
                         Account = CreateAccountResponse(user)
                     };
    }

    /// <summary>
    /// Links the account that belongs to an authorization code, which replaces an existing link
    /// </summary>
    /// <param name="link">Pending link the code belongs to</param>
    /// <param name="code">Authorization code</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see cref="AniListLinkOutcome.Linked"/>, or <see cref="AniListLinkOutcome.Failed"/>, in which case an existing link stays as it is</returns>
    /// <remarks>
    /// The database is not accessed before all requests to AniList are finished, so none of them prolongs a transaction.
    /// If the user was linked with another account before, the reading progress of that account is deleted.
    /// </remarks>
    public async Task<AniListLinkOutcome> CompleteAsync(AniListPendingLink link, string code, CancellationToken cancellationToken)
    {
        try
        {
            var (token, account) = await RequestAccountAsync(link, code, cancellationToken);

            var expiresAt = _timeProvider.GetUtcNow() + token.Lifetime;
            var avatar = await AddAvatarAsync(account, cancellationToken);

            return await _context.ExecuteWithChangeSequenceLockAsync(transactionToken => SaveAccountAsync(link.UserId, account, token.Value, expiresAt, avatar, transactionToken), cancellationToken);
        }
        catch (AniListException)
        {
            // The clients have already logged the failure.
            return AniListLinkOutcome.Failed;
        }
        catch (DbUpdateConcurrencyException exception)
        {
            _logger.LogWarning(exception, "The AniList account was not linked, because the user was changed at the same time.");

            return AniListLinkOutcome.Failed;
        }
    }

    /// <summary>
    /// Removes the link of a user together with the access token, the avatar and the reading progress
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see langword="true"/> if the user has no link anymore; <see langword="false"/> if the user does not exist</returns>
    public Task<bool> UnlinkAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _context.ExecuteWithChangeSequenceLockAsync(async transactionToken =>
                                                           {
                                                               var user = await _context.AppUsers.SingleOrDefaultAsync(user => user.Id == userId, transactionToken);

                                                               if (user == null)
                                                               {
                                                                   return false;
                                                               }

                                                               await ReplaceAvatarAsync(user, null, transactionToken);
                                                               await RemoveProgressAsync(userId, transactionToken);

                                                               user.AniListUserId = null;
                                                               user.AniListUserName = null;
                                                               user.AniListTokenEncrypted = null;
                                                               user.AniListTokenExpiresAt = null;

                                                               await _context.SaveChangesAsync(transactionToken);

                                                               return true;
                                                           },
                                                           cancellationToken);
    }

    /// <summary>
    /// Creates the response for a linked account
    /// </summary>
    /// <param name="user">User</param>
    /// <returns>The account, or <see langword="null"/> if none is linked</returns>
    private static AniListLinkedAccountResponse? CreateAccountResponse(AppUser user)
    {
        return user.AniListTokenEncrypted == null
                   ? null
                   : new AniListLinkedAccountResponse
                     {
                         UserName = user.AniListUserName ?? string.Empty,
                         AvatarImageId = user.AniListAvatarImageId,
                         ExpiresAt = user.AniListTokenExpiresAt ?? DateTimeOffset.MinValue
                     };
    }

    /// <summary>
    /// Checks whether an address belongs to an image on AniList
    /// </summary>
    /// <param name="address">Address returned by AniList</param>
    /// <param name="url">URL of the image</param>
    /// <returns><see langword="true"/> if the image can be downloaded</returns>
    private static bool TryGetImageUrl(string? address, [NotNullWhen(true)] out Uri? url)
    {
        return Uri.TryCreate(address, UriKind.Absolute, out url)
               && url.AbsoluteUri.StartsWith(ImageAddress, StringComparison.Ordinal);
    }

    /// <summary>
    /// Requests the access token and the account it belongs to
    /// </summary>
    /// <param name="link">Pending link the code belongs to</param>
    /// <param name="code">Authorization code</param>
    /// <param name="cancellationToken">Token of the caller</param>
    /// <returns>The token and the account</returns>
    /// <exception cref="AniListException">AniList did not provide the token or the account in time</exception>
    private async Task<(AniListAccessToken Token, AniListAccount Account)> RequestAccountAsync(AniListPendingLink link, string code, CancellationToken cancellationToken)
    {
        using (var limit = new CancellationTokenSource(AccountTimeout, _timeProvider))
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken))
            {
                try
                {
                    var token = await _oauthClient.RedeemCodeAsync(code, link.RedirectUrl, linked.Token);
                    var account = await _client.GetViewerAsync(token.Value, linked.Token);

                    return (token, account);
                }
                catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested == false)
                {
                    _logger.LogWarning("The AniList account was not linked, because AniList did not provide it within {Seconds} seconds.", AccountTimeout.TotalSeconds);

                    throw new AniListException("AniList did not provide the account in time.", exception);
                }
            }
        }
    }

    /// <summary>
    /// Downloads the avatar of an account and adds it to the context without saving it
    /// </summary>
    /// <param name="account">Account</param>
    /// <param name="cancellationToken">Token of the caller</param>
    /// <returns>The added image, or <see langword="null"/> if the account has no usable avatar or it was not provided in time</returns>
    private async Task<CoverImage?> AddAvatarAsync(AniListAccount account, CancellationToken cancellationToken)
    {
        if (TryGetImageUrl(account.AvatarUrl, out var url) == false)
        {
            return null;
        }

        using (var limit = new CancellationTokenSource(AvatarTimeout, _timeProvider))
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken))
            {
                try
                {
                    return await _imageService.AddFromUrlAsync(url, linked.Token);
                }
                catch (CoverImageException)
                {
                    // The downloader has already logged the failure.
                    return null;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested == false)
                {
                    _logger.LogWarning("The AniList account is linked without its avatar, because it was not provided within {Seconds} seconds.", AvatarTimeout.TotalSeconds);

                    return null;
                }
            }
        }
    }

    /// <summary>
    /// Stores an account for a user, which replaces an existing one
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="account">Account</param>
    /// <param name="token">Access token of the account</param>
    /// <param name="expiresAt">Time at which the access token expires</param>
    /// <param name="avatar">Avatar of the account, or <see langword="null"/> if there is none</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns><see cref="AniListLinkOutcome.Linked"/>, or <see cref="AniListLinkOutcome.Failed"/> if the user does not exist</returns>
    private async Task<AniListLinkOutcome> SaveAccountAsync(Guid userId, AniListAccount account, string token, DateTimeOffset expiresAt, CoverImage? avatar, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (user == null)
        {
            return AniListLinkOutcome.Failed;
        }

        if (avatar != null)
        {
            // Every attempt of the transaction starts without tracked entities, so the downloaded avatar has to be added again.
            _context.CoverImages.Add(avatar);
        }

        await ReplaceAvatarAsync(user, avatar, cancellationToken);

        if (user.AniListUserId != account.Id)
        {
            await RemoveProgressAsync(userId, cancellationToken);
        }

        user.AniListUserId = account.Id;
        user.AniListUserName = account.Name.Length > MaxUserNameLength
                                   ? account.Name[..MaxUserNameLength]
                                   : account.Name;
        user.AniListTokenEncrypted = _protector.Protect(token);
        user.AniListTokenExpiresAt = expiresAt;

        await _context.SaveChangesAsync(cancellationToken);

        return AniListLinkOutcome.Linked;
    }

    /// <summary>
    /// Marks the reading progress of a user as deleted
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task RemoveProgressAsync(Guid userId, CancellationToken cancellationToken)
    {
        var progress = await _context.ReadingProgress
                                     .Where(progress => progress.UserId == userId)
                                     .ToListAsync(cancellationToken);

        _context.ReadingProgress.RemoveRange(progress);
    }

    /// <summary>
    /// Assigns another avatar to a user and marks the previous one as deleted
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="avatar">New avatar, or <see langword="null"/> if there is none</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task ReplaceAvatarAsync(AppUser user, CoverImage? avatar, CancellationToken cancellationToken)
    {
        var previous = user.AniListAvatarImageId is { } id
                           ? await _context.CoverImages.SingleOrDefaultAsync(image => image.Id == id, cancellationToken)
                           : null;

        user.AniListAvatarImageId = avatar?.Id;

        if (previous != null)
        {
            _context.CoverImages.Remove(previous);
        }
    }

    #endregion // Methods
}