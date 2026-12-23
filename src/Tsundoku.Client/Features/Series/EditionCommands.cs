using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Features.Series;

/// <summary>
/// Builds the commands that change an edition and add volumes to it
/// </summary>
public static class EditionCommands
{
    #region Methods

    /// <summary>
    /// Creates the commands for an edition and its volumes starting with number 1
    /// </summary>
    /// <param name="seriesId">Identifier of the series the edition belongs to</param>
    /// <param name="input">Valid input</param>
    /// <returns>The commands in the order in which they have to be executed; the first one creates the edition</returns>
    public static IReadOnlyList<SyncCommand> Create(Guid seriesId, EditionInput input)
    {
        var edition = new CreateEditionCommand
                      {
                          EntityId = Guid.CreateVersion7(),
                          BaseVersion = 0,
                          SeriesId = seriesId,
                          Name = GetName(input),
                          Language = input.Language,
                          Publisher = GetPublisher(input),
                          IsSpecialEdition = input.IsSpecialEdition
                      };

        var numbers = Enumerable.Range(1, input.ParseVolumeCount() ?? 0)
                                .Select(number => (decimal)number);

        return [edition, .. CreateVolumes(edition.EntityId, numbers)];
    }

    /// <summary>
    /// Creates the command that replaces the values of an edition
    /// </summary>
    /// <param name="edition">Edition in the version the user has seen</param>
    /// <param name="input">Valid input</param>
    /// <returns>The command</returns>
    public static UpdateEditionCommand Update(EditionDto edition, EditionInput input)
    {
        return new UpdateEditionCommand
               {
                   EntityId = edition.Id,
                   BaseVersion = edition.Version,
                   Name = GetName(input),
                   Language = input.Language,
                   Publisher = GetPublisher(input),
                   IsSpecialEdition = input.IsSpecialEdition
               };
    }

    /// <summary>
    /// Creates the command that deletes an edition with its volumes
    /// </summary>
    /// <param name="edition">Edition in the version the user has seen</param>
    /// <returns>The command</returns>
    public static DeleteEditionCommand Delete(EditionDto edition)
    {
        return new DeleteEditionCommand
               {
                   EntityId = edition.Id,
                   BaseVersion = edition.Version
               };
    }

    /// <summary>
    /// Creates the commands that add volumes to an edition
    /// </summary>
    /// <param name="editionId">Identifier of the edition</param>
    /// <param name="numbers">Numbers of the volumes</param>
    /// <returns>One command per number</returns>
    public static IReadOnlyList<SyncCommand> CreateVolumes(Guid editionId, IEnumerable<decimal> numbers)
    {
        return numbers.Select(number => new CreateVolumeCommand
                                        {
                                            EntityId = Guid.CreateVersion7(),
                                            BaseVersion = 0,
                                            EditionId = editionId,
                                            Number = number
                                        })
                      .ToList();
    }

    /// <summary>
    /// Gets the number of the volume that follows the highest one, regardless of gaps
    /// </summary>
    /// <param name="volumes">Volumes of the edition</param>
    /// <returns>The next whole number, or 1 if there are no volumes</returns>
    public static decimal GetNextNumber(IReadOnlyList<VolumeDto> volumes)
    {
        return volumes.Count == 0
                   ? 1
                   : decimal.Floor(volumes.Max(volume => volume.Number)) + 1;
    }

    /// <summary>
    /// Gets the name to store
    /// </summary>
    /// <param name="input">Input</param>
    /// <returns>The name without surrounding whitespace</returns>
    private static string GetName(EditionInput input)
    {
        return input.Name?.Trim() ?? string.Empty;
    }

    /// <summary>
    /// Gets the publisher to store
    /// </summary>
    /// <param name="input">Input</param>
    /// <returns>The publisher without surrounding whitespace, or <see langword="null"/> if it was left blank</returns>
    private static string? GetPublisher(EditionInput input)
    {
        return string.IsNullOrWhiteSpace(input.Publisher)
                   ? null
                   : input.Publisher.Trim();
    }

    #endregion // Methods
}