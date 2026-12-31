using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Client.Features.Sync;
using Tsundoku.Shared.Features.Settings;

namespace Tsundoku.Client.Features.Settings;

/// <summary>
/// Loads and saves the system settings, which are only available online and not part of the collection
/// </summary>
public sealed class SystemSettingsClient
{
    #region Constants

    /// <summary>
    /// Path of the system settings
    /// </summary>
    private const string Path = "api/settings/system";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Store holding the time zone used by the pages
    /// </summary>
    private readonly CollectionStore _store;

    /// <summary>
    /// Loads a changed time zone into the store
    /// </summary>
    private readonly SyncService _syncService;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SystemSettingsClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    /// <param name="store">Store holding the time zone used by the pages</param>
    /// <param name="syncService">Loads a changed time zone into the store</param>
    public SystemSettingsClient(HttpClient client, CollectionStore store, SyncService syncService)
    {
        _client = client;
        _store = store;
        _syncService = syncService;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Loads the settings that are currently in effect
    /// </summary>
    /// <returns>The result with the settings</returns>
    public Task<SystemSettingsResult> GetAsync()
    {
        return SendAsync(() => _client.GetAsync(Path));
    }

    /// <summary>
    /// Saves edited settings and applies a changed time zone to the collection
    /// </summary>
    /// <param name="request">Edited settings</param>
    /// <returns>The result with the settings in effect after the change</returns>
    /// <remarks>
    /// If the time zone cannot be loaded into the collection, saving still succeeds; the next synchronization catches up.
    /// </remarks>
    public async Task<SystemSettingsResult> SaveAsync(UpdateSystemSettingsRequest request)
    {
        var result = await SendAsync(() => _client.PutAsJsonAsync(Path, request));

        if (result.Settings != null && result.Settings.TimeZone != _store.TimeZone)
        {
            await _syncService.PullAsync();
        }

        return result;
    }

    /// <summary>
    /// Creates a result without settings
    /// </summary>
    /// <param name="status">Outcome of the request</param>
    /// <param name="error">Reason of the rejection</param>
    /// <returns>The result</returns>
    private static SystemSettingsResult CreateResult(SystemSettingsResultStatus status, SystemSettingsError? error = null)
    {
        return new SystemSettingsResult
               {
                   Status = status,
                   Error = error
               };
    }

    /// <summary>
    /// Reads the result of a request
    /// </summary>
    /// <param name="response">Response of the server</param>
    /// <returns>The result</returns>
    private static async Task<SystemSettingsResult> ReadResultAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            var settings = await response.Content.ReadFromJsonAsync<SystemSettingsResponse>();

            return settings == null
                       ? CreateResult(SystemSettingsResultStatus.Failed)
                       : new SystemSettingsResult
                         {
                             Status = SystemSettingsResultStatus.Succeeded,
                             Settings = settings
                         };
        }

        if (response.StatusCode == HttpStatusCode.BadRequest
            && await response.Content.ReadFromJsonAsync<SystemSettingsErrorResponse>() is { } rejection)
        {
            return CreateResult(SystemSettingsResultStatus.Rejected, rejection.Error);
        }

        return CreateResult(SystemSettingsResultStatus.Failed);
    }

    /// <summary>
    /// Sends a request
    /// </summary>
    /// <param name="send">Sends the request</param>
    /// <returns>The result</returns>
    private static async Task<SystemSettingsResult> SendAsync(Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            using (var response = await send())
            {
                return await ReadResultAsync(response);
            }
        }
        catch (HttpRequestException)
        {
            return CreateResult(SystemSettingsResultStatus.Failed);
        }
        catch (OperationCanceledException)
        {
            // The timeout of the client cancels the request.
            return CreateResult(SystemSettingsResultStatus.Failed);
        }
        catch (JsonException)
        {
            return CreateResult(SystemSettingsResultStatus.Failed);
        }
        catch (NotSupportedException)
        {
            return CreateResult(SystemSettingsResultStatus.Failed);
        }
    }

    #endregion // Methods
}