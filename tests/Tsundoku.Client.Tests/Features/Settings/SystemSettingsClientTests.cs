using System.Net;

using Microsoft.Extensions.DependencyInjection;

using Tsundoku.Client.Features.Settings;
using Tsundoku.Client.Features.Sync;
using Tsundoku.Client.Tests.Features.Sync;
using Tsundoku.Client.Tests.Infrastructure;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Tests.Features.Settings;

/// <summary>
/// Tests how the answers of the server are interpreted and when the collection is updated
/// </summary>
public sealed class SystemSettingsClientTests : ClientTestContext
{
    #region Properties

    /// <summary>
    /// Client under test
    /// </summary>
    private SystemSettingsClient Client => Services.GetRequiredService<SystemSettingsClient>();

    /// <summary>
    /// Store of the collection
    /// </summary>
    private CollectionStore Store => Services.GetRequiredService<CollectionStore>();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The settings of a successful answer are returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task SettingsAreReturned()
    {
        SystemSettingsTestData.Respond(Server, HttpMethod.Get, SystemSettingsTestData.CreateSettings("1", true, "UTC", SystemSettingsField.TimeZone));

        var result = await Client.GetAsync();

        Assert.Equal(SystemSettingsResultStatus.Succeeded, result.Status);
        Assert.NotNull(result.Settings);
        Assert.Equal("1", result.Settings.AniListClientId);
        Assert.True(result.Settings.HasAniListClientSecret);
        Assert.Equal([SystemSettingsField.TimeZone], result.Settings.OverriddenSettings);
    }

    /// <summary>
    /// The reason of a rejection is returned
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RejectionIsReturned()
    {
        SystemSettingsTestData.Reject(Server, SystemSettingsError.UnknownTimeZone);

        var result = await Client.SaveAsync(new UpdateSystemSettingsRequest());

        Assert.Equal(SystemSettingsResultStatus.Rejected, result.Status);
        Assert.Equal(SystemSettingsError.UnknownTimeZone, result.Error);
        Assert.Null(result.Settings);
    }

    /// <summary>
    /// An unexpected status code or body counts as a failure
    /// </summary>
    /// <param name="statusCode">Status code of the answer</param>
    /// <param name="body">Body of the answer</param>
    /// <param name="mediaType">Media type of the answer</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, "<html></html>", "text/html")]
    [InlineData(HttpStatusCode.OK, "null", "application/json")]
    [InlineData(HttpStatusCode.OK, "{}", "application/json")]
    [InlineData(HttpStatusCode.BadRequest, "", "application/json")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"Other"}""", "application/json")]
    [InlineData(HttpStatusCode.InternalServerError, "", "text/plain")]
    public async Task UnusableAnswerFails(HttpStatusCode statusCode, string body, string mediaType)
    {
        HttpResponseMessage Respond(HttpRequestMessage request)
        {
            return new HttpResponseMessage(statusCode)
                   {
                       Content = new StringContent(body, null, mediaType)
                   };
        }

        Server.Respond(HttpMethod.Get, SystemSettingsTestData.Path, Respond);
        Server.Respond(HttpMethod.Put, SystemSettingsTestData.Path, Respond);

        Assert.Equal(SystemSettingsResultStatus.Failed, (await Client.GetAsync()).Status);
        Assert.Equal(SystemSettingsResultStatus.Failed, (await Client.SaveAsync(new UpdateSystemSettingsRequest())).Status);
    }

    /// <summary>
    /// A missing answer and a timeout count as a failure
    /// </summary>
    /// <param name="isTimeout">Whether the request times out</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAnswerFails(bool isTimeout)
    {
        HttpResponseMessage Throw(HttpRequestMessage request)
        {
            throw isTimeout
                      ? new TaskCanceledException()
                      : new HttpRequestException("The server cannot be reached.");
        }

        Server.Respond(HttpMethod.Get, SystemSettingsTestData.Path, Throw);
        Server.Respond(HttpMethod.Put, SystemSettingsTestData.Path, Throw);

        Assert.Equal(SystemSettingsResultStatus.Failed, (await Client.GetAsync()).Status);
        Assert.Equal(SystemSettingsResultStatus.Failed, (await Client.SaveAsync(new UpdateSystemSettingsRequest())).Status);
    }

    /// <summary>
    /// A changed time zone reaches the collection with the save
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ChangedTimeZoneIsPulled()
    {
        await LoadCollectionAsync();

        Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChangesInTimeZone("Asia/Tokyo", 1));
        SystemSettingsTestData.Respond(Server, HttpMethod.Put, SystemSettingsTestData.CreateSettings(timeZone: "Asia/Tokyo"));

        var result = await Client.SaveAsync(new UpdateSystemSettingsRequest());

        Assert.Equal(SystemSettingsResultStatus.Succeeded, result.Status);
        Assert.Equal("Asia/Tokyo", Store.TimeZone);
    }

    /// <summary>
    /// Nothing is pulled if the time zone is the one of the collection, or if saving did not succeed
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task UnchangedTimeZoneIsNotPulled()
    {
        await LoadCollectionAsync();

        SystemSettingsTestData.Respond(Server, HttpMethod.Put, SystemSettingsTestData.CreateSettings());

        await Client.SaveAsync(new UpdateSystemSettingsRequest());

        SystemSettingsTestData.Reject(Server, SystemSettingsError.UnknownTimeZone);

        await Client.SaveAsync(new UpdateSystemSettingsRequest());

        Assert.Single(Server.Requests, request => request.Path == CollectionServerStub.ChangesPath);
    }

    /// <summary>
    /// The settings are saved even if the collection cannot be updated afterwards
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task FailedPullKeepsSuccess()
    {
        await LoadCollectionAsync();

        Server.Fail(HttpMethod.Get, CollectionServerStub.ChangesPath);
        SystemSettingsTestData.Respond(Server, HttpMethod.Put, SystemSettingsTestData.CreateSettings(timeZone: "Asia/Tokyo"));

        var result = await Client.SaveAsync(new UpdateSystemSettingsRequest());

        Assert.Equal(SystemSettingsResultStatus.Succeeded, result.Status);
        Assert.Equal("Asia/Tokyo", result.Settings?.TimeZone);
        Assert.Equal(SyncTestData.TimeZone, Store.TimeZone);
    }

    /// <summary>
    /// Loads an empty collection with the time zone <see cref="SyncTestData.TimeZone"/>
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task LoadCollectionAsync()
    {
        Server.Respond(HttpMethod.Get, CollectionServerStub.ChangesPath, HttpStatusCode.OK, SyncTestData.CreateChanges(1));

        Assert.True(await Services.GetRequiredService<SyncService>().PullAsync());
    }

    #endregion // Methods
}