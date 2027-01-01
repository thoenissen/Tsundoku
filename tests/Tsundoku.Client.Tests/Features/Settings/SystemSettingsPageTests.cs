using System.Net;
using System.Net.Http.Json;

using AngleSharp.Dom;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Infrastructure.Connectivity;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Tests.Features.Settings;

/// <summary>
/// Tests the system settings page
/// </summary>
public sealed class SystemSettingsPageTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// Selector of the client ID of AniList
    /// </summary>
    private const string ClientIdSelector = "#system-settings-anilist-client-id";

    /// <summary>
    /// Selector of the client secret of AniList
    /// </summary>
    private const string ClientSecretSelector = "#system-settings-anilist-client-secret";

    /// <summary>
    /// Selector of the API key of Google Books
    /// </summary>
    private const string ApiKeySelector = "#system-settings-google-books-api-key";

    /// <summary>
    /// Selector of the checkbox that removes the API key of Google Books
    /// </summary>
    private const string RemoveApiKeySelector = "#system-settings-remove-google-books-api-key";

    /// <summary>
    /// Selector of the time zone
    /// </summary>
    private const string TimeZoneSelector = "#system-settings-time-zone";

    /// <summary>
    /// Selector of the message about saved settings
    /// </summary>
    private const string SavedSelector = "#system-settings-saved";

    /// <summary>
    /// Hint of a setting fixed by the server configuration
    /// </summary>
    private const string OverriddenHint = "Set by the server configuration. It cannot be changed here.";

    /// <summary>
    /// Hint of a stored secret
    /// </summary>
    private const string StoredHint = "A value is stored. Leave the field empty to keep it.";

    /// <summary>
    /// Hint that Google Books needs the API key
    /// </summary>
    private const string GoogleBooksHint = "Google Books only returns results with an API key. Without one, the metadata lookup still works through the Deutsche Nationalbibliothek and Open Library.";

    /// <summary>
    /// Hint how to remove the AniList client
    /// </summary>
    private const string RemoveClientHint = "Clear this field to remove the client ID and the client secret.";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Settings stored on the stubbed server, which it returns when the page is loaded or saved
    /// </summary>
    private SystemSettingsResponse _settings = SystemSettingsTestData.CreateSettings();

    #endregion // Fields

    #region Methods

    /// <summary>
    /// The redirect URL to register at AniList is shown
    /// </summary>
    [Fact]
    public void RedirectUrlIsShown()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        Assert.Equal(SystemSettingsTestData.RedirectUrl, cut.Find("#system-settings-redirect-url").TextContent);
    }

    /// <summary>
    /// The current values and the time zones are shown, and secrets are only announced
    /// </summary>
    [Fact]
    public void CurrentValuesAreShown()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings("12345", true, "Asia/Tokyo"));

        Assert.Equal("12345", GetValue(cut, ClientIdSelector));
        Assert.Equal("Asia/Tokyo", GetValue(cut, TimeZoneSelector));
        Assert.Equal(["Asia/Tokyo", "Europe/Berlin", "UTC"], cut.FindAll($"{TimeZoneSelector} option").Select(option => option.TextContent));
        Assert.Equal(RemoveClientHint, GetHint(cut, ClientIdSelector));

        foreach (var selector in new[] { ClientSecretSelector, ApiKeySelector })
        {
            Assert.Equal(string.Empty, GetValue(cut, selector));
            Assert.Equal("password", cut.Find(selector).GetAttribute("type"));
            Assert.Equal("new-password", cut.Find(selector).GetAttribute("autocomplete"));
            Assert.Equal(StoredHint, GetHint(cut, selector));
        }
    }

    /// <summary>
    /// The field of the API key tells that Google Books needs it, after the hint about its state if there is one
    /// </summary>
    /// <param name="hasSecrets">Whether the API key is stored</param>
    /// <param name="isOverridden">Whether the API key is fixed by the server configuration</param>
    /// <param name="stateHint">Expected hint about the state of the field</param>
    [Theory]
    [InlineData(false, false, null)]
    [InlineData(true, false, StoredHint)]
    [InlineData(true, true, OverriddenHint)]
    public void GoogleBooksHintIsShown(bool hasSecrets, bool isOverridden, string? stateHint)
    {
        SystemSettingsField[] overridden = isOverridden
                                               ? [SystemSettingsField.GoogleBooksApiKey]
                                               : [];
        var cut = RenderPage(SystemSettingsTestData.CreateSettings(hasSecrets: hasSecrets, overridden: overridden));
        string[] expected = stateHint == null
                                ? [GoogleBooksHint]
                                : [stateHint, GoogleBooksHint];

        Assert.Equal(expected, cut.Find(ApiKeySelector).ParentElement?.QuerySelectorAll(".form__hint").Select(hint => hint.TextContent));
    }

    /// <summary>
    /// Without stored values there is nothing to keep or remove, so no hint mentions a stored value
    /// </summary>
    [Fact]
    public void MissingValuesHaveNoHints()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        Assert.Null(GetHint(cut, ClientIdSelector));
        Assert.Null(GetHint(cut, ClientSecretSelector));
        Assert.Equal(GoogleBooksHint, GetHint(cut, ApiKeySelector));
        Assert.Empty(cut.FindAll(RemoveApiKeySelector));
    }

    /// <summary>
    /// Values the user did not touch, or changed back, are not sent
    /// </summary>
    /// <param name="clientId">Loaded client ID</param>
    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    public void UntouchedValuesAreNotSent(string? clientId)
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings(clientId));

        cut.Find(ApiKeySelector).Change("key");

        var untouched = Save(cut);

        cut.Find(ClientIdSelector).Change("other");
        cut.Find(ClientIdSelector).Change($" {clientId} ");
        cut.Find(TimeZoneSelector).Change("UTC");
        cut.Find(TimeZoneSelector).Change("Europe/Berlin");
        cut.Find(ApiKeySelector).Change("key");

        var changedBack = Save(cut);

        foreach (var request in new[] { untouched, changedBack })
        {
            Assert.Null(request.AniListClientId);
            Assert.Null(request.AniListClientSecret);
            Assert.Null(request.TimeZone);
            Assert.Equal("key", request.GoogleBooksApiKey);
            Assert.False(request.RemoveGoogleBooksApiKey);
        }
    }

    /// <summary>
    /// A cleared client ID is sent as an empty text, which removes the client
    /// </summary>
    [Fact]
    public void ClearedClientIdIsSentEmpty()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings("12345", true));

        cut.Find(ClientIdSelector).Change(string.Empty);

        var request = Save(cut);

        Assert.Equal(string.Empty, request.AniListClientId);
        Assert.Null(request.AniListClientSecret);
    }

    /// <summary>
    /// A changed time zone is sent without the client ID
    /// </summary>
    [Fact]
    public void ChangedTimeZoneIsSentAlone()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings("12345", true));

        cut.Find(TimeZoneSelector).Change("UTC");

        var request = Save(cut);

        Assert.Equal("UTC", request.TimeZone);
        Assert.Null(request.AniListClientId);
        Assert.Null(request.GoogleBooksApiKey);
    }

    /// <summary>
    /// A new client secret is sent together with the client ID the user sees, because both form a pair
    /// </summary>
    [Fact]
    public void ClientSecretIsSentWithClientId()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings("12345", true));

        cut.Find(ClientSecretSelector).Change("secret");

        var request = Save(cut);

        Assert.Equal("12345", request.AniListClientId);
        Assert.Equal("secret", request.AniListClientSecret);
        Assert.Null(request.TimeZone);
    }

    /// <summary>
    /// The checkbox removes the stored API key
    /// </summary>
    [Fact]
    public void GoogleBooksApiKeyCanBeRemoved()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings(hasSecrets: true));

        Assert.False(cut.Find(RemoveApiKeySelector).HasAttribute("checked"));

        cut.Find(RemoveApiKeySelector).Change(true);

        Assert.Empty(SystemSettingsTestData.GetSavedSettings(Server));

        var request = Save(cut);

        Assert.True(request.RemoveGoogleBooksApiKey);
        Assert.Null(request.GoogleBooksApiKey);
        Assert.False(cut.Find(RemoveApiKeySelector).HasAttribute("checked"));
    }

    /// <summary>
    /// After saving, the page reports the success, forgets the secrets and compares with the returned values
    /// </summary>
    [Fact]
    public void ReturnedValuesAreNewBasis()
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        cut.Find(ClientIdSelector).Change("1");
        cut.Find(ClientSecretSelector).Change("secret");
        cut.Find(ApiKeySelector).Change("key");
        cut.Find(TimeZoneSelector).Change("UTC");

        _settings = SystemSettingsTestData.CreateSettings("1", true, "UTC");

        SystemSettingsTestData.Respond(Server, HttpMethod.Put, _settings);
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal("The settings have been saved.", cut.Find(SavedSelector).TextContent));
        Assert.Equal("status", cut.Find(SavedSelector).GetAttribute("role"));
        Assert.Equal("1", GetValue(cut, ClientIdSelector));
        Assert.Equal("UTC", GetValue(cut, TimeZoneSelector));
        Assert.Equal(string.Empty, GetValue(cut, ClientSecretSelector));
        Assert.Equal(string.Empty, GetValue(cut, ApiKeySelector));
        Assert.Equal(StoredHint, GetHint(cut, ClientSecretSelector));

        var request = Save(cut);

        Assert.Equal((null, null, null, null),
                     (request.AniListClientId, request.AniListClientSecret, request.GoogleBooksApiKey, request.TimeZone));
    }

    /// <summary>
    /// A rejection is explained and keeps the input
    /// </summary>
    /// <param name="error">Reason of the rejection</param>
    /// <param name="expected">Expected text</param>
    [Theory]
    [InlineData(SystemSettingsError.MissingAniListClientId, "Enter the client ID of AniList.")]
    [InlineData(SystemSettingsError.MissingAniListClientSecret, "Enter the client secret of AniList.")]
    [InlineData(SystemSettingsError.UnknownTimeZone, "Select a time zone from the list.")]
    public void RejectionKeepsInput(SystemSettingsError error, string expected)
    {
        SystemSettingsTestData.Reject(Server, error);

        AssertInputIsKept(expected);
    }

    /// <summary>
    /// A failed request is explained and keeps the input
    /// </summary>
    [Fact]
    public void FailureKeepsInput()
    {
        Server.Fail(HttpMethod.Put, SystemSettingsTestData.Path);

        AssertInputIsKept("The settings could not be saved. Please try again.");
    }

    /// <summary>
    /// The form cannot be changed or submitted again while it is being saved
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FormIsLockedWhileSaving()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        Server.RespondAsync(HttpMethod.Put, SystemSettingsTestData.Path, _ => answer.Task);

        var saving = cut.Find("form").SubmitAsync();

        cut.WaitForAssertion(() => Assert.True(cut.Find("fieldset").HasAttribute("disabled")));
        await cut.Find("form").SubmitAsync();

        Assert.Single(SystemSettingsTestData.GetSavedSettings(Server));

        answer.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
                         {
                             Content = JsonContent.Create(SystemSettingsTestData.CreateSettings())
                         });

        await saving;

        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// A failure to load is reported and can be retried
    /// </summary>
    [Fact]
    public void LoadFailureCanBeRetried()
    {
        Server.Fail(HttpMethod.Get, SystemSettingsTestData.Path);

        var cut = Render<SystemSettingsPage>();

        cut.WaitForAssertion(() => Assert.Equal("The settings could not be loaded. Please try again.", cut.Find("[role=alert]").TextContent));
        Assert.Empty(cut.FindAll("form"));

        SystemSettingsTestData.Respond(Server, HttpMethod.Get, SystemSettingsTestData.CreateSettings("12345"));
        cut.Find("button").Click();

        cut.WaitForElement(ClientIdSelector);
        Assert.Empty(cut.FindAll("[role=alert]"));
    }

    /// <summary>
    /// While offline nothing is loaded, and the page catches up when the connection returns
    /// </summary>
    [Fact]
    public void SettingsAreLoadedAfterReconnecting()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();

        SystemSettingsTestData.Respond(Server, HttpMethod.Get, SystemSettingsTestData.CreateSettings("12345"));
        connectivity.OnConnectivityChanged(false);

        var cut = Render<SystemSettingsPage>();

        Assert.Contains("You are offline", cut.Find(".callout").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll("form"));
        Assert.Empty(Server.Requests);

        connectivity.OnConnectivityChanged(true);

        cut.WaitForElement(ClientIdSelector);
        Assert.DoesNotContain("You are offline", cut.Markup, StringComparison.Ordinal);
        Assert.False(cut.Find("fieldset").HasAttribute("disabled"));
    }

    /// <summary>
    /// While offline the form is disabled and keeps the input
    /// </summary>
    [Fact]
    public void FormIsDisabledWhileOffline()
    {
        var connectivity = Services.GetRequiredService<ConnectivityService>();
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        cut.Find(ClientIdSelector).Change("1");
        connectivity.OnConnectivityChanged(false);

        cut.WaitForAssertion(() => Assert.True(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Contains("You are offline", cut.Markup, StringComparison.Ordinal);

        cut.Find("form").Submit();

        Assert.Empty(SystemSettingsTestData.GetSavedSettings(Server));

        connectivity.OnConnectivityChanged(true);

        cut.WaitForAssertion(() => Assert.False(cut.Find("fieldset").HasAttribute("disabled")));
        Assert.Equal("1", GetValue(cut, ClientIdSelector));
        Assert.Single(Server.Requests);
    }

    /// <summary>
    /// A setting fixed by the server configuration is locked and explains why, while the other settings stay editable
    /// </summary>
    /// <param name="field">Setting</param>
    /// <param name="selector">Selector of its control</param>
    [Theory]
    [InlineData(SystemSettingsField.AniListClientId, ClientIdSelector)]
    [InlineData(SystemSettingsField.AniListClientSecret, ClientSecretSelector)]
    [InlineData(SystemSettingsField.GoogleBooksApiKey, ApiKeySelector)]
    [InlineData(SystemSettingsField.TimeZone, TimeZoneSelector)]
    public void OverriddenSettingIsLocked(SystemSettingsField field, string selector)
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings("12345", true, "UTC", field));

        foreach (var control in new[] { ClientIdSelector, ClientSecretSelector, ApiKeySelector, TimeZoneSelector })
        {
            Assert.Equal(control == selector, cut.Find(control).HasAttribute("disabled"));
            Assert.Equal(control == selector, GetHint(cut, control) == OverriddenHint);
        }

        Assert.Equal("12345", GetValue(cut, ClientIdSelector));
        Assert.Equal("UTC", GetValue(cut, TimeZoneSelector));
        Assert.Equal(field != SystemSettingsField.GoogleBooksApiKey, cut.FindAll(RemoveApiKeySelector).Count == 1);

        // Clearing the client ID only removes both values if none of them is fixed.
        Assert.Equal(field is SystemSettingsField.GoogleBooksApiKey or SystemSettingsField.TimeZone,
                     cut.Markup.Contains(RemoveClientHint, StringComparison.Ordinal));
    }

    /// <summary>
    /// Gets the current value of an input or a list
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the control</param>
    /// <returns>The value; empty if the control has none</returns>
    private static string GetValue(IRenderedComponent<SystemSettingsPage> cut, string selector)
    {
        return cut.Find(selector).GetAttribute("value") ?? string.Empty;
    }

    /// <summary>
    /// Gets the hint below a control
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <param name="selector">Selector of the control</param>
    /// <returns>The hint, or <see langword="null"/> if there is none</returns>
    private static string? GetHint(IRenderedComponent<SystemSettingsPage> cut, string selector)
    {
        return cut.Find(selector)
                  .ParentElement
                  ?.QuerySelector(".form__hint")
                  ?.TextContent;
    }

    /// <summary>
    /// Submits edited values the stubbed server does not accept, and asserts that the problem is explained and nothing is lost
    /// </summary>
    /// <param name="expected">Expected explanation</param>
    private void AssertInputIsKept(string expected)
    {
        var cut = RenderPage(SystemSettingsTestData.CreateSettings());

        cut.Find(ClientIdSelector).Change("1");
        cut.Find(ClientSecretSelector).Change("secret");
        cut.Find(TimeZoneSelector).Change("UTC");
        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(expected, cut.Find("[role=alert]").TextContent));
        Assert.Empty(cut.FindAll(SavedSelector));
        Assert.Equal("1", GetValue(cut, ClientIdSelector));
        Assert.Equal("secret", GetValue(cut, ClientSecretSelector));
        Assert.Equal("UTC", GetValue(cut, TimeZoneSelector));

        cut.Find("form").Submit();

        cut.WaitForAssertion(() => Assert.Equal(2, SystemSettingsTestData.GetSavedSettings(Server).Count));

        var request = SystemSettingsTestData.GetSavedSettings(Server)[^1];

        Assert.Equal(("1", "secret", "UTC"), (request.AniListClientId, request.AniListClientSecret, request.TimeZone));
    }

    /// <summary>
    /// Renders the page and waits for its form
    /// </summary>
    /// <param name="settings">Settings returned by the server</param>
    /// <returns>The rendered page</returns>
    private IRenderedComponent<SystemSettingsPage> RenderPage(SystemSettingsResponse settings)
    {
        _settings = settings;

        SystemSettingsTestData.Respond(Server, HttpMethod.Get, settings);

        var cut = Render<SystemSettingsPage>();

        cut.WaitForElement("form");

        return cut;
    }

    /// <summary>
    /// Saves the page with a server that accepts the values and returns <see cref="_settings"/>
    /// </summary>
    /// <param name="cut">Rendered page</param>
    /// <returns>The sent values</returns>
    private UpdateSystemSettingsRequest Save(IRenderedComponent<SystemSettingsPage> cut)
    {
        var count = SystemSettingsTestData.GetSavedSettings(Server).Count;

        SystemSettingsTestData.Respond(Server, HttpMethod.Put, _settings);

        cut.Find("form").Submit();
        cut.WaitForElement(SavedSelector);

        var requests = SystemSettingsTestData.GetSavedSettings(Server);

        Assert.Equal(count + 1, requests.Count);

        return requests[^1];
    }

    #endregion // Methods
}