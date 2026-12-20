using Tsundoku.Data.Entities;

namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Synchronized dependent used to test relationships
/// </summary>
public class TestChild : EntityBase
{
    #region Properties

    /// <summary>
    /// Identifier of the parent of the required relationship
    /// </summary>
    public Guid RequiredParentId { get; set; }

    /// <summary>
    /// Identifier of the parent of the optional relationship
    /// </summary>
    public Guid? OptionalParentId { get; set; }

    #endregion // Properties
}