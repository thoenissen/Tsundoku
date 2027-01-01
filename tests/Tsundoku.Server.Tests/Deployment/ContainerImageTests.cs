using System.Net;

using Docker.DotNet.Models;

using Npgsql;

namespace Tsundoku.Server.Tests.Deployment;

/// <summary>
/// Tests the Docker image built from the repository's Dockerfile
/// </summary>
[Trait("Category", "Integration")]
public sealed class ContainerImageTests : IClassFixture<ContainerImageFixture>
{
    #region Fields

    /// <summary>
    /// Fixture that builds the image and runs the container
    /// </summary>
    private readonly ContainerImageFixture _fixture;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ContainerImageTests"/> class
    /// </summary>
    /// <param name="fixture">Fixture that builds the image and runs the container</param>
    public ContainerImageTests(ContainerImageFixture fixture)
    {
        _fixture = fixture;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The container serves the client on port 8080
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ContainerServesClientOnHttpPort()
    {
        var baseAddress = new UriBuilder(Uri.UriSchemeHttp, _fixture.Container.Hostname, _fixture.Container.GetMappedPublicPort(ContainerImageFixture.HttpPort)).Uri;

        using (var client = new HttpClient())
        {
            client.BaseAddress = baseAddress;

            var content = await client.GetStringAsync("/series", TestContext.Current.CancellationToken);

            Assert.Contains("<div id=\"app\">", content, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The published image contains the static web assets the PWA needs to start and to work offline
    /// </summary>
    /// <param name="path">Path of the static web asset</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/_framework/blazor.webassembly.js")]
    [InlineData("/service-worker.js")]
    [InlineData("/service-worker-assets.js")]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/js/barcode-scanner.js")]
    [InlineData("/lib/zxing-wasm/reader/zxing_reader.wasm")]
    public async Task ContainerServesStaticWebAsset(string path)
    {
        var baseAddress = new UriBuilder(Uri.UriSchemeHttp, _fixture.Container.Hostname, _fixture.Container.GetMappedPublicPort(ContainerImageFixture.HttpPort)).Uri;

        using (var handler = new HttpClientHandler())
        {
            handler.AllowAutoRedirect = false;

            using (var client = new HttpClient(handler))
            {
                client.BaseAddress = baseAddress;

                using (var response = await client.GetAsync(path, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
                }
            }
        }
    }

    /// <summary>
    /// A container started with an empty database redirects to the setup wizard and logs a setup token
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task EmptyDatabaseStartsSetupMode()
    {
        var baseAddress = new UriBuilder(Uri.UriSchemeHttp, _fixture.Container.Hostname, _fixture.Container.GetMappedPublicPort(ContainerImageFixture.HttpPort)).Uri;

        using (var handler = new HttpClientHandler())
        {
            handler.AllowAutoRedirect = false;

            using (var client = new HttpClient(handler))
            {
                client.BaseAddress = baseAddress;

                using (var response = await client.GetAsync("/", TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                    Assert.Equal("/setup", response.Headers.Location?.OriginalString);
                }
            }
        }

        var (stdout, _) = await _fixture.Container.GetLogsAsync(ct: TestContext.Current.CancellationToken);

        Assert.Matches("setup token [0-9a-f]{32}", stdout);
    }

    /// <summary>
    /// No process in the container runs as root
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ContainerRunsAsNonRootUser()
    {
        using (var client = _fixture.CreateDockerClient())
        {
            var parameters = new ContainerListProcessesParameters
                             {
                                 PsArgs = "-o pid,uid"
                             };

            var processes = await client.Containers.ListProcessesAsync(_fixture.Container.Id, parameters, TestContext.Current.CancellationToken);
            var uidIndex = processes.Titles.IndexOf("UID");

            Assert.True(uidIndex >= 0);
            Assert.NotEmpty(processes.Processes);
            Assert.All(processes.Processes, process => Assert.NotEqual("0", process[uidIndex]));
        }
    }

    /// <summary>
    /// The image exposes port 8080 and carries the OCI labels
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ImageCarriesMetadata()
    {
        using (var client = _fixture.CreateDockerClient())
        {
            var image = await client.Images.InspectImageAsync(_fixture.Image.FullName, TestContext.Current.CancellationToken);

            Assert.NotNull(image.Config);

            var exposedPorts = image.Config.ExposedPorts;
            var labels = image.Config.Labels;

            Assert.NotNull(exposedPorts);
            Assert.NotNull(labels);
            Assert.Contains($"{ContainerImageFixture.HttpPort}/tcp", exposedPorts.Keys);
            Assert.Equal("https://github.com/thoenissen/Tsundoku", labels["org.opencontainers.image.source"]);
            Assert.Equal(ContainerImageFixture.Version, labels["org.opencontainers.image.version"]);
            Assert.Equal(ContainerImageFixture.Revision, labels["org.opencontainers.image.revision"]);
            Assert.Equal("MIT", labels["org.opencontainers.image.licenses"]);
        }
    }

    /// <summary>
    /// The Data Protection keys are stored in the database and reused after a container restart
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DataProtectionKeysSurviveContainerRestart()
    {
        var keysBeforeRestart = await WaitForDataProtectionKeysAsync();

        await _fixture.Container.StopAsync(TestContext.Current.CancellationToken);
        await _fixture.Container.StartAsync(TestContext.Current.CancellationToken);

        var keysAfterRestart = await LoadDataProtectionKeysAsync();

        Assert.Equal(keysBeforeRestart, keysAfterRestart);
    }

    /// <summary>
    /// Waits until the application has stored its Data Protection keys in the database
    /// </summary>
    /// <returns>Names of the stored keys</returns>
    private async Task<List<string>> WaitForDataProtectionKeysAsync()
    {
        var timeout = DateTimeOffset.UtcNow.AddSeconds(30);

        while (true)
        {
            var keys = await LoadDataProtectionKeysAsync();

            if (keys.Count > 0 || DateTimeOffset.UtcNow > timeout)
            {
                Assert.NotEmpty(keys);

                return keys;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Loads the names of the Data Protection keys stored in the database
    /// </summary>
    /// <returns>Names of the stored keys</returns>
    private async Task<List<string>> LoadDataProtectionKeysAsync()
    {
        var keys = new List<string>();

        await using (var dataSource = NpgsqlDataSource.Create(_fixture.Database.GetConnectionString()))
        {
            await using (var command = dataSource.CreateCommand("SELECT friendly_name FROM data_protection_keys ORDER BY id"))
            {
                await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
                {
                    while (await reader.ReadAsync(TestContext.Current.CancellationToken))
                    {
                        keys.Add(reader.GetString(0));
                    }
                }
            }
        }

        return keys;
    }

    #endregion // Methods
}