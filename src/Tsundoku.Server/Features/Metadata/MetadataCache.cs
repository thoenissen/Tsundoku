using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Tsundoku.Data;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Features.Metadata;

/// <summary>
/// Cache of the metadata in the database
/// </summary>
public sealed class MetadataCache
{
    #region Fields

    /// <summary>
    /// Database context
    /// </summary>
    private readonly TsundokuDbContext _dbContext;

    /// <summary>
    /// Time provider
    /// </summary>
    private readonly TimeProvider _timeProvider;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataCache"/> class
    /// </summary>
    /// <param name="dbContext">Database context</param>
    /// <param name="timeProvider">Time provider</param>
    public MetadataCache(TsundokuDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the cached metadata of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN-13 without separators</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>The metadata, or <see langword="null"/> if there are none, they have expired, or they were stored in a format that can no longer be read</returns>
    public async Task<IsbnMetadataResponse?> FindAsync(string isbn, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var content = await _dbContext.MetadataCacheEntries
                                      .Where(entry => entry.Isbn == isbn
                                                      && entry.ExpiresAt > now)
                                      .Select(entry => entry.Content)
                                      .FirstOrDefaultAsync(cancellationToken);

        if (content == null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<IsbnMetadataResponse>(content, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Stores the metadata of an ISBN, replaces an existing entry, and deletes all expired entries
    /// </summary>
    /// <param name="metadata">Metadata</param>
    /// <param name="lifetime">Time for which the metadata are used</param>
    /// <param name="cancellationToken">Token to cancel the operation</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    /// <remarks>
    /// The entry is written with a single statement, so that two simultaneous lookups of the same ISBN do not violate the primary key.
    /// </remarks>
    public async Task StoreAsync(IsbnMetadataResponse metadata, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var expiresAt = now + lifetime;
        var content = JsonSerializer.Serialize(metadata, JsonSerializerOptions.Web);

        await _dbContext.MetadataCacheEntries
                        .Where(entry => entry.ExpiresAt <= now)
                        .ExecuteDeleteAsync(cancellationToken);

        await _dbContext.Database.ExecuteSqlAsync($"""
                                                   INSERT INTO metadata_cache_entries (isbn, content, expires_at)
                                                   VALUES ({metadata.Isbn}, {content}, {expiresAt})
                                                   ON CONFLICT (isbn) DO UPDATE SET content = excluded.content, expires_at = excluded.expires_at
                                                   """,
                                                  cancellationToken);
    }

    #endregion // Methods
}