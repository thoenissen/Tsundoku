using Tsundoku.Shared.Features.Account;
using Tsundoku.Shared.Features.Progress;

namespace Tsundoku.Client.Features.Progress;

/// <summary>
/// Read state of a volume for one user
/// </summary>
public sealed record VolumeReadState
{
    #region Properties

    /// <summary>
    /// User
    /// </summary>
    public required UserDto User { get; init; }

    /// <summary>
    /// Read state of the user
    /// </summary>
    public required ReadState State { get; init; }

    #endregion // Properties
}