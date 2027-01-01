using Bunit;

using Microsoft.JSInterop;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Import of a JavaScript module that always fails; the setup methods of bUnit only offer modules that can be loaded
/// </summary>
public sealed class FailingImportHandler : JSRuntimeInvocationHandlerBase<IJSObjectReference>
{
    #region Constants

    /// <summary>
    /// JavaScript function that loads a module
    /// </summary>
    public const string ImportFunction = "import";

    #endregion // Constants

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="FailingImportHandler"/> class
    /// </summary>
    public FailingImportHandler()
        : base(invocation => invocation.Identifier == ImportFunction, false)
    {
        SetExceptionBase(new JSException("The module could not be loaded."));
    }

    #endregion // Constructor
}