namespace Tsundoku.Server.Infrastructure.Settings;

/// <summary>
/// Change of a single system setting
/// </summary>
public sealed class SystemSettingChange
{
    #region Properties

    /// <summary>
    /// Configuration key of the setting (see <see cref="SystemSettingKeys"/>)
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// New plain text value, or <see langword="null"/> to remove the setting
    /// </summary>
    public required string? Value { get; init; }

    /// <summary>
    /// Whether the value is a secret and has to be stored encrypted
    /// </summary>
    /// <remarks>
    /// Values of the keys in <see cref="SystemSettingKeys.Secrets"/> are always stored encrypted, regardless of this flag.
    /// </remarks>
    public bool IsSecret { get; init; }

    #endregion // Properties
}