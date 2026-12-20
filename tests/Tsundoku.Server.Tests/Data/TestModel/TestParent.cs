using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Synchronized principal used to test relationships
/// </summary>
public class TestParent : EntityBase
{
    #region Properties

    /// <summary>
    /// Name of the parent
    /// </summary>
    public required string Name { get; set; }

    #endregion // Properties
}