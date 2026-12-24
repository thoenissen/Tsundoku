namespace Tsundoku.Shared.Features.Series;

/// <summary>
/// Replaces all editable values of a series except its cover
/// </summary>
public sealed record UpdateSeriesCommand : SeriesDataCommand;