using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Tsundoku.Shared.Api;
using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Accesses the setup API of the server
/// </summary>
public sealed class SetupClient
{
    #region Constants

    /// <summary>
    /// Path of the setup API
    /// </summary>
    private const string Path = "api/setup";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Client of the server API
    /// </summary>
    private readonly HttpClient _client;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupClient"/> class
    /// </summary>
    /// <param name="client">Client of the server API</param>
    public SetupClient(HttpClient client)
    {
        _client = client;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the state of the setup
    /// </summary>
    /// <returns>The result of loading the state; the setup API answers <c>404</c> once the setup is complete</returns>
    public async Task<SetupStatusResult> GetStatusAsync()
    {
        try
        {
            using (var response = await _client.GetAsync(Path))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return StatusResult(SetupAvailability.AlreadyCompleted);
                }

                if (response.IsSuccessStatusCode == false)
                {
                    return StatusResult(SetupAvailability.Failed);
                }

                var status = await response.Content.ReadFromJsonAsync<SetupStatusResponse>();

                return status == null
                           ? StatusResult(SetupAvailability.Failed)
                           : new SetupStatusResult
                             {
                                 Availability = SetupAvailability.Available,
                                 Status = status
                             };
            }
        }
        catch (HttpRequestException)
        {
            return StatusResult(SetupAvailability.Failed);
        }
        catch (JsonException)
        {
            return StatusResult(SetupAvailability.Failed);
        }
        catch (NotSupportedException)
        {
            return StatusResult(SetupAvailability.Failed);
        }
    }

    /// <summary>
    /// Checks a setup token
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <returns>The result of the check</returns>
    public Task<SetupResult> VerifyTokenAsync(string? token)
    {
        return SendAsync(token, $"{Path}/token", null);
    }

    /// <summary>
    /// Stores the settings and ends the setup mode
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <param name="request">Entered settings</param>
    /// <returns>The result of the request</returns>
    public Task<SetupResult> CompleteAsync(string? token, SetupRequest request)
    {
        return SendAsync(token, Path, request);
    }

    /// <summary>
    /// Creates a result of loading the state without a state
    /// </summary>
    /// <param name="availability">Outcome of loading the state</param>
    /// <returns>The result</returns>
    private static SetupStatusResult StatusResult(SetupAvailability availability)
    {
        return new SetupStatusResult
               {
                   Availability = availability
               };
    }

    /// <summary>
    /// Creates the result of a request
    /// </summary>
    /// <param name="status">Outcome of the request</param>
    /// <param name="error">Reason of the rejection</param>
    /// <returns>The result</returns>
    private static SetupResult Result(SetupResultStatus status, SetupError? error = null)
    {
        return new SetupResult
               {
                   Status = status,
                   Error = error
               };
    }

    /// <summary>
    /// Reads the reason of a rejected request
    /// </summary>
    /// <param name="response">Response of the rejected request</param>
    /// <returns>The reason, or <see langword="null"/> if the response does not contain one</returns>
    private static async Task<SetupError?> ReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<SetupErrorResponse>();

            return error?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Posts a request with the setup token
    /// </summary>
    /// <param name="token">Entered setup token</param>
    /// <param name="path">Path of the endpoint</param>
    /// <param name="request">Body of the request, or <see langword="null"/> for an empty body</param>
    /// <returns>The result of the request</returns>
    private async Task<SetupResult> SendAsync(string? token, string path, SetupRequest? request)
    {
        using (var message = new HttpRequestMessage(HttpMethod.Post, path))
        {
            message.Headers.Add(ApiHeaders.SetupToken, token?.Trim() ?? string.Empty);

            if (request != null)
            {
                message.Content = JsonContent.Create(request);
            }

            try
            {
                using (var response = await _client.SendAsync(message))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        return Result(SetupResultStatus.Succeeded);
                    }

                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        return Result(SetupResultStatus.AlreadyCompleted);
                    }

                    var error = await ReadErrorAsync(response);

                    return error == null
                               ? Result(SetupResultStatus.Failed)
                               : Result(SetupResultStatus.Rejected, error);
                }
            }
            catch (HttpRequestException)
            {
                return Result(SetupResultStatus.Failed);
            }
        }
    }

    #endregion // Methods
}