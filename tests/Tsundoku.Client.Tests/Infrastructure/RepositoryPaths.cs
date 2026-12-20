namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Locates source files of the repository from the output directory of the tests
/// </summary>
public static class RepositoryPaths
{
    #region Constants

    /// <summary>
    /// File identifying the root directory of the repository
    /// </summary>
    private const string SolutionFileName = "Tsundoku.slnx";

    #endregion // Constants

    #region Properties

    /// <summary>
    /// Directory of the source code of the client
    /// </summary>
    public static string ClientSourceDirectory => Path.Combine(FindRoot(), "src", "Tsundoku.Client");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Finds the root directory of the repository by walking up from the output directory of the tests
    /// </summary>
    /// <returns>The root directory</returns>
    public static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException($"The repository root containing '{SolutionFileName}' was not found above '{AppContext.BaseDirectory}'.");
    }

    #endregion // Methods
}