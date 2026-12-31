namespace Tsundoku.Client.Features.Orders;

/// <summary>
/// Passes the volumes selected on another page to the page that creates an order
/// </summary>
/// <remarks>
/// The volumes are part of the state of the history entry. All volumes of a series would make an address too long for the server, and a
/// service would keep the selection after it has been used.
/// </remarks>
public static class OrderSelection
{
    #region Constants

    /// <summary>
    /// Separates the identifiers
    /// </summary>
    private const char Separator = ',';

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Creates the state of the history entry
    /// </summary>
    /// <param name="volumeIds">Identifiers of the volumes</param>
    /// <returns>The state</returns>
    public static string Create(IEnumerable<Guid> volumeIds)
    {
        return string.Join(Separator, volumeIds);
    }

    /// <summary>
    /// Reads the state of a history entry
    /// </summary>
    /// <param name="state">State, or <see langword="null"/> if the page was opened without a selection</param>
    /// <returns>The identifiers of the volumes, each of them once; parts that are no identifier are ignored</returns>
    public static IReadOnlyList<Guid> Read(string? state)
    {
        return (state ?? string.Empty).Split(Separator)
                                      .Select(part => Guid.TryParse(part, out var id) ? id : (Guid?)null)
                                      .OfType<Guid>()
                                      .Distinct()
                                      .ToList();
    }

    #endregion // Methods
}