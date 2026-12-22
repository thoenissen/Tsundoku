using System.Net.Http.Headers;

namespace Tsundoku.Server.Features.Covers;

/// <summary>
/// Validated content of a cover image
/// </summary>
public sealed class CoverImageContent
{
    #region Constants

    /// <summary>
    /// Media type of JPEG images
    /// </summary>
    private const string JpegContentType = "image/jpeg";

    /// <summary>
    /// Media type of PNG images
    /// </summary>
    private const string PngContentType = "image/png";

    /// <summary>
    /// Media type of WebP images
    /// </summary>
    private const string WebPContentType = "image/webp";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="CoverImageContent"/> class
    /// </summary>
    /// <param name="contentType">Media type</param>
    /// <param name="data">Content of the image file</param>
    private CoverImageContent(string contentType, byte[] data)
    {
        ContentType = contentType;
        Data = data;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Media type identified by the content, which can differ from the declared one
    /// </summary>
    public string ContentType { get; }

    /// <summary>
    /// Content of the image file
    /// </summary>
    public byte[] Data { get; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Validates an image file
    /// </summary>
    /// <param name="contentType">Declared media type; parameters are ignored</param>
    /// <param name="data">Content of the file</param>
    /// <returns>The validated image</returns>
    /// <exception cref="CoverImageException">The file is too large or no JPEG, PNG or WebP image</exception>
    /// <remarks>
    /// Covers are sent from the origin of the application, so the declaration of a client or another server is not trusted:
    /// the media type is taken from the signature of the content. SVG is not allowed, because it can contain scripts.
    /// </remarks>
    public static CoverImageContent Create(string? contentType, byte[] data)
    {
        if (data.Length > CoverExtensions.MaxImageSize)
        {
            throw new CoverImageException(CoverImageError.TooLarge, "The image is too large.");
        }

        if (IsAllowedContentType(contentType) == false)
        {
            throw new CoverImageException(CoverImageError.InvalidContentType, "The declared media type is not allowed.");
        }

        var detectedContentType = DetectContentType(data) ?? throw new CoverImageException(CoverImageError.InvalidContentType, "The content is no image of an allowed type.");

        return new CoverImageContent(detectedContentType, data);
    }

    /// <summary>
    /// Checks whether a declared media type is allowed
    /// </summary>
    /// <param name="contentType">Declared media type</param>
    /// <returns><see langword="true"/> if it is the media type of JPEG, PNG or WebP images</returns>
    private static bool IsAllowedContentType(string? contentType)
    {
        return MediaTypeHeaderValue.TryParse(contentType, out var header)
               && header.MediaType?.ToLowerInvariant() is JpegContentType or PngContentType or WebPContentType;
    }

    /// <summary>
    /// Identifies the media type by the signature a file starts with
    /// </summary>
    /// <param name="data">Content of the file</param>
    /// <returns>The media type, or <see langword="null"/> if the file is no JPEG, PNG or WebP image</returns>
    /// <remarks>
    /// WebP is a RIFF file like WAV and AVI, so the form type after the size of the file has to match as well.
    /// </remarks>
    private static string? DetectContentType(ReadOnlySpan<byte> data)
    {
        return data switch
               {
                   [0xFF, 0xD8, 0xFF, ..] => JpegContentType,
                   [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, ..] => PngContentType,
                   [(byte)'R', (byte)'I', (byte)'F', (byte)'F', _, _, _, _, (byte)'W', (byte)'E', (byte)'B', (byte)'P', ..] => WebPContentType,
                   _ => null
               };
    }

    #endregion // Methods
}