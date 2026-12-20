namespace Tsundoku.Server.Tests.Data.TestModel;

/// <summary>
/// Type owned by <see cref="TestOwner"/>
/// </summary>
public class TestOwnedValue
{
    #region Properties

    /// <summary>
    /// Text of the value
    /// </summary>
    public required string Text { get; set; }

    #endregion // Properties
}