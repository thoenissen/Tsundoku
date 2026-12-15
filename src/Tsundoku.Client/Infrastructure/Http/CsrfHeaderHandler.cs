using Tsundoku.Shared.Api;

namespace Tsundoku.Client.Infrastructure.Http;

/// <summary>
/// Adds the anti-CSRF header the server requires on every API request
/// </summary>
public sealed class CsrfHeaderHandler : DelegatingHandler
{
    #region HttpMessageHandler

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(ApiHeaders.Csrf);
        request.Headers.Add(ApiHeaders.Csrf, ApiHeaders.CsrfValue);

        return base.SendAsync(request, cancellationToken);
    }

    #endregion // HttpMessageHandler
}