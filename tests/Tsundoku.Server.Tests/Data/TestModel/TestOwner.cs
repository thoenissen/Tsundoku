using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Synchronized entity owning another type, which is not allowed
/// </summary>
public class TestOwner : EntityBase
{
    #region Properties

    /// <summary>
    /// Owned value
    /// </summary>
    public required TestOwnedValue Value { get; set; }

    #endregion // Properties
}