namespace Tsundoku.Data.Versioning;

/// <summary>
/// Provides the user recorded in <see cref="Entities.EntityBase.UpdatedBy"/>
/// </summary>
public interface IAuditUserProvider
{
    #region Methods

    /// <summary>
    /// Gets the identifier of the <see cref="Entities.AppUser"/> making the current change
    /// </summary>
    /// <returns>Identifier of the user, or <see langword="null"/> if the change is made by the system</returns>
    Guid? GetCurrentUserId();

    #endregion // Methods
}