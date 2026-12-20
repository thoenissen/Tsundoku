using Microsoft.AspNetCore.Components;

using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Explains why the setup rejected a request
/// </summary>
public partial class SetupErrorMessage
{
    #region Properties

    /// <summary>
    /// Reason of the rejection
    /// </summary>
    [Parameter]
    public SetupError? Error { get; set; }

    /// <summary>
    /// Whether the server could not be reached or reported an error
    /// </summary>
    [Parameter]
    public bool HasConnectionError { get; set; }

    #endregion // Properties
}