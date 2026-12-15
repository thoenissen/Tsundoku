namespace Tsundoku.Shared.Features.Account;

/// <summary>
/// Changes the culture of the user interface of the signed-in user
/// </summary>
public sealed class UpdateCultureRequest
{
    #region Properties

    /// <summary>
    /// New culture (see <see cref="Localization.SupportedCultures"/>)
    /// </summary>
    public required string Culture { get; init; }

    #endregion // Properties
}