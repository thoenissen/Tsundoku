namespace Tsundoku.Shared.Localization;

/// <summary>
/// Marker type of the localized texts shared by the client and the server
/// </summary>
/// <remarks>
/// The texts are stored in <c>SharedResources.resx</c> (English, default) and <c>SharedResources.de.resx</c> (German).
/// Resolve them with <c>IStringLocalizer&lt;SharedResources&gt;</c>.
/// </remarks>
public sealed class SharedResources;