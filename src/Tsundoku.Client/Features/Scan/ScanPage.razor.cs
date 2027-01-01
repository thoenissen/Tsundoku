namespace Tsundoku.Client.Features.Scan;

/// <summary>
/// Page that scans the barcodes of books and shows the last ISBN
/// </summary>
public partial class ScanPage
{
    #region Fields

    /// <summary>
    /// ISBN scanned last
    /// </summary>
    private string? _lastIsbn;

    #endregion // Fields

    #region Methods

    /// <summary>
    /// Shows a scanned ISBN
    /// </summary>
    /// <param name="isbn">ISBN</param>
    private void ShowIsbn(string isbn)
    {
        _lastIsbn = isbn;
    }

    #endregion // Methods
}