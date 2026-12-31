using System.Security.Cryptography;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Data.Entities;
using Tsundoku.Data.Versioning;
using Tsundoku.Server.Features.AniList;

namespace Tsundoku.Server.Features.Progress;

/// <summary>
/// Synchronizes the reading progress of the users with their AniList lists
/// </summary>
/// <remarks>
/// Only media of the collection are stored. The access token is never logged.
/// </remarks>
public sealed class ReadingProgressSyncService
{
    #region Fields

    /// <summary>
    /// Time a manual synchronization may take, including waiting for another one
    /// </summary>
    /// <remarks>
    /// It stays below the 100 seconds a reverse proxy has to allow.
    /// </remarks>
    public static readonly TimeSpan ManualTimeout = TimeSpan.FromSeconds(90);

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _context;

    /// <summary>
    /// Client of the GraphQL API
    /// </summary>
    private readonly AniListClient _client;

    /// <summary>
    /// Lets only one synchronization run at a time
    /// </summary>
    private readonly ReadingProgressSyncGate _gate;

    /// <summary>
    /// Limits the manual synchronizations
    /// </summary>
    private readonly ReadingProgressSyncThrottle _throttle;

    /// <summary>
    /// Decrypts the access tokens
    /// </summary>
    private readonly IDataProtector _protector;

    /// <summary>
    /// Provides the current time and measures the time limit
    /// </summary>
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Logger of the service
    /// </summary>
    private readonly ILogger<ReadingProgressSyncService> _logger;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ReadingProgressSyncService"/> class
    /// </summary>
    /// <param name="context">Database context</param>
    /// <param name="client">Client of the GraphQL API</param>
    /// <param name="gate">Lets only one synchronization run at a time</param>
    /// <param name="throttle">Limits the manual synchronizations</param>
    /// <param name="dataProtectionProvider">Provides the protector of the access tokens</param>
    /// <param name="timeProvider">Provides the current time and measures the time limit</param>
    /// <param name="logger">Logger of the service</param>
    public ReadingProgressSyncService(TsundokuDbContext context,
                                      AniListClient client,
                                      ReadingProgressSyncGate gate,
                                      ReadingProgressSyncThrottle throttle,
                                      IDataProtectionProvider dataProtectionProvider,
                                      TimeProvider timeProvider,
                                      ILogger<ReadingProgressSyncService> logger)
    {
        _context = context;
        _client = client;
        _gate = gate;
        _throttle = throttle;
        _protector = dataProtectionProvider.CreateProtector(AniListLinkService.TokenProtectorPurpose);
        _timeProvider = timeProvider;
        _logger = logger;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Synchronizes the reading progress of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The result</returns>
    /// <exception cref="AniListException">AniList did not provide the list; the stored progress stays as it is</exception>
    public Task<ReadingProgressSyncResult> SyncAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _gate.RunAsync(() => SyncExclusivelyAsync(userId, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Synchronizes the reading progress of a user on request, which is limited in frequency and time
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The result</returns>
    /// <exception cref="AniListException">AniList did not provide the list in time; the stored progress stays as it is</exception>
    /// <remarks>
    /// A request without a usable link does not count for the frequency, so a user can synchronize right after linking.
    /// </remarks>
    public async Task<ReadingProgressSyncResult> SyncManuallyAsync(Guid userId, CancellationToken cancellationToken)
    {
        using (var limit = new CancellationTokenSource(ManualTimeout, _timeProvider))
        {
            using (var linked = CancellationTokenSource.CreateLinkedTokenSource(limit.Token, cancellationToken))
            {
                try
                {
                    if (await FindAccountAsync(userId, linked.Token) is { Account: null } search)
                    {
                        return CreateResult(search.Status);
                    }

                    if (_throttle.TryStart(userId) is { } delay)
                    {
                        return new ReadingProgressSyncResult
                               {
                                   Status = ReadingProgressSyncStatus.Throttled,
                                   RetryAfter = delay
                               };
                    }

                    return await SyncAsync(userId, linked.Token);
                }
                catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested == false)
                {
                    _logger.LogWarning("The reading progress of the user {UserId} was not synchronized within {Seconds} seconds.", userId, ManualTimeout.TotalSeconds);

                    throw new AniListException("The reading progress was not synchronized in time.", exception);
                }
            }
        }
    }

    /// <summary>
    /// Creates a result without a time to wait
    /// </summary>
    /// <param name="status">Outcome</param>
    /// <returns>The result</returns>
    private static ReadingProgressSyncResult CreateResult(ReadingProgressSyncStatus status)
    {
        return new ReadingProgressSyncResult
               {
                   Status = status
               };
    }

    /// <summary>
    /// Takes the values of a list entry over
    /// </summary>
    /// <param name="progress">Stored progress</param>
    /// <param name="entry">Entry of the AniList list</param>
    /// <param name="syncedAt">Current time</param>
    /// <remarks>
    /// Equal values are not written. Every synchronization would otherwise send the complete progress to all clients again.
    /// </remarks>
    private static void Update(ReadingProgress progress, AniListListEntry entry, DateTimeOffset syncedAt)
    {
        if (progress.ProgressVolumes == entry.ProgressVolumes
            && progress.ProgressChapters == entry.ProgressChapters
            && progress.ListStatus == entry.Status)
        {
            return;
        }

        progress.ProgressVolumes = entry.ProgressVolumes;
        progress.ProgressChapters = entry.ProgressChapters;
        progress.ListStatus = entry.Status;
        progress.SyncedAt = syncedAt;
    }

    /// <summary>
    /// Synchronizes the reading progress of a user while no other synchronization is running
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The result</returns>
    /// <remarks>
    /// The list is requested outside of the transaction, because the lock of the change sequence blocks every other writer.
    /// </remarks>
    private async Task<ReadingProgressSyncResult> SyncExclusivelyAsync(Guid userId, CancellationToken cancellationToken)
    {
        var (account, status) = await FindAccountAsync(userId, cancellationToken);

        if (account == null)
        {
            return CreateResult(status);
        }

        IReadOnlyList<AniListListEntry> entries;

        try
        {
            entries = await _client.GetMediaListAsync(account.AniListUserId, account.Token, cancellationToken);
        }
        catch (AniListException exception) when (exception.IsTokenInvalid)
        {
            _logger.LogWarning("The AniList link of the user {UserId} is marked as expired, because AniList did not accept the access token.", userId);

            await ExpireLinkAsync(userId, account.EncryptedToken, cancellationToken);

            return CreateResult(ReadingProgressSyncStatus.NotLinked);
        }

        return CreateResult(await _context.ExecuteWithChangeSequenceLockAsync(transactionToken => StoreAsync(userId, account.AniListUserId, entries, transactionToken), cancellationToken));
    }

    /// <summary>
    /// Finds the account linked with a user and decrypts its access token
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The account; <see langword="null"/> and the reason if the user has none or its link has expired</returns>
    /// <remarks>
    /// A token that cannot be decrypted is lost, so its link is marked as expired.
    /// </remarks>
    private async Task<(ReadingProgressSyncAccount? Account, ReadingProgressSyncStatus Status)> FindAccountAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
                                 .AsNoTracking()
                                 .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (user == null)
        {
            return (null, ReadingProgressSyncStatus.UserNotFound);
        }

        if (user is not { AniListUserId: { } aniListUserId, AniListTokenEncrypted: { } encryptedToken, AniListTokenExpiresAt: { } expiresAt }
            || expiresAt <= _timeProvider.GetUtcNow())
        {
            return (null, ReadingProgressSyncStatus.NotLinked);
        }

        try
        {
            return (new ReadingProgressSyncAccount
                    {
                        AniListUserId = aniListUserId,
                        Token = _protector.Unprotect(encryptedToken),
                        EncryptedToken = encryptedToken
                    }, ReadingProgressSyncStatus.Synchronized);
        }
        catch (CryptographicException exception)
        {
            _logger.LogWarning(exception, "The AniList link of the user {UserId} is marked as expired, because the access token cannot be decrypted.", userId);
        }

        await ExpireLinkAsync(userId, encryptedToken, cancellationToken);

        return (null, ReadingProgressSyncStatus.NotLinked);
    }

    /// <summary>
    /// Marks the link of a user as expired unless the account was linked again in the meantime
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="encryptedToken">Stored access token that cannot be used</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private Task ExpireLinkAsync(Guid userId, string encryptedToken, CancellationToken cancellationToken)
    {
        return _context.ExecuteWithChangeSequenceLockAsync(async transactionToken =>
                                                           {
                                                               var user = await _context.AppUsers.SingleOrDefaultAsync(user => user.Id == userId, transactionToken);

                                                               if (user?.AniListTokenEncrypted != encryptedToken)
                                                               {
                                                                   return false;
                                                               }

                                                               user.AniListTokenExpiresAt = _timeProvider.GetUtcNow();

                                                               await _context.SaveChangesAsync(transactionToken);

                                                               return true;
                                                           },
                                                           cancellationToken);
    }

    /// <summary>
    /// Stores the difference between the AniList list and the stored progress of a user
    /// </summary>
    /// <param name="userId">Identifier of the user</param>
    /// <param name="aniListUserId">Identifier of the account on AniList the list belongs to</param>
    /// <param name="entries">Complete list, one entry per medium</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The outcome; nothing is stored if the account was unlinked or replaced in the meantime</returns>
    private async Task<ReadingProgressSyncStatus> StoreAsync(Guid userId, int aniListUserId, IReadOnlyList<AniListListEntry> entries, CancellationToken cancellationToken)
    {
        var user = await _context.AppUsers
                                 .AsNoTracking()
                                 .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        if (user == null)
        {
            return ReadingProgressSyncStatus.UserNotFound;
        }

        if (user.AniListUserId != aniListUserId)
        {
            return ReadingProgressSyncStatus.NotLinked;
        }

        var mediaIds = await _context.Series
                                     .Select(series => series.AniListMediaId)
                                     .ToHashSetAsync(cancellationToken);
        var stored = await _context.ReadingProgress
                                   .Where(progress => progress.UserId == userId)
                                   .ToDictionaryAsync(progress => progress.AniListMediaId, cancellationToken);
        var syncedAt = _timeProvider.GetUtcNow();

        foreach (var entry in entries.Where(entry => mediaIds.Contains(entry.MediaId)))
        {
            if (stored.Remove(entry.MediaId, out var progress))
            {
                Update(progress, entry, syncedAt);
            }
            else
            {
                _context.ReadingProgress.Add(new ReadingProgress
                                             {
                                                 UserId = userId,
                                                 AniListMediaId = entry.MediaId,
                                                 ProgressVolumes = entry.ProgressVolumes,
                                                 ProgressChapters = entry.ProgressChapters,
                                                 ListStatus = entry.Status,
                                                 SyncedAt = syncedAt
                                             });
            }
        }

        // What is left is no longer on the list or belongs to a deleted series.
        _context.ReadingProgress.RemoveRange(stored.Values);

        await _context.SaveChangesAsync(cancellationToken);

        return ReadingProgressSyncStatus.Synchronized;
    }

    #endregion // Methods
}