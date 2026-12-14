using Microsoft.AspNetCore.Mvc.Testing;

namespace Tsundoku.Server.Tests.Hosting;

/// <summary>
/// Tests that the server hosts the Blazor WebAssembly client
/// </summary>
public sealed class ClientHostingTests : IClassFixture<WebApplicationFactory<Program>>
{
    #region Fields

    /// <summary>
    /// Factory that runs the server in memory
    /// </summary>
    private readonly WebApplicationFactory<Program> _factory;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="ClientHostingTests"/> class
    /// </summary>
    /// <param name="factory">Factory that runs the server in memory</param>
    public ClientHostingTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    #endregion // Constructor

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
        using (var client = _factory.CreateClient())
        {
            var content = await client.GetStringAsync(path, TestContext.Current.CancellationToken);

            Assert.Contains("<div id=\"app\">", content, StringComparison.Ordinal);
        }
    }

    #endregion // Methods
}