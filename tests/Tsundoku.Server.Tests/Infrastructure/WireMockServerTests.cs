using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// Tests that external HTTP APIs can be stubbed with WireMock.Net
/// </summary>
public sealed class WireMockServerTests
{
    #region Methods

    /// <summary>
    /// A stubbed endpoint returns the configured response
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StubbedEndpointReturnsConfiguredResponse()
    {
        using (var server = WireMockServer.Start())
        {
            server.Given(Request.Create().WithPath("/ping").UsingGet())
                  .RespondWith(Response.Create().WithStatusCode(200).WithBody("pong"));

            using (var client = server.CreateClient())
            {
                var content = await client.GetStringAsync("/ping", TestContext.Current.CancellationToken);

                Assert.Equal("pong", content);
            }
        }
    }

    #endregion // Methods
}