using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Data;
using Tsundoku.Server.Features.Covers;
using Tsundoku.Server.Features.Metadata;
using Tsundoku.Server.Tests.Features.Covers;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Server.Tests.Features.Metadata;

/// <summary>
/// Tests the metadata endpoints as far as they do not access the database
/// </summary>
public sealed class MetadataEndpointsTests : IAsyncLifetime
{
    #region Fields

    /// <summary>
    /// Stubbed sources
    /// </summary>
    private readonly FakeMetadataServer _server = new();

    /// <summary>
    /// Stubbed servers of the covers
    /// </summary>
    private readonly FakeCoverServer _coverServer = new();

    /// <summary>
    /// Application with the metadata endpoints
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
        builder.Services.AddTsundokuCovers();
        _server.ConfigureClients(builder.Services);
        _coverServer.ConfigureClient(builder.Services);

        _application = builder.Build();
        _application.MapGroup("/api")
                    .MapMetadataEndpoints();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// An invalid ISBN, such as an address, is rejected by every endpoint without asking a source or loading an image
    /// </summary>
    /// <param name="isbn">Invalid ISBN</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("9783551756368")]
    [InlineData("978-3-551-75636-7")]
    [InlineData("3551756368")]
    [InlineData("4012345678901")]
    [InlineData("https:%2F%2Fexample.com%2Fa.jpg")]
    public async Task InvalidIsbnIsRejected(string isbn)
    {
        using (var client = _application.GetTestClient())
        {
            foreach (var path in new[] { $"/api/metadata/isbn/{isbn}", $"/api/metadata/covers/{isbn}" })
            {
                using (var response = await client.GetAsync(path, TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
                }
            }

            using (var response = await client.PutAsync($"/api/metadata/covers/{isbn}/{Guid.CreateVersion7()}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        AssertNothingIsRequested();
    }

    /// <summary>
    /// A cover is only stored under a UUID v7, and another identifier is rejected without asking a source
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoringWithOtherIdentifierIsRejected()
    {
        using (var client = _application.GetTestClient())
        {
            using (var response = await client.PutAsync($"/api/metadata/covers/9783551756367/{Guid.NewGuid()}", null, TestContext.Current.CancellationToken))
            {
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
        }

        AssertNothingIsRequested();
    }

    /// <summary>
    /// Asserts that neither a source nor the server of a cover was asked
    /// </summary>
    private void AssertNothingIsRequested()
    {
        Assert.All(Enum.GetValues<MetadataSource>(), source => Assert.Empty(_server.GetRequests(source)));
        Assert.Empty(_coverServer.Requests);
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
        _coverServer.Dispose();
    }

    #endregion // IAsyncDisposable
}