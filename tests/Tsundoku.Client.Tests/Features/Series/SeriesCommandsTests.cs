using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the commands that change a series
/// </summary>
public sealed class SeriesCommandsTests
{
    #region Methods

    /// <summary>
    /// Updating a series replaces every value and is based on the version of the series
    /// </summary>
    /// <param name="optional">Entered text of the optional titles</param>
    /// <param name="volumeCount">Entered number of volumes</param>
    /// <param name="expectedTitle">Expected optional titles</param>
    /// <param name="expectedVolumeCount">Expected number of volumes</param>
    [Theory]
    [InlineData(" Title  ", " 12 ", "Title", 12)]
    [InlineData("  ", " ", null, null)]
    [InlineData(null, null, null, null)]
    public void UpdateTakesOverEveryValue(string? optional, string? volumeCount, string? expectedTitle, int? expectedVolumeCount)
    {
        var series = CreateSeries();
        var command = SeriesCommands.Update(series,
                                            new SeriesInput
                                            {
                                                Type = SeriesType.Manga,
                                                TitleRomaji = " Romaji ",
                                                TitleEnglish = optional,
                                                TitleNative = optional,
                                                VolumeCount = volumeCount,
                                                PublicationStatus = PublicationStatus.Finished
                                            });

        Assert.Equal(new UpdateSeriesCommand
                     {
                         CommandId = command.CommandId,
                         EntityId = series.Id,
                         BaseVersion = 4,
                         Type = SeriesType.Manga,
                         TitleRomaji = "Romaji",
                         TitleEnglish = expectedTitle,
                         TitleNative = expectedTitle,
                         AniListVolumeCount = expectedVolumeCount,
                         PublicationStatus = PublicationStatus.Finished
                     },
                     command);
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// The input created from a series has all its values, so saving it unchanged keeps them
    /// </summary>
    /// <param name="hasOptionalValues">Whether the series has its optional values</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnchangedInputKeepsValues(bool hasOptionalValues)
    {
        var series = hasOptionalValues
                         ? CreateSeries()
                         : SyncTestData.CreateSeries();
        var input = SeriesInput.FromSeries(series);
        var command = SeriesCommands.Update(series, input);

        Assert.True(input.IsValid);
        Assert.Equal((series.Type, series.TitleRomaji, series.TitleEnglish, series.TitleNative, series.AniListVolumeCount, series.PublicationStatus),
                     (command.Type, command.TitleRomaji, command.TitleEnglish, command.TitleNative, command.AniListVolumeCount, command.PublicationStatus));
    }

    /// <summary>
    /// Changing the cover of a series is based on the version of the series
    /// </summary>
    /// <param name="hasCover">Whether a cover is assigned instead of removed</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetCoverRefersToSeries(bool hasCover)
    {
        var series = CreateSeries();
        Guid? coverImageId = hasCover
                                 ? Guid.CreateVersion7()
                                 : null;
        var command = SeriesCommands.SetCover(series, coverImageId);

        Assert.Equal((series.Id, 4L, coverImageId), (command.EntityId, command.BaseVersion, command.CoverImageId));
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// Deleting a series is based on the version of the series
    /// </summary>
    [Fact]
    public void DeleteRefersToSeries()
    {
        var series = CreateSeries();
        var command = SeriesCommands.Delete(series);

        Assert.Equal((series.Id, 4L), (command.EntityId, command.BaseVersion));
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// Creates a series with a value in every field
    /// </summary>
    /// <returns>The series</returns>
    private static SeriesDto CreateSeries()
    {
        return SyncTestData.CreateSeries() with
                                           {
                                               Version = 4,
                                               Type = SeriesType.LightNovel,
                                               TitleRomaji = "Stored romaji",
                                               TitleEnglish = "Stored english",
                                               TitleNative = "Stored native",
                                               AniListVolumeCount = 7,
                                               PublicationStatus = PublicationStatus.Hiatus
                                           };
    }

    #endregion // Methods
}