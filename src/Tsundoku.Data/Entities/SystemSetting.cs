namespace Tsundoku.Data.Entities;

/// <summary>
/// Setting of the application, stored as a configuration key and value
/// </summary>
/// <remarks>
/// System settings are not synchronized to clients, so the entity does not derive from <see cref="EntityBase"/>.
/// The values of secret settings are encrypted with ASP.NET Core Data Protection.
/// Configuration keys are case-insensitive, so a unique index on <c>lower(key)</c> prevents keys that only differ in casing.
/// </remarks>
public class SystemSetting
{
    #region Properties

    /// <summary>
    /// Configuration key of the setting (for example <c>Oidc:Authority</c>)
    /// </summary>
    public required string Key { get; set; }

    /// <summary>
    /// Value of the setting, encrypted if <see cref="IsSecret"/> is set
    /// </summary>
    public required string Value { get; set; }

    /// <summary>
    /// Whether the value is a secret and therefore stored encrypted
    /// </summary>
    public bool IsSecret { get; set; }

    #endregion // Properties
}