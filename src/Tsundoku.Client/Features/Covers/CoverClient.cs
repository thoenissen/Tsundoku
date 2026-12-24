using System.Net;
using System.Net.Http.Headers;

using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

using Tsundoku.Shared.Features.Covers;

namespace Tsundoku.Client.Features.Covers;

/// <summary>
/// Stores cover images on the server, so that a command can refer to them
/// </summary>
/// <remarks>
/// Pages may use this class, because storing an image does not change the collection: only the command that refers to the image does.
/// </remarks>
public sealed class CoverClient
{
    #region Constants

    /// <summary>
    /// Path of the covers
    /// </summary>
    private const string CoversPath = "api/covers";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public CoverClient(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Stores a file the user has chosen as cover
    /// </summary>
    /// <param name="id">Identifier (UUID v7) of the stored cover</param>
    /// <param name="file">File</param>
    /// <returns>The outcome</returns>
    public async Task<CoverUploadStatus> UploadAsync(Guid id, IBrowserFile file)
    {
        // Browsers report an empty content type for files they do not know.
        if (file.Size > CoverLimits.MaxImageSize
            || MediaTypeHeaderValue.TryParse(file.ContentType, out var contentType) == false)
        {
            return CoverUploadStatus.Refused;
        }

        // The browser finds the file through the input element, which is gone once the user has left the page. The file is therefore read
        // at once and sent from memory.
        var data = await ReadAsync(file);

        return data == null
                   ? CoverUploadStatus.Refused
                   : await SendAsync(id, data, contentType);
    }

    /// <summary>
    /// Reads a file into memory
    /// </summary>
    /// <param name="file">File</param>
    /// <returns>The content, or <see langword="null"/> if the file cannot be read</returns>
    private static async Task<byte[]?> ReadAsync(IBrowserFile file)
    {
        try
        {
            await using (var stream = file.OpenReadStream(CoverLimits.MaxImageSize))
            {
                using (var buffer = new MemoryStream())
                {
                    await stream.CopyToAsync(buffer);

                    return buffer.ToArray();
                }
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <summary>
    /// Sends an image to the server
    /// </summary>
    /// <param name="id">Identifier of the cover</param>
    /// <param name="data">Image</param>
    /// <param name="contentType">Content type of the image</param>
    /// <returns>The outcome</returns>
    private async Task<CoverUploadStatus> SendAsync(Guid id, byte[] data, MediaTypeHeaderValue contentType)
    {
        try
        {
            using (var content = new ByteArrayContent(data))
            {
                content.Headers.ContentType = contentType;

                using (var response = await _client.PutAsync($"{CoversPath}/{id}", content))
                {
                    return response.StatusCode switch
                           {
                               HttpStatusCode.Created or HttpStatusCode.NoContent => CoverUploadStatus.Stored,
                               HttpStatusCode.Conflict or HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnsupportedMediaType => CoverUploadStatus.Refused,
                               _ => CoverUploadStatus.Failed
                           };
                }
            }
        }
        catch (HttpRequestException)
        {
            return CoverUploadStatus.Failed;
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return CoverUploadStatus.Failed;
        }
    }

    #endregion // Methods
}