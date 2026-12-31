using System.Text.Json;

using Tsundoku.Shared.Features.Progress;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the JSON of the synchronization API
/// </summary>
public sealed class SyncCommandSerializationTests
{
    #region Methods

    /// <summary>
    /// Every command type is registered and survives a round trip through its base type
    /// </summary>
    [Fact]
    public void EveryCommandTypeSurvivesRoundTrip()
    {
        var types = typeof(SyncCommand).Assembly
                                       .GetTypes()
                                       .Where(type => type.IsAbstract == false && type.IsAssignableTo(typeof(SyncCommand)));

        var commands = SyncTestData.CreateCommandsOfEveryType();

        Assert.Equal(types.Select(type => type.Name).Order(StringComparer.Ordinal), commands.Select(command => command.GetType().Name).Order(StringComparer.Ordinal));

        foreach (var command in commands)
        {
            var json = JsonSerializer.Serialize(command, JsonSerializerOptions.Web);

            Assert.StartsWith($"{{\"$type\":\"{command.GetType().Name[..^"Command".Length]}\"", json, StringComparison.Ordinal);

            var deserialized = JsonSerializer.Deserialize<SyncCommand>(json, JsonSerializerOptions.Web);

            // The equality of a record compares a list by its reference, so the values are compared instead.
            Assert.Equal(command.GetType(), deserialized?.GetType());
            Assert.Equivalent(command, deserialized, strict: true);
        }
    }

    /// <summary>
    /// Every command gets an identifier of its own
    /// </summary>
    [Fact]
    public void CommandsHaveDifferentIdentifiers()
    {
        var commands = SyncTestData.CreateCommandsOfEveryType();

        Assert.DoesNotContain(Guid.Empty, commands.Select(command => command.CommandId));
        Assert.Equal(commands.Count, commands.Select(command => command.CommandId).Distinct().Count());
    }

    /// <summary>
    /// A cover is only removed on purpose: a command that does not mention it is malformed
    /// </summary>
    /// <param name="type">Discriminator of the command</param>
    [Theory]
    [InlineData("SetVolumeCover")]
    [InlineData("SetSeriesCover")]
    public void CoverMustBeMentioned(string type)
    {
        var identifiers = $"\"commandId\":\"{Guid.CreateVersion7()}\",\"entityId\":\"{Guid.CreateVersion7()}\",\"baseVersion\":1";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SyncCommand>($"{{\"$type\":\"{type}\",{identifiers}}}", JsonSerializerOptions.Web));

        var command = JsonSerializer.Deserialize<SyncCommand>($"{{\"$type\":\"{type}\",{identifiers},\"coverImageId\":null}}", JsonSerializerOptions.Web);

        Assert.Equal($"{type}Command", command?.GetType().Name);
        Assert.Null(command switch
                    {
                        SetVolumeCoverCommand volumeCover => volumeCover.CoverImageId,
                        SetSeriesCoverCommand seriesCover => seriesCover.CoverImageId,
                        _ => Guid.Empty
                    });
    }

    /// <summary>
    /// A manual read state is only removed on purpose: a command that does not mention it is malformed
    /// </summary>
    [Fact]
    public void ReadStateMustBeMentioned()
    {
        var values = $"\"$type\":\"SetVolumeReadOverride\",\"commandId\":\"{Guid.CreateVersion7()}\",\"entityId\":\"{Guid.CreateVersion7()}\",\"baseVersion\":1,\"userId\":\"{Guid.CreateVersion7()}\",\"volumeId\":\"{Guid.CreateVersion7()}\"";

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SyncCommand>($"{{{values}}}", JsonSerializerOptions.Web));

        var command = JsonSerializer.Deserialize<SyncCommand>($"{{{values},\"isRead\":null}}", JsonSerializerOptions.Web);

        Assert.Null(Assert.IsType<SetVolumeReadOverrideCommand>(command).IsRead);
    }

    /// <summary>
    /// The enums of entities, commands and results travel as names
    /// </summary>
    [Fact]
    public void EnumsTravelAsNames()
    {
        var series = SyncTestData.CreateSeries() with
                                                 {
                                                     Type = SeriesType.LightNovel,
                                                     PublicationStatus = PublicationStatus.Hiatus
                                                 };

        var edition = SyncTestData.CreateEdition(series) with
                                                         {
                                                             Language = EditionLanguage.En
                                                         };

        var volume = SyncTestData.CreateVolume(edition) with
                                                        {
                                                            Status = VolumeStatus.Received
                                                        };

        var changes = JsonSerializer.Serialize(SyncTestData.CreateChanges(1, series, edition, volume), JsonSerializerOptions.Web);

        Assert.Contains("\"type\":\"LightNovel\"", changes, StringComparison.Ordinal);
        Assert.Contains("\"publicationStatus\":\"Hiatus\"", changes, StringComparison.Ordinal);
        Assert.Contains("\"language\":\"En\"", changes, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"Received\"", changes, StringComparison.Ordinal);

        var request = JsonSerializer.Serialize(new SyncCommandsRequest
                                               {
                                                   Commands = SyncTestData.CreateCommandsOfEveryType()
                                               },
                                               JsonSerializerOptions.Web);

        Assert.Contains("\"type\":\"LightNovel\"", request, StringComparison.Ordinal);
        Assert.Contains("\"publicationStatus\":\"Hiatus\"", request, StringComparison.Ordinal);
        Assert.Contains("\"language\":\"En\"", request, StringComparison.Ordinal);
        Assert.Contains("\"status\":\"Received\"", request, StringComparison.Ordinal);

        var response = JsonSerializer.Serialize(new SyncCommandResult
                                                {
                                                    CommandId = Guid.CreateVersion7(),
                                                    Status = SyncCommandStatus.Rejected,
                                                    Error = SyncCommandError.DuplicateIsbn
                                                },
                                                JsonSerializerOptions.Web);

        Assert.Contains("\"status\":\"Rejected\"", response, StringComparison.Ordinal);
        Assert.Contains("\"error\":\"DuplicateIsbn\"", response, StringComparison.Ordinal);
    }

    #endregion // Methods
}