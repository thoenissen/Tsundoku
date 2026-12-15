using Tsundoku.Data.Versioning;

namespace Tsundoku.Server.Infrastructure.Database;

/// <summary>
/// Records every change as made by the system
/// </summary>
public sealed class SystemAuditUserProvider : IAuditUserProvider
{
    #region IAuditUserProvider

    /// <inheritdoc/>
    public Guid? GetCurrentUserId()
    {
        return null;
    }

    #endregion // IAuditUserProvider
}