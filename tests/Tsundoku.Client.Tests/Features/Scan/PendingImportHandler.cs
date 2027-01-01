using Bunit;

using Microsoft.JSInterop;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Import of a JavaScript module that does not end before a test completes it
/// </summary>
public sealed class PendingImportHandler : JSRuntimeInvocationHandlerBase<IJSObjectReference>
{
    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingImportHandler"/> class
    /// </summary>
    /// <param name="path">Path of the module; other modules are not affected</param>
    public PendingImportHandler(string path)
        : base(invocation => invocation.Identifier == FailingImportHandler.ImportFunction && path.Equals(invocation.Arguments[0]), false)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Ends the import
    /// </summary>
    /// <param name="module">Imported module</param>
    public void Complete(IJSObjectReference module)
    {
        SetResultBase(module);
    }

    #endregion // Methods
}