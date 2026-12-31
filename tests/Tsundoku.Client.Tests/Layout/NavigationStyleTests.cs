using System.Text.RegularExpressions;

using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Layout;

/// <summary>
/// Tests the rules of the stylesheet that lay out the navigation
/// </summary>
public sealed partial class NavigationStyleTests
{
    #region Methods

    /// <summary>
    /// The entries of the bottom navigation start at the width of their label, because equal widths cut off long labels on phones
    /// </summary>
    [Fact]
    public void BottomNavigationEntriesAreSizedByTheirLabels()
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.ClientSourceDirectory, "wwwroot", "css", "app.css"));
        var rule = Assert.Single(BottomNavigationEntryPattern().Matches(stylesheet));

        Assert.Matches(@"(?<![\w-])flex:\s*1 1 auto;", rule.Groups["declarations"].Value);
    }

    /// <summary>
    /// Pattern of the rule for the entries outside of media queries, whose rules are indented
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"^\.app-nav__item\s*\{(?<declarations>[^}]*)\}", RegexOptions.Multiline)]
    private static partial Regex BottomNavigationEntryPattern();

    #endregion // Methods
}