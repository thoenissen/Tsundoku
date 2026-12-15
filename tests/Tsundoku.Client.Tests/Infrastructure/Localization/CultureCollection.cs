namespace Tsundoku.Client.Tests.Infrastructure.Localization;

/// <summary>
/// Collection of the tests changing the process-wide default culture, which must not run in parallel with other tests
/// </summary>
[CollectionDefinition(nameof(CultureCollection), DisableParallelization = true)]
public sealed class CultureCollection;