using System.Globalization;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the texts about waiting and refused changes in every language
/// </summary>
public sealed class OutboxCultureTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The number of the waiting changes and a refused cover with its reason are shown in the language of the user
    /// </summary>
    /// <param name="culture">Culture of the user interface</param>
    /// <param name="waiting">Expected text about the waiting change</param>
    /// <param name="title">Expected name of the cover</param>
    /// <param name="reason">Start of the expected reason</param>
    /// <param name="button">Expected text of the button</param>
    [Theory]
    [InlineData("en", "Changes waiting to be sent: 1", "Cover of Series – Volume 2.5", "The cover was not accepted because the image is larger than 5 MB.", "Got it")]
    [InlineData("de", "Noch nicht gesendete Änderungen: 1", "Cover von Series – Band 2,5", "Das Cover wurde nicht angenommen, weil das Bild größer als 5 MB ist.", "Verstanden")]
    public void TextsFollowCulture(string culture, string waiting, string title, string reason, string button)
    {
        // The cultures of the test only apply to the calls that follow in it.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);

        var store = Services.GetRequiredService<CollectionStore>();
        var series = SyncTestData.CreateSeries();
        var edition = SyncTestData.CreateEdition(series);
        var volume = SyncTestData.CreateVolume(edition, 2.5m);
        var command = VolumeCommands.SetCover(volume, Guid.CreateVersion7());

        store.ApplyChanges(SyncTestData.CreateChanges(1, series, edition, volume));
        store.AddPending([VolumeCommands.MarkReceived(volume)], DateTimeOffset.UnixEpoch, null, out _);
        store.AddRefusals([
                              new OutboxRefusal
                              {
                                  CommandId = command.CommandId,
                                  Command = command,
                                  Reason = OutboxRefusalReason.CoverTooLarge
                              }
                          ]);

        var notice = Render<OutboxNotice>();

        Assert.Equal(waiting, Render<OutboxStatus>().Find(".outbox-status").GetAttribute("title"));
        Assert.Equal(title, notice.Find("li a").TextContent);
        Assert.Contains(reason, notice.Find("li").TextContent, StringComparison.Ordinal);
        Assert.Equal(button, notice.Find("button").TextContent);
    }

    #endregion // Methods
}