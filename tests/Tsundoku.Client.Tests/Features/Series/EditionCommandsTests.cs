using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the commands that change an edition
/// </summary>
public sealed class EditionCommandsTests
{
    #region Methods

    /// <summary>
    /// Creating an edition takes over every value and adds the volumes to it
    /// </summary>
    [Fact]
    public void CreateTakesOverEveryValue()
    {
        var seriesId = Guid.CreateVersion7();
        var input = CreateInput(" Publisher  ");

        input.VolumeCount = "2";

        var commands = EditionCommands.Create(seriesId, input);
        var edition = Assert.IsType<CreateEditionCommand>(commands[0]);

        Assert.Equal(new CreateEditionCommand
                     {
                         CommandId = edition.CommandId,
                         EntityId = edition.EntityId,
                         BaseVersion = 0,
                         SeriesId = seriesId,
                         Name = "Edition",
                         Language = EditionLanguage.En,
                         Publisher = "Publisher",
                         IsSpecialEdition = true
                     },
                     edition);
        Assert.Equal([(edition.EntityId, 1m), (edition.EntityId, 2m)],
                     commands.Skip(1)
                             .Cast<CreateVolumeCommand>()
                             .Select(command => (command.EditionId, command.Number)));
        Assert.All(commands, command => Assert.Null(SyncCommandValidator.Validate(command)));
    }

    /// <summary>
    /// Updating an edition replaces every value and is based on the version of the edition
    /// </summary>
    /// <param name="publisher">Entered publisher</param>
    /// <param name="expected">Expected publisher</param>
    [Theory]
    [InlineData(" Publisher  ", "Publisher")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void UpdateTakesOverEveryValue(string? publisher, string? expected)
    {
        var edition = CreateEdition();
        var command = EditionCommands.Update(edition, CreateInput(publisher));

        Assert.Equal(new UpdateEditionCommand
                     {
                         CommandId = command.CommandId,
                         EntityId = edition.Id,
                         BaseVersion = 4,
                         Name = "Edition",
                         Language = EditionLanguage.En,
                         Publisher = expected,
                         IsSpecialEdition = true
                     },
                     command);
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// Deleting an edition is based on the version of the edition
    /// </summary>
    [Fact]
    public void DeleteRefersToEdition()
    {
        var edition = CreateEdition();
        var command = EditionCommands.Delete(edition);

        Assert.Equal((edition.Id, 4L), (command.EntityId, command.BaseVersion));
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// The input created from an edition has all its values, so saving it unchanged keeps them
    /// </summary>
    [Fact]
    public void InputFromEditionKeepsEveryValue()
    {
        var edition = CreateEdition();
        var input = EditionInput.FromEdition(edition);
        var command = EditionCommands.Update(edition, input);

        Assert.True(input.IsValid);
        Assert.Equal((edition.Name, edition.Language, edition.Publisher, edition.IsSpecialEdition),
                     (command.Name, command.Language, command.Publisher, command.IsSpecialEdition));
    }

    /// <summary>
    /// Creates an edition whose values differ from the defaults
    /// </summary>
    /// <returns>The edition</returns>
    private static EditionDto CreateEdition()
    {
        return SyncTestData.CreateEdition(SyncTestData.CreateSeries()) with
                                                                       {
                                                                           Version = 4,
                                                                           Name = "Stored",
                                                                           Language = EditionLanguage.En,
                                                                           Publisher = "Stored publisher",
                                                                           IsSpecialEdition = true
                                                                       };
    }

    /// <summary>
    /// Creates a valid input
    /// </summary>
    /// <param name="publisher">Entered publisher</param>
    /// <returns>The input</returns>
    private static EditionInput CreateInput(string? publisher)
    {
        return new EditionInput
               {
                   Name = "  Edition ",
                   Language = EditionLanguage.En,
                   Publisher = publisher,
                   IsSpecialEdition = true
               };
    }

    #endregion // Methods
}