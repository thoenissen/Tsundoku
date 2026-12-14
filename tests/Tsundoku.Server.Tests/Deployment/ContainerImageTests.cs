using Docker.DotNet.Models;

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

    #endregion // Methods
}