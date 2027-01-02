using System.Net;

using Bunit;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Sync;

/// <summary>
/// Tests the number of waiting changes in the app bar
/// </summary>
public sealed class OutboxStatusTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The number follows the unanswered changes and disappears with the last one. Its full text is available to a pointer and a screen reader
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task NumberFollowsWaitingChanges()
    {
        var edition = SyncTestData.CreateEdition(SyncTestData.CreateSeries());
        VolumeDto[] volumes = [SyncTestData.CreateVolume(edition), SyncTestData.CreateVolume(edition, 2)];
        var collection = new CollectionServerStub(Server);

        collection.Store(volumes);

        await Services.GetRequiredService<SyncService>().PullAsync();

        var cut = Render<OutboxStatus>();

        Assert.Empty(cut.Markup.Trim());

        Server.Respond(HttpMethod.Post, CollectionServerStub.CommandsPath, HttpStatusCode.ServiceUnavailable);

        foreach (var (volume, count) in volumes.Zip([1, 2]))
        {
            await Services.GetRequiredService<CommandDispatcher>().DispatchAsync([SyncTestData.CreateStatusCommand(volume, VolumeStatus.Ordered)]);

            cut.WaitForAssertion(() => Assert.Equal($"{count}", cut.Find("[aria-hidden='true']:not(svg)").TextContent));
            Assert.Equal($"Changes waiting to be sent: {count}", cut.Find(".outbox-status").GetAttribute("title"));
            Assert.Equal($"Changes waiting to be sent: {count}", cut.Find(".visually-hidden").TextContent);
        }

        collection.StubCommands(_ => null);

        await ReconnectAsync();

        cut.WaitForAssertion(() => Assert.Empty(cut.Markup.Trim()));
    }

    #endregion // Methods
}