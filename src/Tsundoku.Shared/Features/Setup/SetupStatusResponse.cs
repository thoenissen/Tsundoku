namespace Tsundoku.Shared.Features.Setup;

/// <summary>
/// State of the first-run setup
/// </summary>
public sealed class SetupStatusResponse
{
    #region Properties

    /// <summary>
    /// Public base URL detected from the request, for example <c>https://app.example.com</c>
    /// </summary>
    public required string SuggestedPublicBaseUrl { get; init; }

    #endregion // Properties
}