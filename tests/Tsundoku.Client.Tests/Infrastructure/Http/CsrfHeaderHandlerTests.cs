using System.Net;

using Tsundoku.Client.Infrastructure.Http;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Api;

namespace Tsundoku.Client.Tests.Infrastructure.Http;

/// <summary>
/// Tests that every request of the client carries the anti-CSRF header
/// </summary>
public sealed class CsrfHeaderHandlerTests
{
    #region Methods

    /// <summary>
    /// The header is added exactly once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task HeaderIsAdded()
    {
        var server = new StubHttpMessageHandler();

        server.Respond(HttpMethod.Get, "/api/account/me", HttpStatusCode.OK);

        using (var client = new HttpClient(new CsrfHeaderHandler
                                           {
                                               InnerHandler = server
                                           }))
        {
            client.BaseAddress = new Uri("http://localhost/");

            using (var request = new HttpRequestMessage(HttpMethod.Get, "api/account/me"))
            {
                request.Headers.Add(ApiHeaders.Csrf, "0");

                using (var response = await client.SendAsync(request, Xunit.TestContext.Current.CancellationToken))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                }
            }
        }

        Assert.Equal(ApiHeaders.CsrfValue, Assert.Single(server.Requests).Headers[ApiHeaders.Csrf]);
    }

    #endregion // Methods
}