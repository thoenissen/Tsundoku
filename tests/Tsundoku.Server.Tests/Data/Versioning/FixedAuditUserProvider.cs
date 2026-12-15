using Tsundoku.Data.Versioning;

namespace Tsundoku.Server.Tests.Data.Versioning;

/// <summary>
/// Provides a user that is set by the test
/// </summary>
public sealed class FixedAuditUserProvider : IAuditUserProvider
{
    #region Properties

    /// <summary>
    /// Identifier of the user making the current change
    /// </summary>
    public Guid? UserId { get; set; }

    #endregion // Properties

    #region IAuditUserProvider

    /// <inheritdoc/>
    public Guid? GetCurrentUserId()
    {
        return UserId;
    }

    #endregion // IAuditUserProvider
}