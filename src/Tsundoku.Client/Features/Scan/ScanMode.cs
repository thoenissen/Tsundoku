namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// What a scan does
/// </summary>
public enum ScanMode
{
    /// <summary>
    /// Marks the volume as received
    /// </summary>
    Receive,

    /// <summary>
    /// Shows whether the volume is part of the collection and changes nothing
    /// </summary>
    Check
}