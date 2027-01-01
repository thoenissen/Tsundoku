using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Features.Metadata;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the metadata endpoint as far as it does not access the database
/// </summary>
public sealed class MetadataEndpointsTests : IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Stubbed sources
    /// </summary>
    private readonly FakeMetadataServer _server = new();

    /// <summary>
    /// Application with the metadata endpoint
    /// </summary>
    private readonly WebApplication _application;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MetadataEndpointsTests"/> class
    /// </summary>
    public MetadataEndpointsTests()
    {
        var builder = WebApplication.CreateSlimBuilder();

        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<TsundokuDbContext>(options => options.UseTsundokuDatabase("Host=localhost;Database=unused"));
        builder.Services.AddTsundokuMetadata();
        _server.ConfigureClients(builder.Services);

        _application = builder.Build();
        _application.MapGroup("/api")
                    .MapMetadataEndpoints();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// An invalid ISBN is rejected without asking a source
    /// </summary>
    /// <param name="isbn">Invalid ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("9783551756368")]
    [InlineData("978-3-551-75636-7")]
    [InlineData("3551756368")]
    [InlineData("4012345678901")]
    public async Task InvalidIsbnIsRejected(string isbn)
    {
        using (var client = _application.GetTestClient())
        {
            using (var response = await client.GetAsync($"/api/metadata/isbn/{isbn}", TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        Assert.All(Enum.GetValues<MetadataSource>(), source => Assert.Empty(_server.GetRequests(source)));
    }

    #endregion // Methods

    #region IAsyncLifetime

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        await _application.StartAsync(TestContext.Current.CancellationToken);
    }

    #endregion // IAsyncLifetime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();

        _server.Dispose();
    }

    #endregion // IAsyncDisposable
}