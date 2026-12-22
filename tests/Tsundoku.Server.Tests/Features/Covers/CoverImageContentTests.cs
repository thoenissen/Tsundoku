using System.Text;

using Tsundoku.Server.Features.Covers;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Tests the validation of <see cref="CoverImageContent"/>
/// </summary>
public sealed class CoverImageContentTests
{
    #region Properties

    /// <summary>
    /// Accepted images: declared media type, content and expected media type
    /// </summary>
    public static TheoryData<string, byte[], string> AcceptedImages => new()
                                                                       {
                                                                           { "image/jpeg", CoverTestImages.CreateJpeg(), "image/jpeg" },
                                                                           { "image/png", CoverTestImages.CreatePng(), "image/png" },
                                                                           { "image/webp", CoverTestImages.CreateRiff("WEBP"), "image/webp" },
                                                                           { "IMAGE/JPEG; charset=binary", CoverTestImages.CreateJpeg(), "image/jpeg" },
                                                                           { "image/jpeg", CoverTestImages.CreatePng(), "image/png" }
                                                                       };

    /// <summary>
    /// Rejected images: declared media type and content
    /// </summary>
    public static TheoryData<string?, byte[]> RejectedImages => new()
                                                                {
                                                                    { "text/html", CoverTestImages.CreateJpeg() },
                                                                    { "image/svg+xml", Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>") },
                                                                    { "image/gif", Encoding.ASCII.GetBytes("GIF89a") },
                                                                    { null, CoverTestImages.CreateJpeg() },
                                                                    { "invalid", CoverTestImages.CreateJpeg() },
                                                                    { "image/png", Encoding.UTF8.GetBytes("<html></html>") },
                                                                    { "image/webp", CoverTestImages.CreateRiff("WAVE") },
                                                                    { "image/webp", Encoding.ASCII.GetBytes("RIFF") },
                                                                    { "image/jpeg", [] }
                                                                };

    #endregion // Properties

    #region Methods

    /// <summary>
    /// JPEG, PNG and WebP images are accepted with the media type their content identifies
    /// </summary>
    /// <param name="contentType">Declared media type</param>
    /// <param name="data">Content of the file</param>
    /// <param name="expected">Expected media type</param>
    [Theory]
    [MemberData(nameof(AcceptedImages))]
    public void ImageIsAccepted(string contentType, byte[] data, string expected)
    {
        var content = CoverImageContent.Create(contentType, data);

        Assert.Equal(expected, content.ContentType);
        Assert.Equal(data, content.Data);
    }

    /// <summary>
    /// Files of another type are rejected, whether the declaration or the content reveals it
    /// </summary>
    /// <param name="contentType">Declared media type</param>
    /// <param name="data">Content of the file</param>
    [Theory]
    [MemberData(nameof(RejectedImages))]
    public void OtherTypeIsRejected(string? contentType, byte[] data)
    {
        var exception = Assert.Throws<CoverImageException>(() => CoverImageContent.Create(contentType, data));

        Assert.Equal(CoverImageError.InvalidContentType, exception.Error);
    }

    /// <summary>
    /// An image may be exactly as large as the limit, but not larger
    /// </summary>
    [Fact]
    public void SizeIsLimited()
    {
        var content = CoverImageContent.Create("image/jpeg", CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize));

        Assert.Equal(CoverExtensions.MaxImageSize, content.Data.Length);

        var exception = Assert.Throws<CoverImageException>(() => CoverImageContent.Create("image/jpeg", CoverTestImages.CreateJpeg(CoverExtensions.MaxImageSize + 1)));

        Assert.Equal(CoverImageError.TooLarge, exception.Error);
    }

    #endregion // Methods
}