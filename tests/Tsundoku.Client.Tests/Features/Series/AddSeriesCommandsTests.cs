using Tsundoku.Client.Features.Series;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the commands that create a series from a search result
/// </summary>
public sealed class AddSeriesCommandsTests
{
    #region Methods

    /// <summary>
    /// The commands carry every value of the search result and the input, refer to each other and are valid
    /// </summary>
    [Fact]
    public void EveryValueIsTakenOver()
    {
        var coverId = Guid.CreateVersion7();
        var commands = AddSeriesCommands.Create(AddSeriesTestData.CreateMedia(),
                                                new AddSeriesInput
                                                {
                                                    Name = "  Edition ",
                                                    Language = EditionLanguage.En,
                                                    Publisher = " Publisher  ",
                                                    IsSpecialEdition = true,
                                                    VolumeCount = "3"
                                                },
                                                coverId);

        Assert.Equal(5, commands.Count);
        Assert.All(commands, command => Assert.Null(SyncCommandValidator.Validate(command)));

        var series = Assert.IsType<CreateSeriesCommand>(commands[0]);

        // The number of volumes of AniList differs from the entered one.
        Assert.Equal(new CreateSeriesCommand
                     {
                         CommandId = series.CommandId,
                         EntityId = series.EntityId,
                         BaseVersion = 0,
                         AniListMediaId = AddSeriesTestData.AniListMediaId,
                         Type = SeriesType.LightNovel,
                         TitleRomaji = "Romaji",
                         TitleEnglish = "English",
                         TitleNative = "Native",
                         CoverImageId = coverId,
                         AniListVolumeCount = 12,
                         PublicationStatus = PublicationStatus.Hiatus
                     },
                     series);

        var edition = Assert.IsType<CreateEditionCommand>(commands[1]);

        Assert.Equal(new CreateEditionCommand
                     {
                         CommandId = edition.CommandId,
                         EntityId = edition.EntityId,
                         BaseVersion = 0,
                         SeriesId = series.EntityId,
                         Name = "Edition",
                         Language = EditionLanguage.En,
                         Publisher = "Publisher",
                         IsSpecialEdition = true
                     },
                     edition);

        var volumes = commands.Skip(2)
                              .Cast<CreateVolumeCommand>()
                              .ToList();

        Assert.Equal([1m, 2m, 3m], volumes.Select(volume => volume.Number));
        Assert.All(volumes, volume => Assert.Equal(edition.EntityId, volume.EditionId));
        Assert.Equal(5, commands.Select(command => command.EntityId).Distinct().Count());
        Assert.Equal(5, commands.Select(command => command.CommandId).Distinct().Count());
    }

    /// <summary>
    /// The first title that is not blank is the main title
    /// </summary>
    /// <param name="romaji">Romanized title</param>
    /// <param name="english">English title</param>
    /// <param name="native">Title in the original language</param>
    /// <param name="expected">Expected title</param>
    [Theory]
    [InlineData("Romaji", "English", "Native", "Romaji")]
    [InlineData(null, "English", "Native", "English")]
    [InlineData(" ", "", "Native", "Native")]
    [InlineData(null, " ", null, null)]
    public void MainTitleFallsBack(string? romaji, string? english, string? native, string? expected)
    {
        Assert.Equal(expected, AddSeriesCommands.GetMainTitle(AddSeriesTestData.CreateMedia(romaji, english, native)));
    }

    /// <summary>
    /// A series without a romanized title is stored under its main title
    /// </summary>
    [Fact]
    public void MainTitleIsStoredAsRequiredTitle()
    {
        var commands = AddSeriesCommands.Create(AddSeriesTestData.CreateMedia(null, null), CreateInput(), null);
        var series = Assert.IsType<CreateSeriesCommand>(commands[0]);

        Assert.Equal(("Native", null, "Native"), (series.TitleRomaji, series.TitleEnglish, series.TitleNative));
        Assert.Null(SyncCommandValidator.Validate(series));
    }

    /// <summary>
    /// Values left blank are missing, and no volumes are created
    /// </summary>
    /// <param name="blank">Entered text</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankValuesAreMissing(string? blank)
    {
        var input = CreateInput();

        input.Publisher = blank;
        input.VolumeCount = blank;

        Assert.True(input.IsValid);

        var commands = AddSeriesCommands.Create(AddSeriesTestData.CreateMedia(), input, null);

        Assert.Equal(2, commands.Count);
        Assert.Null(Assert.IsType<CreateSeriesCommand>(commands[0]).CoverImageId);
        Assert.Null(Assert.IsType<CreateEditionCommand>(commands[1]).Publisher);
        Assert.All(commands, command => Assert.Null(SyncCommandValidator.Validate(command)));
    }

    /// <summary>
    /// Only whole numbers from 0 to 500 are allowed as number of volumes
    /// </summary>
    /// <param name="text">Entered text</param>
    /// <param name="expected">Expected number, or <see langword="null"/> if the text is not allowed</param>
    [Theory]
    [InlineData("0", 0)]
    [InlineData("500", 500)]
    [InlineData("501", null)]
    [InlineData("-1", null)]
    [InlineData("1.5", null)]
    [InlineData("1e2", null)]
    [InlineData("99999999999", null)]
    public void VolumeCountIsChecked(string text, int? expected)
    {
        var input = CreateInput();

        input.VolumeCount = text;

        Assert.Equal(expected, input.ParseVolumeCount());
        Assert.Equal(expected != null, input.IsValid);
    }

    /// <summary>
    /// Creates a valid input
    /// </summary>
    /// <returns>The input</returns>
    private static AddSeriesInput CreateInput()
    {
        return new AddSeriesInput
               {
                   Name = "Edition"
               };
    }

    #endregion // Methods
}