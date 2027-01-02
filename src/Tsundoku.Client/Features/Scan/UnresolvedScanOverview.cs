using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Scan;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Merges the unresolved scans of the collection with the ones of the <see cref="UnresolvedScanTracker"/> into one entry per ISBN
/// </summary>
/// <remarks>
/// An assignment decides about the state, because it covers all scans of the ISBN. The collection also shows scans that are not sent yet.
/// </remarks>
public static class UnresolvedScanOverview
{
    #region Methods

    /// <summary>
    /// Gets the entries of all ISBNs that still have to be assigned or dismissed
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="tracker">Tracker holding what the collection does not show</param>
    /// <returns>The entries, starting with the one scanned last</returns>
    public static IReadOnlyList<UnresolvedScanOverviewEntry> Create(CollectionStore store, UnresolvedScanTracker tracker)
    {
        var scans = store.GetUnresolvedScans().ToLookup(scan => scan.Isbn, StringComparer.Ordinal);

        return scans.Select(group => group.Key)
                    .Union(tracker.Entries.Select(entry => entry.Isbn), StringComparer.Ordinal)
                    .Select(isbn => CreateEntry(store, isbn, scans[isbn], tracker.Find(isbn)))
                    .OfType<UnresolvedScanOverviewEntry>()
                    .OrderByDescending(entry => entry.ScannedAt)
                    .ThenBy(entry => entry.Isbn, StringComparer.Ordinal)
                    .ToList();
    }

    /// <summary>
    /// Finds the entry of an ISBN
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="tracker">Tracker holding what the collection does not show</param>
    /// <param name="isbn">ISBN</param>
    /// <returns>The entry, or <see langword="null"/> if there is nothing left to do for the ISBN</returns>
    public static UnresolvedScanOverviewEntry? Find(CollectionStore store, UnresolvedScanTracker tracker, string isbn)
    {
        return CreateEntry(store, isbn, store.GetUnresolvedScans().Where(scan => scan.Isbn == isbn), tracker.Find(isbn));
    }

    /// <summary>
    /// Creates the entry of an ISBN
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="isbn">ISBN</param>
    /// <param name="scans">Open scans of the ISBN in the collection</param>
    /// <param name="entry">What the collection does not show about the ISBN, or <see langword="null"/> if there is nothing</param>
    /// <returns>The entry, or <see langword="null"/> if there is neither an open scan nor an unanswered assignment</returns>
    private static UnresolvedScanOverviewEntry? CreateEntry(CollectionStore store, string isbn, IEnumerable<UnresolvedScanDto> scans, UnresolvedScanTrackerEntry? entry)
    {
        var openScans = scans.ToList();
        var scannedAt = openScans.Select(scan => (DateTimeOffset?)scan.ScannedAt)
                                 .Append(entry?.RejectedCommand?.ScannedAt)
                                 .Append(entry?.Assignment?.ScannedAt)
                                 .Max();

        return scannedAt == null
                   ? null
                   : new UnresolvedScanOverviewEntry
                     {
                         Isbn = isbn,
                         ScannedAt = scannedAt.Value,
                         State = GetState(store, openScans, entry),
                         Problem = entry?.Problem ?? UnresolvedScanProblem.None
                     };
    }

    /// <summary>
    /// Gets the state of an open scan
    /// </summary>
    /// <param name="store">Store holding the collection</param>
    /// <param name="scans">Open scans of the ISBN in the collection</param>
    /// <param name="entry">What the collection does not show about the ISBN, or <see langword="null"/> if there is nothing</param>
    /// <returns>The state</returns>
    private static UnresolvedScanState GetState(CollectionStore store, List<UnresolvedScanDto> scans, UnresolvedScanTrackerEntry? entry)
    {
        if (entry?.Assignment is { } assignment)
        {
            return assignment.IsWaiting
                       ? UnresolvedScanState.AssignmentWaiting
                       : UnresolvedScanState.Assigning;
        }

        if (entry?.RejectedCommand != null)
        {
            return UnresolvedScanState.NotStored;
        }

        if (scans.Exists(scan => store.IsWaiting(scan.Id)))
        {
            return UnresolvedScanState.NotSent;
        }

        return scans.Exists(scan => store.IsSending(scan.Id))
                   ? UnresolvedScanState.Sending
                   : UnresolvedScanState.Stored;
    }

    #endregion // Methods
}