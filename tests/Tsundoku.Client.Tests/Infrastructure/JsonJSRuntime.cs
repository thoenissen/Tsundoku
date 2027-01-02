using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;

namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// JavaScript runtime that answers calls with JSON, which is then deserialized like in the browser
/// </summary>
/// <remarks>
/// The runtime of bUnit returns the configured objects as they are, so it cannot show what happens to content that cannot be read.
/// </remarks>
public sealed class JsonJSRuntime : JSRuntime
{
    #region Properties

    /// <summary>
    /// Names of the called functions in their order
    /// </summary>
    public List<string> Calls { get; } = [];

    /// <summary>
    /// JSON of the results by the name of the function; the other functions return <c>null</c>
    /// </summary>
    public Dictionary<string, string> Results { get; } = new(StringComparer.Ordinal)
                                                         {
                                                             ["import"] = """{"__jsObjectId":1}"""
                                                         };

    #endregion // Properties

    #region JSRuntime

    /// <inheritdoc/>
    protected override void BeginInvokeJS(in JSInvocationInfo invocationInfo)
    {
        Calls.Add(invocationInfo.Identifier);

        var result = Results.GetValueOrDefault(invocationInfo.Identifier, "null");

        DotNetDispatcher.EndInvokeJS(this, $"[{invocationInfo.AsyncHandle},true,{result}]");
    }

    /// <inheritdoc/>
    protected override void BeginInvokeJS(long taskId, string identifier, string? argsJson, JSCallResultType resultType, long targetInstanceId)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    protected override void EndInvokeDotNet(DotNetInvocationInfo invocationInfo, in DotNetInvocationResult invocationResult)
    {
        throw new NotSupportedException();
    }

    #endregion // JSRuntime
}