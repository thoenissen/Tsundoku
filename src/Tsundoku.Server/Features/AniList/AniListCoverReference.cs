using System.Text.RegularExpressions;

using Tsundoku.Server.Infrastructure.Api;

namespace Tsundoku.Server.Features.AniList;

/// <summary>
/// Cover of a manga or light novel on AniList
/// </summary>
/// <remarks>
/// Clients only name the size and the file, and both are restricted to a plain format. The address on AniList is built from
/// them, so that no other address can be requested.
/// </remarks>
public sealed partial class AniListCoverReference
{
    #region Constants

    /// <summary>
    /// Address of the folder with the covers on AniList
    /// </summary>
    private const string SourceFolder = "https://s4.anilist.co/file/anilistcdn/media/manga/cover/";

    /// <summary>
    /// Path of the endpoint serving the covers
    /// </summary>
    private const string PathFolder = ApiPaths.AniListCovers + "/";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListCoverReference"/> class
    /// </summary>
    /// <param name="size">Size</param>
    /// <param name="fileName">File name</param>
    private AniListCoverReference(string size, string fileName)
    {
        Size = size;
        FileName = fileName;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Size, which is the name of the folder on AniList (<c>large</c> or <c>medium</c>)
    /// </summary>
    public string Size { get; }

    /// <summary>
    /// File name
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Address on AniList
    /// </summary>
    public Uri SourceUrl => new($"{SourceFolder}{Size}/{FileName}");

    /// <summary>
    /// Path of the application that serves the cover
    /// </summary>
    public string Path => $"{PathFolder}{Size}/{FileName}";

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Creates the reference of a size and a file name
    /// </summary>
    /// <param name="size">Size</param>
    /// <param name="fileName">File name</param>
    /// <returns>The reference, or <see langword="null"/> if the size is unknown or the file name has another format</returns>
    public static AniListCoverReference? TryCreate(string size, string fileName)
    {
        return size is "large" or "medium" && FileNamePattern().IsMatch(fileName)
                   ? new AniListCoverReference(size, fileName)
                   : null;
    }

    /// <summary>
    /// Creates the reference of an address returned by AniList
    /// </summary>
    /// <param name="url">Address</param>
    /// <returns>The reference, or <see langword="null"/> if it is not the address of a cover</returns>
    public static AniListCoverReference? TryParseSourceUrl(string? url)
    {
        return TryParse(url, SourceFolder);
    }

    /// <summary>
    /// Creates the reference of a <see cref="Path"/>
    /// </summary>
    /// <param name="path">Path</param>
    /// <returns>The reference, or <see langword="null"/> if it is not the path of a cover</returns>
    public static AniListCoverReference? TryParsePath(string? path)
    {
        return TryParse(path, PathFolder);
    }

    /// <summary>
    /// Creates the reference of an address that consists of a folder, the size and the file name
    /// </summary>
    /// <param name="address">Address</param>
    /// <param name="folder">Expected folder</param>
    /// <returns>The reference, or <see langword="null"/> if the address has another format</returns>
    private static AniListCoverReference? TryParse(string? address, string folder)
    {
        if (address == null
            || address.StartsWith(folder, StringComparison.Ordinal) == false)
        {
            return null;
        }

        return address[folder.Length..].Split('/') is [var size, var fileName]
                   ? TryCreate(size, fileName)
                   : null;
    }

    /// <summary>
    /// Format of a file name
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,100}\.[A-Za-z0-9]{1,5}\z", RegexOptions.CultureInvariant)]
    private static partial Regex FileNamePattern();

    #endregion // Methods
}