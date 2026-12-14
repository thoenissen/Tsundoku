using Tsundoku.Client.Features.Home;

namespace Tsundoku.Client.Tests.Features.Home;

/// <summary>
/// Tests for the <see cref="HomePage"/> component
/// </summary>
public sealed class HomePageTests : BunitContext
{
    #region Methods

    /// <summary>
    /// The page renders the application name as its heading
    /// </summary>
    [Fact]
    public void RendersApplicationNameAsHeading()
    {
        var cut = Render<HomePage>();

        cut.Find("h1").MarkupMatches("<h1>Tsundoku</h1>");
    }

    #endregion // Methods
}