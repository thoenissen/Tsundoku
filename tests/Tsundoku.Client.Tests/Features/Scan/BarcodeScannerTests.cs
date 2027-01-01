using AngleSharp.Dom;

using Bunit;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Tsundoku.Client.Features.Scan;
using Tsundoku.Client.Tests.Infrastructure;

namespace Tsundoku.Client.Tests.Features.Scan;

/// <summary>
/// Tests the barcode scanner. The camera and the decoder are replaced by a stub of the JavaScript module.
/// </summary>
public sealed class BarcodeScannerTests : ClientTestContext
{
    #region Constants

    /// <summary>
    /// ISBN of a book
    /// </summary>
    private const string Isbn = "9783551790019";

    /// <summary>
    /// ISBN of another book
    /// </summary>
    private const string OtherIsbn = "9783770457007";

    /// <summary>
    /// Valid EAN-13 of a product that is no book
    /// </summary>
    private const string OtherBarcode = "4006381333931";

    /// <summary>
    /// Text of the button that starts the camera
    /// </summary>
    private const string StartText = "Start camera";

    /// <summary>
    /// Text of the button that stops the camera
    /// </summary>
    private const string StopText = "Stop camera";

    /// <summary>
    /// Text of the button that switches the light
    /// </summary>
    private const string TorchText = "Light";

    /// <summary>
    /// Text of the button that starts the camera after a failure
    /// </summary>
    private const string TryAgainText = "Try again";

    /// <summary>
    /// Selector of the area with the camera image while it is shown
    /// </summary>
    private const string VisibleCameraSelector = ".barcode-scanner__view:not([hidden]) video";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Clock of the scanner
    /// </summary>
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// ISBNs raised by the scanner
    /// </summary>
    private readonly List<string> _scanned = [];

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="BarcodeScannerTests"/> class
    /// </summary>
    public BarcodeScannerTests()
    {
        Services.AddSingleton<TimeProvider>(_timeProvider);
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// The camera does not start by itself, only after a tap
    /// </summary>
    [Fact]
    public void CameraStartsAfterTap()
    {
        var module = SetupScanner(BarcodeScannerState.Running);
        var cut = RenderScanner();

        module.VerifyNotInvoke(BarcodeScanner.StartFunction);
        Assert.Empty(cut.FindAll(VisibleCameraSelector));

        FindButton(cut, StartText).Click();

        module.VerifyInvoke(BarcodeScanner.StartFunction);
        Assert.NotNull(cut.Find(VisibleCameraSelector));
        Assert.NotNull(FindButton(cut, StopText));
        Assert.DoesNotContain(cut.FindAll("button"), button => button.TextContent == StartText);
    }

    /// <summary>
    /// The camera area is visible without a start button while the camera starts
    /// </summary>
    [Fact]
    public void StartingCameraShowsProgress()
    {
        var module = JSInterop.SetupModule(BarcodeScanner.ModulePath)
                              .SetupModule(BarcodeScanner.CreateFunction, _ => true);

        module.Setup<BarcodeScannerStart>(BarcodeScanner.StartFunction);

        var cut = RenderScanner();

        FindButton(cut, StartText).Click();

        Assert.NotNull(cut.Find(VisibleCameraSelector));
        Assert.NotNull(cut.Find(".loading-indicator"));
        Assert.Empty(cut.FindAll("button"));
    }

    /// <summary>
    /// A scanned ISBN is raised with its digits
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IsbnIsRaised()
    {
        var cut = RenderRunningScanner();

        await cut.Instance.OnBarcodesRead([Isbn]);

        Assert.Equal([Isbn], _scanned);
    }

    /// <summary>
    /// Barcodes that are no ISBN are ignored
    /// </summary>
    /// <param name="text">Text of the barcode</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Theory]
    [InlineData(OtherBarcode)]
    [InlineData("0012345678905")]
    [InlineData("9783551790018")]
    [InlineData("978355179001950999")]
    public async Task OtherBarcodeIsIgnored(string text)
    {
        var cut = RenderRunningScanner();

        await cut.Instance.OnBarcodesRead([text]);

        Assert.Empty(_scanned);
    }

    /// <summary>
    /// Another barcode in the same image does not hide the ISBN
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IsbnNextToOtherBarcodeIsRaised()
    {
        var cut = RenderRunningScanner();

        await cut.Instance.OnBarcodesRead([OtherBarcode, Isbn]);

        Assert.Equal([Isbn], _scanned);
    }

    /// <summary>
    /// A book held in front of the camera for longer than the pause is raised once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task RepeatedReadIsRaisedOnce()
    {
        var cut = RenderRunningScanner();

        for (var second = 0; second <= 5; second++)
        {
            await cut.Instance.OnBarcodesRead([Isbn]);

            _timeProvider.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Equal([Isbn], _scanned);
    }

    /// <summary>
    /// A book shown again after a pause is raised again
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task IsbnIsRaisedAgainAfterPause()
    {
        var cut = RenderRunningScanner();

        await cut.Instance.OnBarcodesRead([Isbn]);

        _timeProvider.Advance(TimeSpan.FromSeconds(2.1));

        await cut.Instance.OnBarcodesRead([Isbn]);

        Assert.Equal([Isbn, Isbn], _scanned);
    }

    /// <summary>
    /// Two books in the image are raised once each, although they are read alternately
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task AlternatingIsbnsAreRaisedOnceEach()
    {
        var cut = RenderRunningScanner();

        for (var read = 0; read < 10; read++)
        {
            await cut.Instance.OnBarcodesRead([read % 2 == 0 ? Isbn : OtherIsbn]);

            _timeProvider.Advance(TimeSpan.FromSeconds(0.5));
        }

        Assert.Equal([Isbn, OtherIsbn], _scanned);
    }

    /// <summary>
    /// A read that arrives after the camera was stopped is ignored
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task ReadAfterStopIsIgnored()
    {
        var cut = RenderRunningScanner();

        await FindButton(cut, StopText).ClickAsync();
        await cut.Instance.OnBarcodesRead([Isbn]);

        Assert.Empty(_scanned);
    }

    /// <summary>
    /// Every failure names its reason and can be tried again
    /// </summary>
    /// <param name="state">State returned by the module</param>
    /// <param name="text">Start of the expected text</param>
    [Theory]
    [InlineData(BarcodeScannerState.PermissionDenied, "Tsundoku is not allowed to use the camera.")]
    [InlineData(BarcodeScannerState.CameraNotFound, "No camera was found.")]
    [InlineData(BarcodeScannerState.CameraUnavailable, "The camera could not be started.")]
    [InlineData(BarcodeScannerState.NotSupported, "This browser does not support the camera in this app.")]
    [InlineData(BarcodeScannerState.Failed, "The scanner could not be loaded.")]
    public void FailureShowsReasonAndRetry(BarcodeScannerState state, string text)
    {
        var module = SetupScanner(state);
        var cut = RenderScanner();

        FindButton(cut, StartText).Click();

        Assert.StartsWith(text, cut.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(VisibleCameraSelector));

        FindButton(cut, TryAgainText).Click();

        module.VerifyInvoke(BarcodeScanner.StartFunction, 2);
    }

    /// <summary>
    /// A module that cannot be loaded is reported after the tap, not before
    /// </summary>
    [Fact]
    public void ModuleThatCannotBeLoadedShowsFailure()
    {
        JSInterop.AddInvocationHandler(new FailingImportHandler());

        var cut = RenderScanner();

        Assert.Empty(cut.FindAll("[role='alert']"));

        FindButton(cut, StartText).Click();

        Assert.StartsWith("The scanner could not be loaded.", cut.Find("[role='alert']").TextContent, StringComparison.Ordinal);
        JSInterop.VerifyInvoke(FailingImportHandler.ImportFunction, 2);
    }

    /// <summary>
    /// The button for the light depends on the support of the camera
    /// </summary>
    /// <param name="hasTorch">Whether the camera supports the light</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TorchButtonIsOnlyShownWithSupport(bool hasTorch)
    {
        SetupScanner(BarcodeScannerState.Running, hasTorch);

        var cut = RenderScanner();

        FindButton(cut, StartText).Click();

        Assert.Equal(hasTorch, cut.FindAll("button").Any(button => button.TextContent == TorchText));
    }

    /// <summary>
    /// The button switches the light on and off again
    /// </summary>
    [Fact]
    public void TorchIsSwitched()
    {
        var module = SetupScanner(BarcodeScannerState.Running, true);

        module.Setup<bool>(BarcodeScanner.SetTorchFunction, _ => true).SetResult(true);

        var cut = RenderScanner();

        FindButton(cut, StartText).Click();

        Assert.Equal("false", FindButton(cut, TorchText).GetAttribute("aria-pressed"));

        FindButton(cut, TorchText).Click();

        Assert.Equal("true", FindButton(cut, TorchText).GetAttribute("aria-pressed"));

        FindButton(cut, TorchText).Click();

        Assert.Equal("false", FindButton(cut, TorchText).GetAttribute("aria-pressed"));
        Assert.Equal([true, false], module.Invocations[BarcodeScanner.SetTorchFunction].Select(invocation => invocation.Arguments[0]));
    }

    /// <summary>
    /// The button does not claim that the light is on when the camera rejected it
    /// </summary>
    [Fact]
    public void RejectedTorchStaysOff()
    {
        var module = SetupScanner(BarcodeScannerState.Running, true);

        module.Setup<bool>(BarcodeScanner.SetTorchFunction, _ => true).SetResult(false);

        var cut = RenderScanner();

        FindButton(cut, StartText).Click();
        FindButton(cut, TorchText).Click();

        Assert.Equal("false", FindButton(cut, TorchText).GetAttribute("aria-pressed"));
    }

    /// <summary>
    /// The stop button stops the camera and hides its image
    /// </summary>
    [Fact]
    public void StopButtonStopsCamera()
    {
        var module = SetupScanner(BarcodeScannerState.Running);
        var cut = RenderScanner();

        FindButton(cut, StartText).Click();
        FindButton(cut, StopText).Click();

        module.VerifyInvoke(BarcodeScanner.StopFunction);
        Assert.Empty(cut.FindAll(VisibleCameraSelector));
        Assert.NotNull(FindButton(cut, StartText));
    }

    /// <summary>
    /// A camera that stopped by itself can be started again, and the same book then counts as scanned again at once
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task StoppedCameraCanBeStartedAgain()
    {
        var cut = RenderRunningScanner();

        await cut.Instance.OnBarcodesRead([Isbn]);
        await cut.Instance.OnCameraStopped();

        Assert.Empty(cut.FindAll(VisibleCameraSelector));

        await FindButton(cut, StartText).ClickAsync();
        await cut.Instance.OnBarcodesRead([Isbn]);

        Assert.NotNull(cut.Find(VisibleCameraSelector));
        Assert.Equal([Isbn, Isbn], _scanned);
    }

    /// <summary>
    /// Leaving the page stops the camera
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    [Fact]
    public async Task LeavingPageStopsCamera()
    {
        var module = SetupScanner(BarcodeScannerState.Running);
        var cut = RenderScanner();

        await FindButton(cut, StartText).ClickAsync();
        await DisposeComponentsAsync();

        module.VerifyInvoke(BarcodeScanner.StopFunction);
    }

    /// <summary>
    /// Finds a button by its text
    /// </summary>
    /// <param name="cut">Rendered scanner</param>
    /// <param name="text">Text of the button</param>
    /// <returns>The button</returns>
    private static IElement FindButton(IRenderedComponent<BarcodeScanner> cut, string text)
    {
        return cut.FindAll("button").Single(button => button.TextContent == text);
    }

    /// <summary>
    /// Sets up the JavaScript module with a fixed result of the start
    /// </summary>
    /// <param name="state">State after the start</param>
    /// <param name="hasTorch">Whether the camera supports the light</param>
    /// <returns>The stub of the scanner created by the module</returns>
    private BunitJSModuleInterop SetupScanner(BarcodeScannerState state, bool hasTorch = false)
    {
        var scanner = JSInterop.SetupModule(BarcodeScanner.ModulePath)
                               .SetupModule(BarcodeScanner.CreateFunction, _ => true);

        scanner.Setup<BarcodeScannerStart>(BarcodeScanner.StartFunction)
               .SetResult(new BarcodeScannerStart
                          {
                              State = state,
                              HasTorch = hasTorch
                          });

        return scanner;
    }

    /// <summary>
    /// Renders the scanner and records the raised ISBNs
    /// </summary>
    /// <returns>The rendered scanner</returns>
    private IRenderedComponent<BarcodeScanner> RenderScanner()
    {
        return Render<BarcodeScanner>(parameters => parameters.Add(scanner => scanner.OnIsbnScanned, _scanned.Add));
    }

    /// <summary>
    /// Renders the scanner and starts the camera
    /// </summary>
    /// <returns>The rendered scanner</returns>
    private IRenderedComponent<BarcodeScanner> RenderRunningScanner()
    {
        SetupScanner(BarcodeScannerState.Running);

        var cut = RenderScanner();

        FindButton(cut, StartText).Click();

        return cut;
    }

    #endregion // Methods
}