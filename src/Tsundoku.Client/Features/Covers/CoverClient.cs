using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;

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
    /// JavaScript function that scales an image down
    /// </summary>
    public const string ScaleDownFunction = "tsundoku.covers.scaleDown";

    /// <summary>
    /// Maximum size of a file in bytes that is scaled down. It bounds the memory the browser needs, because the file is held there.
    /// </summary>
    public const int MaxSourceSize = 50 * 1024 * 1024;

    /// <summary>
    /// Maximum length in pixels of the edges of an image that was scaled down
    /// </summary>
    public const int MaxScaledLength = 1600;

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

    /// <summary>
    /// JavaScript runtime
    /// </summary>
    private readonly IJSRuntime _jsRuntime;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    /// <param name="jsRuntime">JavaScript runtime</param>
    public CoverClient(HttpClient client, IJSRuntime jsRuntime)
    {
        _client = client;
        _jsRuntime = jsRuntime;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Stores a file the user has chosen as cover. An image above the limit of the server is scaled down first, every other one is sent unchanged.
    /// </summary>
    /// <param name="id">Identifier (UUID v7) of the stored cover</param>
    /// <param name="file">File</param>
    /// <returns>The outcome</returns>
    public async Task<CoverUploadStatus> UploadAsync(Guid id, IBrowserFile file)
    {
        // Browsers report an empty content type for files they do not know.
        if (MediaTypeHeaderValue.TryParse(file.ContentType, out var contentType) == false)
        {
            return CoverUploadStatus.Refused;
        }

        var isScalingRequired = file.Size > CoverLimits.MaxImageSize;

        // The browser could also convert images of other types, but these are not allowed, whatever their size is.
        if (isScalingRequired
            && (file.Size > MaxSourceSize || IsScalable(contentType) == false))
        {
            return CoverUploadStatus.Refused;
        }

        // The browser finds the file through the input element, which is gone once the user has left the page. The file is therefore read
        // at once, and scaled down and sent from memory.
        var data = await ReadAsync(file);

        if (isScalingRequired && data != null)
        {
            data = await ScaleDownAsync(data, contentType);
            contentType = new MediaTypeHeaderValue(MediaTypeNames.Image.Jpeg);
        }

        return data == null
                   ? CoverUploadStatus.Refused
                   : await SendAsync(id, data, contentType);
    }

    /// <summary>
    /// Determines whether a large file is scaled down, which applies to the types the server accepts
    /// </summary>
    /// <param name="contentType">Content type reported by the browser</param>
    /// <returns><see langword="true"/> if the file is scaled down</returns>
    private static bool IsScalable(MediaTypeHeaderValue contentType)
    {
        return contentType.MediaType?.ToLowerInvariant() is MediaTypeNames.Image.Jpeg or MediaTypeNames.Image.Png or MediaTypeNames.Image.Webp;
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
            // The content is copied in small parts into an array of the final size, so that a large file is in memory only once.
            var data = new byte[file.Size];

            await using (var stream = file.OpenReadStream(MaxSourceSize))
            {
                using (var buffer = new MemoryStream(data))
                {
                    await stream.CopyToAsync(buffer);

                    return buffer.Position == data.Length
                               ? data
                               : null;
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
    /// Lets the browser scale an image down
    /// </summary>
    /// <param name="data">Image</param>
    /// <param name="contentType">Content type of the image</param>
    /// <returns>The scaled image as JPEG, or <see langword="null"/> if the browser cannot read the data as an image</returns>
    private async Task<byte[]?> ScaleDownAsync(byte[] data, MediaTypeHeaderValue contentType)
    {
        try
        {
            return await _jsRuntime.InvokeAsync<byte[]?>(ScaleDownFunction, data, contentType.MediaType, MaxScaledLength);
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