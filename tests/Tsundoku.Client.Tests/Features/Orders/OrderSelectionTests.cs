using Tsundoku.Client.Features.Orders;

namespace Tsundoku.Client.Tests.Features.Orders;

/// <summary>
/// Tests the volumes passed to the page that creates an order
/// </summary>
public sealed class OrderSelectionTests
{
    #region Methods

    /// <summary>
    /// The volumes are read in the order in which they were written, each of them once
    /// </summary>
    [Fact]
    public void SelectionIsReadBack()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        Assert.Equal([second, first], OrderSelection.Read(OrderSelection.Create([second, first])));
        Assert.Equal([first], OrderSelection.Read(OrderSelection.Create([first, first])));
        Assert.Empty(OrderSelection.Read(OrderSelection.Create([])));
    }

    /// <summary>
    /// A state that does not come from a selection contains no volumes
    /// </summary>
    /// <param name="state">State of the history entry</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ")]
    [InlineData("selection")]
    [InlineData("{\"id\":1}")]
    public void MalformedStateContainsNoVolumes(string? state)
    {
        Assert.Empty(OrderSelection.Read(state));
    }

    #endregion // Methods
}