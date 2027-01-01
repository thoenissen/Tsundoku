using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Metadata;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Metadata;

namespace Tsundoku.Client.Tests.Features.Metadata;

/// <summary>
/// Tests how the answers of the server are interpreted
/// </summary>
public sealed class MetadataClientTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// ISBN to look up
    /// </summary>
    private const string Isbn = "9783551756367";

    /// <summary>
    /// Path of the lookup
    /// </summary>
    private const string LookupPath = $"/api/metadata/isbn/{Isbn}";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Client under test
    /// </summary>
    private MetadataClient Client => Services.GetRequiredService<MetadataClient>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The metadata of a known ISBN are returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task MetadataAreReturned()
    {
        var metadata = new IsbnMetadataResponse
                       {
                           Isbn = Isbn,
                           Source = MetadataSource.Dnb,
                           Title = "Title",
                           VolumeNumber = 26,
                           FallbackCoverImageUrl = null
                       };

        Server.Respond(HttpMethod.Get, LookupPath, HttpStatusCode.OK, metadata);

        var result = await LookupAsync();

        Assert.Equal((IsbnLookupStatus.Found, metadata), (result.Status, result.Metadata));
    }

    /// <summary>
    /// Only a missing result means that the ISBN is unknown, every other error is a failure
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expected">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, IsbnLookupStatus.Unknown)]
    [InlineData(HttpStatusCode.BadRequest, IsbnLookupStatus.Failed)]
    [InlineData(HttpStatusCode.BadGateway, IsbnLookupStatus.Failed)]
    [InlineData(HttpStatusCode.InternalServerError, IsbnLookupStatus.Failed)]
    public async Task ErrorsAreDistinguished(HttpStatusCode statusCode, IsbnLookupStatus expected)
    {
        Server.Respond(HttpMethod.Get, LookupPath, statusCode);

        var result = await LookupAsync();

        Assert.Equal((expected, null), (result.Status, result.Metadata));
    }

    /// <summary>
    /// An answer that cannot be read is a failure
    /// </summary>
    /// <param name="content">Content of the answer</param>
    /// <param name="contentType">Type of the content</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("null", "application/json")]
    [InlineData("{}", "application/json")]
    [InlineData("<html></html>", "text/html")]
    public async Task UnreadableAnswerIsFailure(string content, string contentType)
    {
        Server.Respond(HttpMethod.Get,
                       LookupPath,
                       _ => new HttpResponseMessage(HttpStatusCode.OK)
                            {
                                Content = new StringContent(content, null, contentType)
                            });

        Assert.Equal(IsbnLookupStatus.Failed, (await LookupAsync()).Status);
    }

    /// <summary>
    /// A server that cannot be reached or does not answer in time is a failure for the lookup and the cover
    /// </summary>
    /// <param name="isTimeout">Whether the request times out</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnreachableServerIsFailure(bool isTimeout)
    {
        Exception exception = isTimeout ? new TaskCanceledException() : new HttpRequestException();

        Server.Respond(HttpMethod.Get, LookupPath, _ => throw exception);
        Server.RespondToPrefix(HttpMethod.Put, "/api/metadata/covers/", _ => throw exception);

        Assert.Equal(IsbnLookupStatus.Failed, (await LookupAsync()).Status);
        Assert.False(await Client.StoreCoverAsync(Isbn, Guid.CreateVersion7()));
    }

    /// <summary>
    /// The cancellation of the caller is passed on
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task CancellationIsPassedOn()
    {
        using (var cancellation = new CancellationTokenSource())
        {
            await cancellation.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Client.LookupAsync(Isbn, cancellation.Token));
        }
    }

    /// <summary>
    /// A cover is stored if the server has created it or had already stored it before
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expected">Whether the cover counts as stored</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created, true)]
    [InlineData(HttpStatusCode.NoContent, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.BadGateway, false)]
    public async Task CoverIsStored(HttpStatusCode statusCode, bool expected)
    {
        var id = Guid.CreateVersion7();

        Server.Respond(HttpMethod.Put, $"/api/metadata/covers/{Isbn}/{id}", statusCode);

        Assert.Equal(expected, await Client.StoreCoverAsync(Isbn, id));
        Assert.Null(Assert.Single(Server.Requests).Body);
    }

    /// <summary>
    /// Looks up the ISBN
    /// </summary>
    /// <returns>The result</returns>
    private Task<IsbnLookupResult> LookupAsync()
    {
        return Client.LookupAsync(Isbn, Xunit.TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}