using System.Security.Cryptography;
using System.Text.RegularExpressions;

using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the vendored files of the barcode decoder
/// </summary>
public sealed partial class VendoredDecoderTests
{
    #region Properties

    /// <summary>
    /// Directory of the vendored files
    /// </summary>
    private static string DecoderDirectory => Path.Combine(RepositoryPaths.ClientSourceDirectory, "wwwroot", "lib", "zxing-wasm");

    #endregion // Properties

    #region Methods

    /// <summary>
    /// The scripts, the WebAssembly and the notice belong to the same version, so an incomplete update is noticed
    /// </summary>
    [Fact]
    public void FilesBelongToSameVersion()
    {
        var reader = File.ReadAllText(Path.Combine(DecoderDirectory, "es", "reader", "index.js"));
        var share = File.ReadAllText(Path.Combine(DecoderDirectory, "es", "share.js"));
        var notice = File.ReadAllText(Path.Combine(DecoderDirectory, "NOTICE.txt"));
        var hash = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(DecoderDirectory, "reader", "zxing_reader.wasm"))));
        var version = VersionPattern().Match(notice);
        var commit = CommitPattern().Match(notice);

        Assert.Contains(hash, reader, StringComparison.Ordinal);
        Assert.True(version.Success);
        Assert.Contains($"\"{version.Groups["version"].Value}\"", share, StringComparison.Ordinal);
        Assert.True(commit.Success);
        Assert.Contains($"\"{commit.Groups["commit"].Value}\"", share, StringComparison.Ordinal);
    }

    /// <summary>
    /// The licenses of the package and of the library it contains are delivered with the files
    /// </summary>
    [Fact]
    public void LicensesAreIncluded()
    {
        var package = File.ReadAllText(Path.Combine(DecoderDirectory, "LICENSE.txt"));
        var library = File.ReadAllText(Path.Combine(DecoderDirectory, "LICENSE.zxing-cpp.txt"));

        Assert.Contains("MIT License", package, StringComparison.Ordinal);
        Assert.Matches(@"Apache License\s+Version 2\.0", library);
    }

    /// <summary>
    /// Pattern of the version in the notice
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"^zxing-wasm (?<version>\d+\.\d+\.\d+)")]
    private static partial Regex VersionPattern();

    /// <summary>
    /// Pattern of the commit of the library in the notice
    /// </summary>
    /// <returns>The regular expression</returns>
    [GeneratedRegex(@"Commit:\s+(?<commit>[0-9a-f]{40})")]
    private static partial Regex CommitPattern();

    #endregion // Methods
}