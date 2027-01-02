using Microsoft.JSInterop;

namespace Tsundoku.Server.Tests.Infrastructure;

/// <summary>
/// JavaScript runtime of a client without a browser, in which every call fails
/// </summary>
public sealed class NoStorageJSRuntime : IJSRuntime
{
    #region IJSRuntime

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        throw new JSException("There is no browser.");
    }

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        throw new JSException("There is no browser.");
    }

    #endregion // IJSRuntime
}