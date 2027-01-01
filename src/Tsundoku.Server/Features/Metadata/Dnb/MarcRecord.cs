using System.Xml.Linq;

namespace Tsundoku.Server.Features.Metadata.Dnb;

/// <summary>
/// MARC 21 record of the DNB
/// </summary>
/// <remarks>
/// The texts of the fields are cleaned by <see cref="MarcField"/>, so the other classes never see the raw texts.
/// </remarks>
internal sealed class MarcRecord
{
    #region Fields

    /// <summary>
    /// XML namespace of the records
    /// </summary>
    internal static readonly XNamespace Namespace = "http://www.loc.gov/MARC21/slim";

    /// <summary>
    /// XML element of the record
    /// </summary>
    private readonly XElement _element;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Initializes a new instance of the <see cref="MarcRecord"/> class
    /// </summary>
    /// <param name="element">XML element of the record</param>
    private MarcRecord(XElement element)
    {
        _element = element;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Gets the records of a document
    /// </summary>
    /// <param name="document">Document</param>
    /// <returns>The records in their order</returns>
    public static IEnumerable<MarcRecord> GetRecords(XDocument document)
    {
        return document.Descendants(Namespace + "record")
                       .Select(element => new MarcRecord(element));
    }

    /// <summary>
    /// Gets a control field, in which the position of a character has a meaning
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <returns>The unchanged value, or <see langword="null"/> if the record does not have the field</returns>
    public string? GetControlField(string tag)
    {
        return _element.Elements(Namespace + "controlfield")
                       .FirstOrDefault(field => field.Attribute("tag")?.Value == tag)
                       ?.Value;
    }

    /// <summary>
    /// Gets the data fields with a tag
    /// </summary>
    /// <param name="tag">Tag</param>
    /// <returns>The fields in their order</returns>
    public IEnumerable<MarcField> GetFields(string tag)
    {
        return _element.Elements(Namespace + "datafield")
                       .Where(field => field.Attribute("tag")?.Value == tag)
                       .Select(field => new MarcField(field));
    }

    #endregion // Methods
}