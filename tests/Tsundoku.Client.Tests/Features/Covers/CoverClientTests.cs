using System.Net;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Covers;

namespace Tsundoku.Client.Tests.Features.Covers;

/// <summary>
/// Tests which files are uploaded as cover, how large images are scaled down, and how the answers of the server are interpreted
/// </summary>
public sealed class CoverClientTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Start of the path of a cover
    /// </summary>
    private const string CoversPath = "/api/covers/";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The status code tells whether the cover is stored, why it will never be, or whether the upload can be repeated
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expected">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created, CoverUploadStatus.Stored)]
    [InlineData(HttpStatusCode.NoContent, CoverUploadStatus.Stored)]
    [InlineData(HttpStatusCode.Conflict, CoverUploadStatus.Conflict)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, CoverUploadStatus.TooLarge)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, CoverUploadStatus.Unsupported)]
    [InlineData(HttpStatusCode.BadRequest, CoverUploadStatus.Failed)]
    [InlineData(HttpStatusCode.InternalServerError, CoverUploadStatus.Failed)]
    public async Task AnswersAreDistinguished(HttpStatusCode statusCode, CoverUploadStatus expected)
    {
        var id = Guid.CreateVersion7();

        Server.Respond(HttpMethod.Put, $"{CoversPath}{id}", statusCode);

        Assert.Equal(expected, await UploadAsync(id));

        var request = Assert.Single(Server.Requests);

        Assert.Equal((HttpMethod.Put, $"{CoversPath}{id}", "image/png"), (request.Method, request.Path, request.ContentType));
    }

    /// <summary>
    /// If the server does not answer, it is unknown whether the cover is stored
    /// </summary>
    /// <param name="isTimeout">Whether the request times out instead of failing</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAnswerIsReported(bool isTimeout)
    {
        Server.RespondToPrefix(HttpMethod.Put,
                               CoversPath,
                               _ => throw (isTimeout
                                               ? new TaskCanceledException()
                                               : new HttpRequestException("The server cannot be reached.")));

        Assert.Equal(CoverUploadStatus.Failed, await UploadAsync(Guid.CreateVersion7()));
    }

    /// <summary>
    /// An image above the limit of the server is scaled down by the browser, and only the result is sent
    /// </summary>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("image/jpeg")]
    [InlineData("image/png")]
    [InlineData("image/webp")]
    public async Task LargeImageIsScaledDown(string contentType)
    {
        var content = CreateContent(CoverLimits.MaxImageSize + 1);
        byte[] scaled = [0xFF, 0xD8, 0x80, 0x00, 0x42];

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));
        JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true).SetResult(scaled);

        Assert.Equal(CoverUploadStatus.Stored, await UploadAsync(Guid.CreateVersion7(), content, contentType));

        var arguments = JSInterop.VerifyInvoke(CoverClient.ScaleDownFunction).Arguments;

        Assert.Equal(content, Assert.IsType<byte[]>(arguments[0]));
        Assert.Equal([contentType, CoverClient.MaxScaledLength], arguments.Skip(1));

        var request = Assert.Single(Server.Requests);

        Assert.Equal("image/jpeg", request.ContentType);
        Assert.NotNull(request.Content);
        Assert.Equal(scaled, request.Content);
    }

    /// <summary>
    /// An image the server accepts is sent byte for byte
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ImageWithinLimitIsSentUnchanged()
    {
        var content = CreateContent(CoverLimits.MaxImageSize);

        Server.RespondToPrefix(HttpMethod.Put, CoversPath, _ => new HttpResponseMessage(HttpStatusCode.Created));

        Assert.Equal(CoverUploadStatus.Stored, await UploadAsync(Guid.CreateVersion7(), content, "image/webp"));

        var request = Assert.Single(Server.Requests);

        Assert.Equal("image/webp", request.ContentType);
        Assert.NotNull(request.Content);
        Assert.Equal(content, request.Content);
        JSInterop.VerifyNotInvoke(CoverClient.ScaleDownFunction);
    }

    /// <summary>
    /// A large file the browser cannot read as an image is refused without a request
    /// </summary>
    /// <param name="isException">Whether the function fails instead of returning nothing</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnreadableLargeImageIsRefused(bool isException)
    {
        var scaling = JSInterop.Setup<byte[]?>(CoverClient.ScaleDownFunction, _ => true);

        if (isException)
        {
            scaling.SetException(new JSException("The image cannot be scaled down."));
        }
        else
        {
            scaling.SetResult(null);
        }

        Assert.Null(await PrepareAsync(Guid.CreateVersion7(), CreateContent(CoverLimits.MaxImageSize + 1), "image/jpeg"));

        JSInterop.VerifyInvoke(CoverClient.ScaleDownFunction);
        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// A large file of a type that is not allowed is refused, even if the browser could convert it
    /// </summary>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData("image/gif")]
    [InlineData("image/svg+xml")]
    [InlineData("text/plain")]
    [InlineData("")]
    public async Task UnsupportedLargeFileIsRefused(string contentType)
    {
        Assert.Null(await PrepareAsync(Guid.CreateVersion7(), CreateContent(CoverLimits.MaxImageSize + 1), contentType));

        JSInterop.VerifyNotInvoke(CoverClient.ScaleDownFunction);
        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// A file that is too large for the memory of the browser is refused without scaling it down
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task TooLargeSourceIsRefused()
    {
        Assert.Null(await PrepareAsync(Guid.CreateVersion7(), CreateContent(CoverClient.MaxSourceSize + 1), "image/jpeg"));

        JSInterop.VerifyNotInvoke(CoverClient.ScaleDownFunction);
        Assert.Empty(Server.Requests);
    }

    /// <summary>
    /// Creates the content of a file, in which a missing or moved part would be noticed
    /// </summary>
    /// <param name="size">Size in bytes</param>
    /// <returns>The content</returns>
    private static byte[] CreateContent(int size)
    {
        var content = new byte[size];

        new Random(1).NextBytes(content);

        return content;
    }

    /// <summary>
    /// Uploads a small file
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <returns>The outcome</returns>
    private Task<CoverUploadStatus> UploadAsync(Guid id)
    {
        return UploadAsync(id, [1, 2, 3], "image/png");
    }

    /// <summary>
    /// Prepares and uploads a file
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="content">Content of the file</param>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns>The outcome</returns>
    private async Task<CoverUploadStatus> UploadAsync(Guid id, byte[] content, string contentType)
    {
        var cover = await PrepareAsync(id, content, contentType);

        Assert.NotNull(cover);
        Assert.Equal(id, cover.Id);
        Assert.Empty(Server.Requests);

        return await Services.GetRequiredService<CoverClient>().UploadAsync(cover);
    }

    /// <summary>
    /// Prepares a file
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="content">Content of the file</param>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns>The image, or <see langword="null"/> if the file cannot be used</returns>
    private async Task<CoverUpload?> PrepareAsync(Guid id, byte[] content, string contentType)
    {
        IBrowserFile? file = null;

        Render<InputFile>(parameters => parameters.Add(input => input.OnChange, arguments => file = arguments.File)).UploadFiles(InputFileContent.CreateFromBinary(content, "cover", contentType: contentType));

        Assert.NotNull(file);

        return await Services.GetRequiredService<CoverClient>().PrepareAsync(id, file);
    }

    #endregion // Methods
}