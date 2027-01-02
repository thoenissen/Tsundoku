using Microsoft.JSInterop;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// JavaScript runtime that only offers the module of the local store
/// </summary>
public sealed class StorageJSRuntime : IJSRuntime, IJSObjectReference
{
    #region Fields

    /// <summary>
    /// Data of the module
    /// </summary>
    private readonly DeviceStorage _storage;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="StorageJSRuntime"/> class
    /// </summary>
    /// <param name="storage">Data of the module</param>
    public StorageJSRuntime(DeviceStorage storage)
    {
        _storage = storage;
    }

    #endregion // Constructor

    #region IJSRuntime

    /// <inheritdoc cref="IJSRuntime.InvokeAsync{TValue}(string, object[])"/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
    {
        return identifier == "import"
                   ? ValueTask.FromResult((TValue)(object)this)
                   : _storage.CallAsync<TValue>(identifier, args);
    }

    /// <inheritdoc cref="IJSRuntime.InvokeAsync{TValue}(string, CancellationToken, object[])"/>
    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
        return identifier == "import"
                   ? ValueTask.FromResult((TValue)(object)this)
                   : _storage.CallAsync<TValue>(identifier, args);
    }

    #endregion // IJSRuntime

    #region IAsyncDisposable

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    #endregion // IAsyncDisposable
}