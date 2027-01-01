using Bunit;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the scan page
/// </summary>
public sealed class ScanPageTests : ClientTestContext
{
    #region Methods

    /// <summary>
    /// The page announces the ISBN reported by the scanner in a region that exists from the start
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ScannedIsbnIsShown()
    {
        var cut = Render<ScanPage>();

        Assert.Equal(string.Empty, cut.Find(".scan-result[role='status']").TextContent.Trim());

        await cut.InvokeAsync(() => cut.FindComponent<BarcodeScanner>().Instance.OnIsbnScanned.InvokeAsync("9783551790019"));

        Assert.Equal("Scanned ISBN: 9783551790019", cut.Find(".scan-result[role='status']").TextContent.Trim());
    }

    #endregion // Methods
}