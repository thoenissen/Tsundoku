namespace Tsundoku.Client.Features.Volumes;

/// <summary>
/// Forms of the page of a volume, of which at most one is open
/// </summary>
public enum VolumeDetailEditor
{
    /// <summary>
    /// No form is open
    /// </summary>
    None,

    /// <summary>
    /// Changes the values of the volume
    /// </summary>
    Edit,

    /// <summary>
    /// Scans the ISBN of the volume
    /// </summary>
    ScanIsbn,

    /// <summary>
    /// Asks for confirmation before the volume is deleted
    /// </summary>
    Delete
}