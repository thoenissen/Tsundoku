using System.Net.Http.Headers;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

using Tsundoku.Client.Features.Metadata;
using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Features.Volumes;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Server.Tests.Features.Sync;
using Tsundoku.Server.Tests.Infrastructure;
using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Metadata;
using Tsundoku.Shared.Features.Series;
using Tsundoku.Shared.Features.Sync;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the way from a scanned ISBN to its volume: the lookup of the server, the proposal of the client and the commands
/// </summary>
[Trait("Category", "Integration")]
public sealed class IsbnAssignmentApiTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Recorded ISBN of volume 26 of "One Piece", published by Carlsen
    /// </summary>
    private const string Isbn = "9783551756367";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// OpenID Connect provider configured for the server
    /// </summary>
    private readonly FakeOidcProvider _provider = new();

    /// <summary>
    /// Stubbed sources
    /// </summary>
    private readonly FakeMetadataServer _server = new();

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="IsbnAssignmentApiTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public IsbnAssignmentApiTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The answer of the DNB leads to the right volume of the German edition, which gets the ISBN, and the scan is resolved. No other
    /// volume changes
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GermanVolumeIsAssignedViaDnb()
    {
        _server.RespondRecording(MetadataSource.Dnb, $"dnb-{Isbn}.xml");

        using (var httpClient = await CreateSignedInClientAsync())
        {
            var client = new SyncTestClient(httpClient);
            var series = SyncCommandFactory.CreateSeries() with
                                                           {
                                                               TitleRomaji = "ONE PIECE"
                                                           };
            var spinOff = SyncCommandFactory.CreateSeries(2) with
                                                             {
                                                                 TitleRomaji = "ONE PIECE episode A"
                                                             };
            var german = SyncCommandFactory.CreateEdition(series.EntityId) with
                                                                           {
                                                                               Publisher = "Carlsen"
                                                                           };
            var english = SyncCommandFactory.CreateEdition(series.EntityId) with
                                                                            {
                                                                                Language = EditionLanguage.En,
                                                                                Publisher = "VIZ Media"
                                                                            };
            var volume = SyncCommandFactory.CreateVolume(german.EntityId, 26);
            var scan = SyncCommandFactory.CreateUnresolvedScan(Isbn);

            await DispatchAsync(client,
                                series,
                                spinOff,
                                german,
                                english,
                                SyncCommandFactory.CreateEdition(spinOff.EntityId),
                                SyncCommandFactory.CreateVolume(german.EntityId, 25),
                                volume,
                                SyncCommandFactory.CreateVolume(english.EntityId, 26),
                                scan);

            var lookup = await new MetadataClient(httpClient).LookupAsync(Isbn, TestContext.Current.CancellationToken);

            Assert.Equal((IsbnLookupStatus.Found, MetadataSource.Dnb), (lookup.Status, lookup.Metadata?.Source));
            Assert.NotNull(lookup.Metadata);

            var edition = VolumeProposals.FindEdition(client.Store, Isbn, lookup.Metadata);

            Assert.Equal(german.EntityId, edition?.Id);

            var volumeId = VolumeProposals.FindVolume(client.Store, german.EntityId, lookup.Metadata.VolumeNumber).VolumeId;

            Assert.Equal(volume.EntityId, volumeId);

            var proposed = client.Store.FindVolume(volume.EntityId);

            Assert.NotNull(proposed);

            await DispatchAsync(client, VolumeCommands.AssignIsbn(proposed, Isbn, null), SyncCommandFactory.ResolveUnresolvedScan(scan.EntityId, proposed.Id));

            Assert.Equal(volume.EntityId, Assert.Single(client.Store.GetVolumes(), entry => entry.Isbn != null).Id);
            Assert.Equal((Isbn, 26m), (client.Store.FindVolume(volume.EntityId)?.Isbn, client.Store.FindVolume(volume.EntityId)?.Number));
            Assert.Empty(client.Store.GetUnresolvedScans());
        }
    }

    /// <summary>
    /// A volume without a cover and a release date gets both with its ISBN: the release date with the command of the ISBN, the cover with
    /// the one after it
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task GapsOfVolumeAreFilled()
    {
        var releaseDate = new DateOnly(2003, 4, 15);
        var coverId = Guid.CreateVersion7();

        using (var httpClient = await CreateSignedInClientAsync())
        {
            var client = new SyncTestClient(httpClient);
            var series = SyncCommandFactory.CreateSeries();
            var edition = SyncCommandFactory.CreateEdition(series.EntityId);
            var volume = SyncCommandFactory.CreateVolume(edition.EntityId, 26);
            var scan = SyncCommandFactory.CreateUnresolvedScan(Isbn);

            await DispatchAsync(client, series, edition, volume, scan);

            using (var content = new ByteArrayContent(CoverTestImages.CreateJpeg()))
            {
                content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");

                using (var response = await httpClient.PutAsync($"/api/covers/{coverId}", content, TestContext.Current.CancellationToken))
                {
                    response.EnsureSuccessStatusCode();
                }
            }

            var created = client.Store.FindVolume(volume.EntityId);

            Assert.NotNull(created);
            Assert.Equal((null, null), (created.ReleaseDate, created.CoverImageId));

            await DispatchAsync(client, VolumeCommands.AssignIsbn(created, Isbn, releaseDate), SyncCommandFactory.ResolveUnresolvedScan(scan.EntityId, created.Id));

            var assigned = client.Store.FindVolume(volume.EntityId);

            Assert.NotNull(assigned);

            await DispatchAsync(client, VolumeCommands.SetCover(assigned, coverId));

            // A device that has not seen the commands gets both values as well.
            var otherClient = new SyncTestClient(httpClient);

            await otherClient.SyncService.PullAsync();

            var synchronized = otherClient.Store.FindVolume(volume.EntityId);

            Assert.Equal((Isbn, releaseDate, coverId), (synchronized?.Isbn, synchronized?.ReleaseDate, synchronized?.CoverImageId));
        }
    }

    /// <summary>
    /// Dispatches commands and asserts that all of them are applied without a conflict
    /// </summary>
    /// <param name="client">Client</param>
    /// <param name="commands">Commands</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private static async Task DispatchAsync(SyncTestClient client, params SyncCommand[] commands)
    {
        var results = (await client.Dispatcher.DispatchAsync(commands)).Results;

        Assert.NotNull(results);
        Assert.All(results, result => Assert.Equal(SyncCommandStatus.Applied, result.Status));
    }

    /// <summary>
    /// Creates a client of a signed-in user for a server using the stubbed sources, which sends the anti-CSRF header
    /// </summary>
    /// <returns>The client</returns>
    private async Task<HttpClient> CreateSignedInClientAsync()
    {
        var factory = _factory ?? throw new InvalidOperationException("The test is not initialized.");
        var client = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(_server.ConfigureClients))
                            .CreateClient(new WebApplicationFactoryClientOptions
                                          {
                                              BaseAddress = new Uri("https://localhost"),
                                              AllowAutoRedirect = false
                                          });

        await BrowserSignIn.SignInAsync(client, _provider, "user-1", "User 1");

        client.DefaultRequestHeaders.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return client;
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync(), _provider.CreateSettings());
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_factory != null)
        {
            await _factory.DisposeAsync();
        }

        _server.Dispose();
        _provider.Dispose();
    }

    #endregion // IAsyncDisposable
}