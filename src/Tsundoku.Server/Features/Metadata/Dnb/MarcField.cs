using System.Text;
using System.Xml.Linq;

namespace Tsundoku.Server.Features.Metadata.Dnb;

/// <summary>
/// Data field of a <see cref="MarcRecord"/>
/// </summary>
internal sealed class MarcField
{
    #region Constants

    /// <summary>
    /// Character in front of an article that is ignored when sorting
    /// </summary>
    private const string NonSortingStart = "\u0098";

    /// <summary>
    /// Character behind an article that is ignored when sorting
    /// </summary>
    private const string NonSortingEnd = "\u009C";

    #endregion // Constants

    #region Fields

    /// <summary>
    /// XML element of the field
    /// </summary>
    private readonly XElement _element;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MarcField"/> class
    /// </summary>
    /// <param name="element">XML element of the field</param>
    public MarcField(XElement element)
    {
        _element = element;
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Second indicator
    /// </summary>
    public string? SecondIndicator => _element.Attribute("ind2")?.Value;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Gets the text of the first subfield with a code
    /// </summary>
    /// <param name="code">Code</param>
    /// <returns>The cleaned text, or <see langword="null"/> if there is no such subfield with a text</returns>
    public string? GetSubfield(string code)
    {
        return _element.Elements(MarcRecord.Namespace + "subfield")
                       .Where(subfield => subfield.Attribute("code")?.Value == code)
                       .Select(subfield => Clean(subfield.Value))
                       .FirstOrDefault(text => text.Length > 0);
    }

    /// <summary>
    /// Removes the marks around articles and composes the characters, which the DNB sends decomposed
    /// </summary>
    /// <param name="text">Text of the DNB</param>
    /// <returns>The cleaned text</returns>
    private static string Clean(string text)
    {
        return text.Replace(NonSortingStart, string.Empty, StringComparison.Ordinal)
                   .Replace(NonSortingEnd, string.Empty, StringComparison.Ordinal)
                   .Normalize(NormalizationForm.FormC)
                   .Trim();
    }

    #endregion // Methods
}