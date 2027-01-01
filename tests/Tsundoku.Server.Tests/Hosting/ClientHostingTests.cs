using System.Net;

using Tsundoku.Server.Tests.Infrastructure;

namespace Tsundoku.Server.Tests.Hosting;

/// <summary>
/// Tests that the server hosts the Blazor WebAssembly client
/// </summary>
[Trait("Category", "Integration")]
public sealed class ClientHostingTests : IClassFixture<PostgreSqlFixture>, IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Fixture providing the database
    /// </summary>
    private readonly PostgreSqlFixture _database;

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory? _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientHostingTests"/> class
    /// </summary>
    /// <param name="database">Fixture providing the database</param>
    public ClientHostingTests(PostgreSqlFixture database)
    {
        _database = database;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private TsundokuApplicationFactory Factory => _factory ?? throw new InvalidOperationException("The test is not initialized.");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Client routes are answered with the client host page
    /// </summary>
    /// <param name="path">Requested path</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("/")]
    [InlineData("/series")]
    public async Task ClientRouteServesHostPage(string path)
    {
        using (var client = Factory.CreateClient())
        {
            var content = await client.GetStringAsync(path, TestContext.Current.CancellationToken);

            Assert.Contains("<div id=\"app\">", content, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The decoder of the barcode scanner has the content type browsers require to compile it while it is downloaded
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task DecoderIsServedAsWebAssembly()
    {
        using (var client = Factory.CreateClient())
        {
            using (var response = await client.GetAsync("/lib/zxing-wasm/reader/zxing_reader.wasm", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("application/wasm", response.Content.Headers.ContentType?.MediaType);
            }
        }
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _factory = new TsundokuApplicationFactory(await _database.CreateDatabaseAsync());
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
    }

    #endregion // IAsyncDisposable
}