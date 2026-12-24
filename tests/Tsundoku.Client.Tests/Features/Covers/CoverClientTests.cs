using System.Net;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Covers;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Covers;

/// <summary>
/// Tests how the answers to the upload of a cover are interpreted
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
    /// The status code tells whether the cover is stored, cannot be stored, or whether this is unknown
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="expected">Expected outcome</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.Created, CoverUploadStatus.Stored)]
    [InlineData(HttpStatusCode.NoContent, CoverUploadStatus.Stored)]
    [InlineData(HttpStatusCode.Conflict, CoverUploadStatus.Refused)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, CoverUploadStatus.Refused)]
    [InlineData(HttpStatusCode.UnsupportedMediaType, CoverUploadStatus.Refused)]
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
    /// Uploads a small file
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <returns>The outcome</returns>
    private async Task<CoverUploadStatus> UploadAsync(Guid id)
    {
        IBrowserFile? file = null;

        Render<InputFile>(parameters => parameters.Add(input => input.OnChange, arguments => file = arguments.File)).UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "cover.png", contentType: "image/png"));

        Assert.NotNull(file);

        return await Services.GetRequiredService<CoverClient>().UploadAsync(id, file);
    }

    #endregion // Methods
}