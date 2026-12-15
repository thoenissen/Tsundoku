using Docker.DotNet;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;

using Npgsql;

using Testcontainers.PostgreSql;

using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Deployment;

/// <summary>
/// Builds the Docker image from the repository's Dockerfile and runs it as a container next to a PostgreSQL container
/// </summary>
public sealed class ContainerImageFixture : IAsyncLifetime
{
    #region Constants

    /// <summary>
    /// Version passed to the image build
    /// </summary>
    public const string Version = "1.2.3";

    /// <summary>
    /// Source revision passed to the image build
    /// </summary>
    public const string Revision = "0123456789abcdef0123456789abcdef01234567";

    /// <summary>
    /// Port the application listens on inside the container
    /// </summary>
    public const int HttpPort = 8080;

    /// <summary>
    /// Network alias of the database container
    /// </summary>
    private const string DatabaseHost = "tsundoku-db";

    /// <summary>
    /// Name, user and password of the application database
    /// </summary>
    private const string DatabaseName = "tsundoku";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ContainerImageFixture"/> class
    /// </summary>
    public ContainerImageFixture()
    {
        Network = new NetworkBuilder().Build();

        Database = new PostgreSqlBuilder(PostgreSqlFixture.Image).WithDatabase(DatabaseName)
                                                                 .WithUsername(DatabaseName)
                                                                 .WithPassword(DatabaseName)
                                                                 .WithNetwork(Network)
                                                                 .WithNetworkAliases(DatabaseHost)
                                                                 .Build();

        Image = new ImageFromDockerfileBuilder().WithDockerfileDirectory(FindRepositoryRoot())
                                                .WithDockerfile("Dockerfile")
                                                .WithBuildArgument("VERSION", Version)
                                                .WithBuildArgument("REVISION", Revision)
                                                .Build();

        var connectionString = new NpgsqlConnectionStringBuilder
                               {
                                   Host = DatabaseHost,
                                   Database = DatabaseName,
                                   Username = DatabaseName,
                                   Password = DatabaseName
                               };

        Container = new ContainerBuilder(Image).WithNetwork(Network)
                                               .WithEnvironment("ConnectionStrings__Database", connectionString.ConnectionString)
                                               .WithPortBinding(HttpPort, true)
                                               .WithWaitStrategy(Wait.ForUnixContainer()
                                                                     .UntilHttpRequestIsSucceeded(request => request.ForPort(HttpPort)
                                                                                                                    .ForPath("/health")))
                                               .Build();
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Network connecting the application and the database
    /// </summary>
    public INetwork Network { get; }

    /// <summary>
    /// Container running the application database
    /// </summary>
    public PostgreSqlContainer Database { get; }

    /// <summary>
    /// Image built from the repository's Dockerfile
    /// </summary>
    public IFutureDockerImage Image { get; }

    /// <summary>
    /// Container running the image
    /// </summary>
    public IContainer Container { get; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates a client for the Docker endpoint that runs the container
    /// </summary>
    /// <returns>Docker client</returns>
    public DockerClient CreateDockerClient()
    {
        return TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.Empty).Build();
    }

    /// <summary>
    /// Finds the repository root, which contains the Dockerfile and the solution file
    /// </summary>
    /// <returns>Absolute path of the repository root</returns>
    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tsundoku.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root containing Tsundoku.slnx could not be found.");
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await Network.CreateAsync(TestContext.Current.CancellationToken);
        await Database.StartAsync(TestContext.Current.CancellationToken);
        await Image.CreateAsync(TestContext.Current.CancellationToken);
        await Container.StartAsync(TestContext.Current.CancellationToken);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await Container.DisposeAsync();
        await Image.DisposeAsync();
        await Database.DisposeAsync();
        await Network.DisposeAsync();
    }

    #endregion // IAsyncDisposable
}