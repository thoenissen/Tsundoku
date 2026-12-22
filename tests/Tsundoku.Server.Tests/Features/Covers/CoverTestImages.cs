using System.Text;

namespace Tsundoku.Server.Tests.Features.Covers;

/// <summary>
/// Contents of image files, reduced to the signature of their type and some filler bytes
/// </summary>
public static class CoverTestImages
{
    #region Fields

    /// <summary>
    /// Signature of a JPEG file
    /// </summary>
    private static readonly byte[] _jpegSignature = [0xFF, 0xD8, 0xFF, 0xE0];

    /// <summary>
    /// Signature of a PNG file
    /// </summary>
    private static readonly byte[] _pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Creates the content of a JPEG file
    /// </summary>
    /// <param name="size">Size in bytes</param>
    /// <param name="filler">Value of the bytes after the signature</param>
    /// <returns>The content</returns>
    public static byte[] CreateJpeg(int size = 64, byte filler = 1)
    {
        return Create(_jpegSignature, size, filler);
    }

    /// <summary>
    /// Creates the content of a PNG file
    /// </summary>
    /// <returns>The content</returns>
    public static byte[] CreatePng()
    {
        return Create(_pngSignature, 64, 1);
    }

    /// <summary>
    /// Creates the content of a RIFF file
    /// </summary>
    /// <param name="form">Four characters that identify the kind of the file, for example <c>WEBP</c></param>
    /// <returns>The content</returns>
    public static byte[] CreateRiff(string form)
    {
        return Create([.. "RIFF"u8, 56, 0, 0, 0, .. Encoding.ASCII.GetBytes(form)], 64, 1);
    }

    /// <summary>
    /// Creates the content of a file
    /// </summary>
    /// <param name="signature">Signature the file starts with</param>
    /// <param name="size">Size in bytes</param>
    /// <param name="filler">Value of the bytes after the signature</param>
    /// <returns>The content</returns>
    private static byte[] Create(byte[] signature, int size, byte filler)
    {
        var data = new byte[size];

        Array.Fill(data, filler);
        signature.CopyTo(data, 0);

        return data;
    }

    #endregion // Methods
}