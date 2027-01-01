using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the names shared by the service and the JavaScript module of the feedback
/// </summary>
public sealed class ScanFeedbackTests
{
    #region Methods

    /// <summary>
    /// The module has a signal for the name of every outcome; an unknown name would be silent, because errors are ignored
    /// </summary>
    [Fact]
    public void EveryOutcomeHasSignal()
    {
        var module = File.ReadAllText(Path.Combine(RepositoryPaths.ClientSourceDirectory, "wwwroot", "js", "scan-feedback.js"));

        Assert.All(Enum.GetNames<ReceiveOutcome>(), name => Assert.Contains($"    {name}: {{ tones: [", module, StringComparison.Ordinal));
    }

    #endregion // Methods
}