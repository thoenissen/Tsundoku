using Tsundoku.Server.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests which addresses <see cref="AniListCoverReference"/> accepts as covers of AniList
/// </summary>
public sealed class AniListCoverReferenceTests
{
    #region Constants

    /// <summary>
    /// Folder of the covers on AniList
    /// </summary>
    private const string Folder = "https://s4.anilist.co/file/anilistcdn/media/manga/cover/";

    #endregion // Constants

    #region Methods

    /// <summary>
    /// The address on AniList and the path of the application identify the same cover
    /// </summary>
    /// <param name="size">Size</param>
    /// <param name="fileName">File name</param>
    [Theory]
    [InlineData("large", "bx30002-Cul4OeN7bYtn.jpg")]
    [InlineData("medium", "45483.jpg")]
    [InlineData("large", "b_1.png")]
    public void CoverIsRecognized(string size, string fileName)
    {
        var fromUrl = AniListCoverReference.TryParseSourceUrl($"{Folder}{size}/{fileName}");

        Assert.NotNull(fromUrl);
        Assert.Equal(size, fromUrl.Size);
        Assert.Equal(fileName, fromUrl.FileName);
        Assert.Equal($"/api/anilist/covers/{size}/{fileName}", fromUrl.Path);

        var fromPath = AniListCoverReference.TryParsePath(fromUrl.Path);

        Assert.NotNull(fromPath);
        Assert.Equal($"{Folder}{size}/{fileName}", fromPath.SourceUrl.AbsoluteUri);
    }

    /// <summary>
    /// Every other address is rejected
    /// </summary>
    /// <param name="url">Address</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com/file/anilistcdn/media/manga/cover/large/1.jpg")]
    [InlineData("http://s4.anilist.co/file/anilistcdn/media/manga/cover/large/1.jpg")]
    [InlineData("https://s4.anilist.co.example.com/file/anilistcdn/media/manga/cover/large/1.jpg")]
    [InlineData("https://user@s4.anilist.co/file/anilistcdn/media/manga/cover/large/1.jpg")]
    [InlineData("https://s4.anilist.co@example.com/file/anilistcdn/media/manga/cover/large/1.jpg")]
    [InlineData("https://s4.anilist.co/file/anilistcdn/media/anime/cover/large/1.jpg")]
    [InlineData(Folder + "1.jpg")]
    [InlineData(Folder + "large/1.jpg?query=1")]
    [InlineData(Folder + "large/1.jpg#fragment")]
    [InlineData(Folder + "large/../1.jpg")]
    [InlineData(Folder + "large/sub/1.jpg")]
    public void OtherAddressIsRejected(string? url)
    {
        Assert.Null(AniListCoverReference.TryParseSourceUrl(url));
    }

    /// <summary>
    /// Only the paths of the covers are recognized
    /// </summary>
    /// <param name="path">Path</param>
    [Theory]
    [InlineData(null)]
    [InlineData("/api/covers/large/1.jpg")]
    [InlineData("/api/anilist/covers/1.jpg")]
    [InlineData("/api/anilist/covers/small/1.jpg")]
    public void OtherPathIsRejected(string? path)
    {
        Assert.Null(AniListCoverReference.TryParsePath(path));
    }

    /// <summary>
    /// Only known sizes and plain file names are accepted, so no other address can be built from them
    /// </summary>
    /// <param name="size">Size</param>
    /// <param name="fileName">File name</param>
    [Theory]
    [InlineData("small", "1.jpg")]
    [InlineData("Large", "1.jpg")]
    [InlineData("large", "")]
    [InlineData("large", "1")]
    [InlineData("large", "..")]
    [InlineData("large", "..%2F1.jpg")]
    [InlineData("large", "../1.jpg")]
    [InlineData("large", "a%2Fb.jpg")]
    [InlineData("large", "1.jpg\n")]
    [InlineData("large", "1.jpg?query=1")]
    public void OtherPartsAreRejected(string size, string fileName)
    {
        Assert.Null(AniListCoverReference.TryCreate(size, fileName));
    }

    /// <summary>
    /// The length of the file name is limited
    /// </summary>
    [Fact]
    public void OverlongFileNameIsRejected()
    {
        Assert.NotNull(AniListCoverReference.TryCreate("large", new string('a', 100) + ".jpg"));
        Assert.Null(AniListCoverReference.TryCreate("large", new string('a', 101) + ".jpg"));
    }

    #endregion // Methods
}