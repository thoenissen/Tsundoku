namespace Tsundoku.Shared.Features.Account;

/// <summary>
/// Signed-in user
/// </summary>
public sealed class CurrentUserResponse
{
    #region Properties

    /// <summary>
    /// Identifier of the user
    /// </summary>
    public required Guid Id { get; init; }

    /// <summary>
    /// Name displayed in the application
    /// </summary>
    public required string DisplayName { get; init; }

    /// <summary>
    /// Culture of the user interface (see <see cref="Localization.SupportedCultures"/>)
    /// </summary>
    public required string Culture { get; init; }

    #endregion // Properties
}