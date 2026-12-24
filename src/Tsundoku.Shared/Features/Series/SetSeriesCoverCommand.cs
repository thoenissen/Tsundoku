using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Assigns, replaces or removes the cover of a series
/// </summary>
/// <remarks>
/// The cover has a command of its own, because <see cref="UpdateSeriesCommand"/> replaces every value it carries: a sender that does not
/// know the cover would remove it.
/// </remarks>
public sealed record SetSeriesCoverCommand : SyncCommand
{
    #region Properties

    /// <summary>
    /// Identifier of a stored cover image, or <see langword="null"/> to remove the cover
    /// </summary>
    /// <remarks>
    /// The value is required, so that a command without it is malformed instead of removing the cover.
    /// </remarks>
    public required Guid? CoverImageId { get; init; }

    #endregion // Properties
}