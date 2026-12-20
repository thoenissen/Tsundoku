using Tsundoku.Shared.Features.Setup;

namespace Tsundoku.Client.Features.Setup;

/// <summary>
/// Result of loading the state of the setup
/// </summary>
public sealed class SetupStatusResult
{
    #region Properties

    /// <summary>
    /// Outcome of loading the state
    /// </summary>
    public required SetupAvailability Availability { get; init; }

    /// <summary>
    /// State of the setup if <see cref="Availability"/> is <see cref="SetupAvailability.Available"/>
    /// </summary>
    public SetupStatusResponse? Status { get; init; }

    #endregion // Properties
}