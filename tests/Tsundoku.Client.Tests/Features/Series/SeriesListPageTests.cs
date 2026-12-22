using Tsundoku.Client.Features.Series;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Series;

/// <summary>
/// Tests the overview of the collection
/// </summary>
public sealed class SeriesListPageTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The page links to the page that adds a series
    /// </summary>
    [Fact]
    public void AddSeriesPageIsLinked()
    {
        var cut = Render<SeriesListPage>();

        Assert.Equal("Add series", cut.Find("a[href='series/new']").TextContent);
    }

    #endregion // Methods
}