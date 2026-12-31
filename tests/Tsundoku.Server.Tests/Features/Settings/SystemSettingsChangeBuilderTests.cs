using Tsundoku.Server.Features.Settings;
using Tsundoku.Server.Infrastructure.Settings;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Server.Tests.Features.Settings;

/// <summary>
/// Tests the validation of edited system settings and the changes derived from them
/// </summary>
public sealed class SystemSettingsChangeBuilderTests
{
    #region Methods

    /// <summary>
    /// A request without values changes nothing
    /// </summary>
    [Fact]
    public void MissingValuesGiveNoChange()
    {
        AssertChanges(new UpdateSystemSettingsRequest(), CreateSettings("1", true, true));
    }

    /// <summary>
    /// Values that repeat the current ones change nothing
    /// </summary>
    [Fact]
    public void RepeatedValuesGiveNoChange()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = " 1 ",
                          TimeZone = " Europe/Berlin "
                      };

        AssertChanges(request, CreateSettings("1", true, true));
    }

    /// <summary>
    /// A new client is stored with trimmed values
    /// </summary>
    [Fact]
    public void AniListClientIsStored()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = " 2 ",
                          AniListClientSecret = " secret "
                      };

        AssertChanges(request,
                      CreateSettings(),
                      (SystemSettingKeys.AniListClientId, "2"),
                      (SystemSettingKeys.AniListClientSecret, "secret"));
    }

    /// <summary>
    /// A client ID that was not edited keeps the stored client
    /// </summary>
    [Fact]
    public void MissingClientIdKeepsAniListClient()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          TimeZone = "Asia/Tokyo"
                      };

        AssertChanges(request, CreateSettings("1", true), (SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"));
    }

    /// <summary>
    /// A blank client secret keeps the stored one, also if the client ID changes
    /// </summary>
    /// <param name="secret">Client secret of the request</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankClientSecretIsKept(string? secret)
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = "2",
                          AniListClientSecret = secret
                      };

        AssertChanges(request, CreateSettings("1", true), (SystemSettingKeys.AniListClientId, "2"));
    }

    /// <summary>
    /// A new client secret replaces the stored one of the current client
    /// </summary>
    [Fact]
    public void ClientSecretIsReplaced()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientSecret = "new"
                      };

        AssertChanges(request, CreateSettings("1", true), (SystemSettingKeys.AniListClientSecret, "new"));
    }

    /// <summary>
    /// Clearing the client ID removes the client secret as well, even if it is reported as missing because it cannot be decrypted
    /// </summary>
    /// <param name="clientId">Client ID of the request</param>
    /// <param name="hasSecret">Whether a client secret is reported</param>
    [Theory]
    [InlineData("", true)]
    [InlineData("  ", true)]
    [InlineData("", false)]
    public void ClearedClientIdRemovesAniListClient(string clientId, bool hasSecret)
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = clientId
                      };

        AssertChanges(request,
                      CreateSettings("1", hasSecret),
                      (SystemSettingKeys.AniListClientId, null),
                      (SystemSettingKeys.AniListClientSecret, null));
    }

    /// <summary>
    /// A client secret needs a client ID, whether the ID is cleared or was never entered
    /// </summary>
    /// <param name="currentId">Current client ID</param>
    /// <param name="clientId">Client ID of the request</param>
    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "")]
    [InlineData("1", "")]
    public void ClientSecretWithoutIdIsRejected(string? currentId, string? clientId)
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = clientId,
                          AniListClientSecret = "secret",
                          TimeZone = "Asia/Tokyo"
                      };

        AssertRejected(SystemSettingsError.MissingAniListClientId, request, CreateSettings(currentId, currentId != null));
    }

    /// <summary>
    /// A new client ID needs a client secret
    /// </summary>
    [Fact]
    public void ClientIdWithoutSecretIsRejected()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = "1",
                          GoogleBooksApiKey = "key"
                      };

        AssertRejected(SystemSettingsError.MissingAniListClientSecret, request, CreateSettings());
    }

    /// <summary>
    /// An incomplete stored client does not prevent other changes
    /// </summary>
    [Fact]
    public void IncompleteAniListClientDoesNotPreventOtherChanges()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = "1",
                          TimeZone = "Asia/Tokyo"
                      };

        AssertChanges(request, CreateSettings("1"), (SystemSettingKeys.GeneralTimeZone, "Asia/Tokyo"));
    }

    /// <summary>
    /// The API key is replaced by a new one, which wins over the removal, and removed by the flag alone
    /// </summary>
    /// <param name="apiKey">API key of the request</param>
    /// <param name="remove">Whether the request removes the API key</param>
    /// <param name="expected">Expected value of the change</param>
    [Theory]
    [InlineData(" new ", false, "new")]
    [InlineData("new", true, "new")]
    [InlineData(null, true, null)]
    [InlineData(" ", true, null)]
    public void GoogleBooksApiKeyIsReplacedOrRemoved(string? apiKey, bool remove, string? expected)
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          GoogleBooksApiKey = apiKey,
                          RemoveGoogleBooksApiKey = remove
                      };

        AssertChanges(request, CreateSettings(hasApiKey: true), (SystemSettingKeys.MetadataGoogleBooksApiKey, expected));
    }

    /// <summary>
    /// Only time zones of the list are accepted
    /// </summary>
    /// <param name="timeZone">Time zone of the request</param>
    [Theory]
    [InlineData("W. Europe Standard Time")]
    [InlineData("asia/tokyo")]
    [InlineData("Europe/Unknown")]
    [InlineData("")]
    [InlineData(" ")]
    public void UnknownTimeZoneIsRejected(string timeZone)
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          GoogleBooksApiKey = "key",
                          TimeZone = timeZone
                      };

        AssertRejected(SystemSettingsError.UnknownTimeZone, request, CreateSettings());
    }

    /// <summary>
    /// The current time zone is accepted even if it is not listed
    /// </summary>
    [Fact]
    public void UnlistedCurrentTimeZoneIsAccepted()
    {
        var current = new SystemSettingsResponse
                      {
                          AniListRedirectUrl = "https://app.example.com/api/anilist/callback",
                          HasAniListClientSecret = false,
                          HasGoogleBooksApiKey = false,
                          TimeZone = "Europe/Kiev",
                          TimeZones = ["Europe/Berlin"],
                          OverriddenSettings = []
                      };

        var request = new UpdateSystemSettingsRequest
                      {
                          TimeZone = "Europe/Kiev"
                      };

        AssertChanges(request, current);
    }

    /// <summary>
    /// New values of settings fixed by the server configuration are ignored, even if they are invalid
    /// </summary>
    [Fact]
    public void OverriddenValuesAreIgnored()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = "2",
                          AniListClientSecret = "secret",
                          GoogleBooksApiKey = "key",
                          TimeZone = "Europe/Unknown"
                      };

        AssertChanges(request, CreateSettings("1", true, true, Enum.GetValues<SystemSettingsField>()));
    }

    /// <summary>
    /// Settings fixed by the server configuration are not removed
    /// </summary>
    [Fact]
    public void OverriddenValuesAreNotRemoved()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = string.Empty,
                          RemoveGoogleBooksApiKey = true
                      };

        AssertChanges(request, CreateSettings("1", true, true, Enum.GetValues<SystemSettingsField>()));
        AssertChanges(request, CreateSettings("1", true, true, SystemSettingsField.AniListClientId, SystemSettingsField.GoogleBooksApiKey));
        AssertChanges(request,
                      CreateSettings("1", true, true, SystemSettingsField.AniListClientSecret, SystemSettingsField.GoogleBooksApiKey),
                      (SystemSettingKeys.AniListClientId, null));
    }

    /// <summary>
    /// A locked client ID is never reported as missing, because the user could not enter it
    /// </summary>
    [Fact]
    public void OverriddenClientIdIsNotReportedAsMissing()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = string.Empty,
                          AniListClientSecret = "secret"
                      };

        AssertChanges(request,
                      CreateSettings(string.Empty, false, false, SystemSettingsField.AniListClientId),
                      (SystemSettingKeys.AniListClientSecret, "secret"));
    }

    /// <summary>
    /// A locked client secret is never reported as missing, because the user could not enter it
    /// </summary>
    [Fact]
    public void OverriddenClientSecretIsNotReportedAsMissing()
    {
        var request = new UpdateSystemSettingsRequest
                      {
                          AniListClientId = "1"
                      };

        AssertChanges(request,
                      CreateSettings(null, false, false, SystemSettingsField.AniListClientSecret),
                      (SystemSettingKeys.AniListClientId, "1"));
    }

    /// <summary>
    /// Asserts that a request is accepted and results in exactly the expected changes
    /// </summary>
    /// <param name="request">Request</param>
    /// <param name="current">Settings that are currently in effect</param>
    /// <param name="expected">Expected keys and values</param>
    private static void AssertChanges(UpdateSystemSettingsRequest request, SystemSettingsResponse current, params (string Key, string? Value)[] expected)
    {
        Assert.Null(SystemSettingsChangeBuilder.Build(request, current, out var changes));
        Assert.Equal(expected, changes.Select(change => (change.Key, change.Value)));
        Assert.All(changes, change => Assert.Equal(SystemSettingKeys.IsSecret(change.Key), change.IsSecret));
    }

    /// <summary>
    /// Asserts that a request is rejected without any change
    /// </summary>
    /// <param name="error">Expected error</param>
    /// <param name="request">Request</param>
    /// <param name="current">Settings that are currently in effect</param>
    private static void AssertRejected(SystemSettingsError error, UpdateSystemSettingsRequest request, SystemSettingsResponse current)
    {
        Assert.Equal(error, SystemSettingsChangeBuilder.Build(request, current, out var changes));
        Assert.Empty(changes);
    }

    /// <summary>
    /// Creates settings with the time zone <c>Europe/Berlin</c>
    /// </summary>
    /// <param name="clientId">Client ID of AniList</param>
    /// <param name="hasSecret">Whether a client secret of AniList exists</param>
    /// <param name="hasApiKey">Whether an API key of Google Books exists</param>
    /// <param name="overridden">Settings fixed by the server configuration</param>
    /// <returns>The settings</returns>
    private static SystemSettingsResponse CreateSettings(string? clientId = null, bool hasSecret = false, bool hasApiKey = false, params SystemSettingsField[] overridden)
    {
        return new SystemSettingsResponse
               {
                   AniListRedirectUrl = "https://app.example.com/api/anilist/callback",
                   AniListClientId = clientId,
                   HasAniListClientSecret = hasSecret,
                   HasGoogleBooksApiKey = hasApiKey,
                   TimeZone = "Europe/Berlin",
                   TimeZones = TimeZoneCatalog.GetIds("Europe/Berlin"),
                   OverriddenSettings = overridden
               };
    }

    #endregion // Methods
}