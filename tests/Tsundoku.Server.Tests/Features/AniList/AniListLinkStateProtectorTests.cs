using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Server.Features.AniList;

namespace Tsundoku.Server.Tests.Features.AniList;

/// <summary>
/// Tests which returns from AniList are accepted
/// </summary>
public sealed class AniListLinkStateProtectorTests
{
    #region Constants

    /// <summary>
    /// Redirect URL sent to AniList
    /// </summary>
    private const string RedirectUrl = "https://app.example.com/api/anilist/callback";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Identifier of the user who starts the links
    /// </summary>
    private static readonly Guid _userId = Guid.CreateVersion7();

    /// <summary>
    /// Clock of the protector
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new();

    /// <summary>
    /// Protector under test
    /// </summary>
    private readonly AniListLinkStateProtector _protector;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="AniListLinkStateProtectorTests"/> class
    /// </summary>
    public AniListLinkStateProtectorTests()
    {
        _protector = new AniListLinkStateProtector(new EphemeralDataProtectionProvider(), _timeProvider);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The created value leads to the user and the redirect URL until the time is over
    /// </summary>
    [Fact]
    public void CreatedStateIsAccepted()
    {
        var link = _protector.Create(_userId, RedirectUrl);

        _timeProvider.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));

        var found = _protector.Find(_protector.Protect(link), link.State);

        Assert.NotNull(found);
        Assert.Equal((_userId, RedirectUrl), (found.UserId, found.RedirectUrl));
    }

    /// <summary>
    /// A link that was started 15 minutes ago is rejected
    /// </summary>
    [Fact]
    public void ExpiredLinkIsRejected()
    {
        var link = _protector.Create(_userId, RedirectUrl);
        var value = _protector.Protect(link);

        _timeProvider.Advance(TimeSpan.FromMinutes(15));

        Assert.Null(_protector.Find(value, link.State));
    }

    /// <summary>
    /// A value that does not belong to the pending link is rejected
    /// </summary>
    /// <param name="state">Returned value</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("other")]
    public void OtherStateIsRejected(string? state)
    {
        Assert.Null(_protector.Find(_protector.Protect(_protector.Create(_userId, RedirectUrl)), state));
    }

    /// <summary>
    /// The value of another link is rejected, and the values cannot be guessed from each other
    /// </summary>
    [Fact]
    public void StateOfOtherLinkIsRejected()
    {
        var first = _protector.Create(_userId, RedirectUrl);
        var second = _protector.Create(_userId, RedirectUrl);

        Assert.NotEqual(first.State, second.State);
        Assert.Null(_protector.Find(_protector.Protect(first), second.State));
    }

    /// <summary>
    /// A cookie that is missing or was not created by the application is rejected
    /// </summary>
    [Fact]
    public void ForeignCookieIsRejected()
    {
        var link = _protector.Create(_userId, RedirectUrl);
        var value = _protector.Protect(link);
        var middle = value.Length / 2;
        var modified = $"{value[..middle]}{(value[middle] == 'A' ? 'B' : 'A')}{value[(middle + 1)..]}";
        var foreign = new AniListLinkStateProtector(new EphemeralDataProtectionProvider(), _timeProvider).Protect(link);

        Assert.NotNull(_protector.Find(value, link.State));
        Assert.All([null, string.Empty, "invalid", modified, foreign], cookie => Assert.Null(_protector.Find(cookie, link.State)));
    }

    #endregion // Methods
}