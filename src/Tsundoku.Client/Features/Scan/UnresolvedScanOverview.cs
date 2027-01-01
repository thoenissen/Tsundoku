using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Scan;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Merges the unresolved scans of the collection with the ones of the <see cref="UnresolvedScanQueue"/> into one entry per ISBN
/// </summary>
/// <remarks>
/// Where both know an ISBN, the queue decides about the state, because the collection already shows a command that is still being sent.
/// </remarks>
public static class UnresolvedScanOverview
{
    #region Methods

    /// <summary>
    /// Gets the entries of all ISBNs that still have to be assigned or dismissed
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="queue">Queue holding the local state</param>
    /// <returns>The entries, starting with the one scanned last</returns>
    public static IReadOnlyList<UnresolvedScanOverviewEntry> Create(CollectionStore store, UnresolvedScanQueue queue)
    {
        var scans = store.GetUnresolvedScans().ToLookup(scan => scan.Isbn, StringComparer.Ordinal);

        return scans.Select(group => group.Key)
                    .Union(queue.Entries.Select(entry => entry.Isbn), StringComparer.Ordinal)
                    .Select(isbn => CreateEntry(isbn, scans[isbn], queue.Find(isbn)))
                    .OfType<UnresolvedScanOverviewEntry>()
                    .OrderByDescending(entry => entry.ScannedAt)
                    .ThenBy(entry => entry.Isbn, StringComparer.Ordinal)
                    .ToList();
    }

    /// <summary>
    /// Finds the entry of an ISBN
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="queue">Queue holding the local state</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry, or <see langword="null"/> if there is nothing left to do for the ISBN</returns>
    public static UnresolvedScanOverviewEntry? Find(CollectionStore store, UnresolvedScanQueue queue, string isbn)
    {
        return CreateEntry(isbn, store.GetUnresolvedScans().Where(scan => scan.Isbn == isbn), queue.Find(isbn));
    }

    /// <summary>
    /// Creates the entry of an ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    /// <param name="scans">Open scans of the ISBN in the collection</param>
    /// <param name="queued">Local state of the ISBN, or <see langword="null"/> if there is none</param>
    /// <returns>The entry, or <see langword="null"/> if there is neither an open scan nor an unanswered assignment</returns>
    private static UnresolvedScanOverviewEntry? CreateEntry(string isbn, IEnumerable<UnresolvedScanDto> scans, UnresolvedScanQueueEntry? queued)
    {
        var scannedAt = scans.Select(scan => (DateTimeOffset?)scan.ScannedAt)
                             .Append(queued?.Command?.ScannedAt)
                             .Append(queued?.Assignment?.ScannedAt)
                             .Max();

        return scannedAt == null
                   ? null
                   : new UnresolvedScanOverviewEntry
                     {
                         Isbn = isbn,
                         ScannedAt = scannedAt.Value,
                         State = GetState(queued),
                         Problem = queued?.Problem ?? UnresolvedScanProblem.None
                     };
    }

    /// <summary>
    /// Gets the state of an open scan
    /// </summary>
    /// <param name="queued">Local state of the ISBN, or <see langword="null"/> if there is none</param>
    /// <returns>The state</returns>
    private static UnresolvedScanState GetState(UnresolvedScanQueueEntry? queued)
    {
        return queued switch
               {
                   { Assignment.IsRunning: true } => UnresolvedScanState.Assigning,
                   { Assignment: not null } => UnresolvedScanState.Unconfirmed,
                   { Command: null } or null => UnresolvedScanState.Stored,
                   { IsSending: true } => UnresolvedScanState.Sending,
                   { IsRejected: true } => UnresolvedScanState.NotStored,
                   _ => UnresolvedScanState.NotSent
               };
    }

    #endregion // Methods
}