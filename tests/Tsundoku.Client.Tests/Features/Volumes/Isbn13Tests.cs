using Tsundoku.Shared.Features.Volumes;

namespace Tsundoku.Client.Tests.Features.Volumes;

/// <summary>
/// Tests the check of an ISBN-13
/// </summary>
public sealed class Isbn13Tests
{
    #region Methods

    /// <summary>
    /// Numbers with both prefixes and a matching check digit are valid
    /// </summary>
    /// <param name="isbn">ISBN</param>
    [Theory]
    [InlineData("9783551790019")]
    [InlineData("9791234567896")]
    public void ValidIsbnIsAccepted(string isbn)
    {
        Assert.True(Isbn13.IsValid(isbn));
    }

    /// <summary>
    /// Typing errors, other article numbers and separators are invalid
    /// </summary>
    /// <param name="isbn">ISBN</param>
    [Theory]
    [InlineData("9783551790018")]
    [InlineData("9783551970019")]
    [InlineData("4006381333931")]
    [InlineData("")]
    [InlineData("978355179001")]
    [InlineData("97835517900190")]
    [InlineData("978355179001X")]
    [InlineData("978355179001\u0669")]
    [InlineData("978-3-551-79001-9")]
    [InlineData("978-355179001")]
    public void InvalidIsbnIsRefused(string isbn)
    {
        Assert.False(Isbn13.IsValid(isbn));
    }

    #endregion // Methods
}