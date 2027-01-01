using System.Text.Json.Serialization;

namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// State of the barcode scanner; the JavaScript module returns the names
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<BarcodeScannerState>))]
public enum BarcodeScannerState
{
    /// <summary>
    /// The camera is off
    /// </summary>
    Idle,

    /// <summary>
    /// The camera and the decoder are being started, which includes the permission prompt of the browser
    /// </summary>
    Starting,

    /// <summary>
    /// The camera is on and barcodes are read
    /// </summary>
    Running,

    /// <summary>
    /// The user or the browser refused the use of the camera
    /// </summary>
    PermissionDenied,

    /// <summary>
    /// The device has no camera
    /// </summary>
    CameraNotFound,

    /// <summary>
    /// The camera exists but could not be started, for example because another app uses it
    /// </summary>
    CameraUnavailable,

    /// <summary>
    /// The browser does not offer the camera to the app
    /// </summary>
    NotSupported,

    /// <summary>
    /// The scanner could not be loaded or failed for another reason
    /// </summary>
    Failed
}