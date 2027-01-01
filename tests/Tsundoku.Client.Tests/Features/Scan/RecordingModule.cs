using Microsoft.JSInterop;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// JavaScript module that records the called functions, for an import whose end a test decides
/// </summary>
public sealed class RecordingModule : IJSObjectReference
{
    #region Properties

    /// <summary>
    /// Names of the called functions in their order
    /// </summary>
    public List<string> Calls { get; } = [];

    #endregion // Properties

    #region IJSObjectReference

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        Calls.Add(identifier);

        return ValueTask.FromResult<TValue>(default!);
    }

    /// <inheritdoc/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        Calls.Add(identifier);

        return ValueTask.FromResult<TValue>(default!);
    }

    #endregion // IJSObjectReference

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}