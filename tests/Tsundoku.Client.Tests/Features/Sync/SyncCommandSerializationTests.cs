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
    /// A command without its optional values can still be read. The outbox on a device can contain commands stored by an earlier version of the app,
    /// so a later version must neither rename a value nor add a required one. Do not adapt the JSON of this test to a change of a command
    /// </summary>
    /// <param name="type">Discriminator of the command</param>
    /// <param name="values">Required values besides the identifiers</param>
    [Theory]
    [InlineData("CreateSeries", "\"aniListMediaId\":1,\"type\":\"Manga\",\"titleRomaji\":\"Series\"")]
    [InlineData("UpdateSeries", "\"type\":\"LightNovel\",\"titleRomaji\":\"Series\"")]
    [InlineData("DeleteSeries", "")]
    [InlineData("SetSeriesCover", "\"coverImageId\":null")]
    [InlineData("CreateEdition", "\"seriesId\":\"019b0000-0000-7000-8000-000000000004\",\"name\":\"Edition\",\"language\":\"De\"")]
    [InlineData("UpdateEdition", "\"name\":\"Edition\",\"language\":\"En\"")]
    [InlineData("DeleteEdition", "")]
    [InlineData("CreateVolume", "\"editionId\":\"019b0000-0000-7000-8000-000000000004\",\"number\":2.5")]
    [InlineData("UpdateVolume", "\"number\":1")]
    [InlineData("DeleteVolume", "")]
    [InlineData("SetVolumeStatus", "\"status\":\"Received\"")]
    [InlineData("SetVolumeCover", "\"coverImageId\":\"019b0000-0000-7000-8000-000000000004\"")]
    [InlineData("MarkVolumeReceived", "")]
    [InlineData("SetVolumeReadOverride", "\"userId\":\"019b0000-0000-7000-8000-000000000004\",\"volumeId\":\"019b0000-0000-7000-8000-000000000004\",\"isRead\":null")]
    [InlineData("CreateOrder", "\"shop\":\"Shop\",\"orderDate\":\"2026-12-01\",\"items\":[{\"id\":\"019b0000-0000-7000-8000-000000000004\",\"volumeId\":\"019b0000-0000-7000-8000-000000000004\"}]")]
    [InlineData("UpdateOrder", "\"shop\":\"Shop\",\"orderDate\":\"2026-12-01\"")]
    [InlineData("DeleteOrder", "")]
    [InlineData("AddOrderItem", "\"orderId\":\"019b0000-0000-7000-8000-000000000004\",\"volumeId\":\"019b0000-0000-7000-8000-000000000004\"")]
    [InlineData("UpdateOrderItem", "")]
    [InlineData("CancelOrderItem", "")]
    [InlineData("CreateUnresolvedScan", "\"isbn\":\"9783551790019\",\"scannedAt\":\"2026-12-01T12:00:00+01:00\"")]
    [InlineData("ResolveUnresolvedScan", "\"volumeId\":\"019b0000-0000-7000-8000-000000000004\"")]
    [InlineData("DismissUnresolvedScan", "")]
    public void StoredCommandsStayReadable(string type, string values)
    {
        const string identifiers = "\"commandId\":\"019b0000-0000-7000-8000-000000000001\",\"entityId\":\"019b0000-0000-7000-8000-000000000002\",\"baseVersion\":3";

        var separator = values.Length == 0 ? string.Empty : ",";
        var command = JsonSerializer.Deserialize<SyncCommand>($"{{\"$type\":\"{type}\",{identifiers}{separator}{values}}}", JsonSerializerOptions.Web);

        Assert.NotNull(command);
        Assert.Equal($"{type}Command", command.GetType().Name);
        Assert.Equal((Guid.Parse("019b0000-0000-7000-8000-000000000001"), Guid.Parse("019b0000-0000-7000-8000-000000000002"), 3), (command.CommandId, command.EntityId, command.BaseVersion));
        Assert.Null(SyncCommandValidator.Validate(command));
    }

    /// <summary>
    /// The fixed JSON covers every type of command
    /// </summary>
    [Fact]
    public void StoredCommandsCoverEveryType()
    {
        var covered = typeof(SyncCommandSerializationTests).GetMethod(nameof(StoredCommandsStayReadable))
                                                           !.GetCustomAttributes(typeof(InlineDataAttribute), false)
                                                           .Cast<InlineDataAttribute>()
                                                           .Select(attribute => $"{attribute.Data[0]}Command");

        Assert.Equal(SyncTestData.CreateCommandsOfEveryType().Select(command => command.GetType().Name).Order(StringComparer.Ordinal), covered.Order(StringComparer.Ordinal));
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