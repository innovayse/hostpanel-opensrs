namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

/// <summary>The names of the elements of the OpenSRS protocol document.</summary>
internal static class OpenSrsXmlNames
{
    /// <summary>
    /// The declaration that starts every command: version, encoding and the document that stands alone.
    /// </summary>
    public const string Declaration = "<?xml version='1.0' encoding='UTF-8' standalone='no' ?>";

    /// <summary>The root element, and the name the document type declaration gives it.</summary>
    public const string Envelope = "OPS_envelope";

    /// <summary>The system identifier of the only document type the protocol names.</summary>
    public const string Dtd = "ops.dtd";

    /// <summary>The header element.</summary>
    public const string Header = "header";

    /// <summary>The element that holds the protocol version.</summary>
    public const string Version = "version";

    /// <summary>The protocol version the plugin speaks.</summary>
    public const string VersionNumber = "0.9";

    /// <summary>The body element.</summary>
    public const string Body = "body";

    /// <summary>The element that holds the data structure of the message.</summary>
    public const string DataBlock = "data_block";

    /// <summary>The element of an associative array.</summary>
    public const string Assoc = "dt_assoc";

    /// <summary>The element of an array.</summary>
    public const string Array = "dt_array";

    /// <summary>The element of a scalar.</summary>
    public const string Scalar = "dt_scalar";

    /// <summary>The element of one entry of an array or an associative array.</summary>
    public const string Item = "item";

    /// <summary>The attribute of an item that names it.</summary>
    public const string Key = "key";
}
