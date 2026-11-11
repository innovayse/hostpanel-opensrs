using System.Security;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// Reads and writes the documents of the protocol for the fake OpenSRS, independently of the code under test.
/// </summary>
internal static class FakeXml
{
    /// <summary>The document type declaration OpenSRS puts in front of an answer.</summary>
    public const string Prolog = "<?xml version='1.0' encoding='UTF-8' standalone='no' ?>\n<!DOCTYPE OPS_envelope "
        + "SYSTEM 'ops.dtd'>\n";

    /// <summary>Reads a container element into a value.</summary>
    /// <param name="container">A <c>dt_assoc</c>, <c>dt_array</c> or <c>dt_scalar</c> element.</param>
    /// <returns>The value.</returns>
    public static OpenSrsValue Read(XElement container)
    {
        switch (container.Name.LocalName)
        {
            case "dt_assoc":
                var assoc = OpenSrsAssoc.Empty;
                foreach (var item in container.Elements())
                {
                    assoc = assoc.With(item.Attribute("key")?.Value ?? string.Empty, ReadItem(item));
                }

                return assoc;
            case "dt_array":
                return new OpenSrsList(container.Elements().Select(ReadItem).ToList());
            default:
                return new OpenSrsScalar(container.Value);
        }
    }

    /// <summary>Writes the envelope of an answer around an associative array.</summary>
    /// <param name="message">The top level associative array.</param>
    /// <returns>The document.</returns>
    public static string Envelope(OpenSrsAssoc message)
    {
        return Prolog + "<OPS_envelope><header><version>0.9</version></header><body><data_block>" + Write(message)
            + "</data_block></body></OPS_envelope>";
    }

    /// <summary>Writes a value as a container element.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The element text.</returns>
    public static string Write(OpenSrsValue value)
    {
        switch (value)
        {
            case OpenSrsAssoc assoc:
                return "<dt_assoc>" + string.Concat(assoc.Items.Select(pair => Item(pair.Key, pair.Value)))
                    + "</dt_assoc>";
            case OpenSrsList list:
                return "<dt_array>"
                    + string.Concat(
                        list.Items.Select(
                            (item, index) => Item(
                                index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                item))) + "</dt_array>";
            case OpenSrsScalar scalar:
                return SecurityElement.Escape(scalar.Text) ?? string.Empty;
            default:
                throw new ArgumentException("Not a value of the protocol.", nameof(value));
        }
    }

    /// <summary>Reads the value of an item: its text, or the container it holds.</summary>
    /// <param name="item">The item element.</param>
    /// <returns>The value.</returns>
    private static OpenSrsValue ReadItem(XElement item)
    {
        return item.Elements().FirstOrDefault() is { } child ? Read(child) : new OpenSrsScalar(item.Value);
    }

    /// <summary>Writes one item.</summary>
    /// <param name="key">The name of the item.</param>
    /// <param name="value">The value.</param>
    /// <returns>The item text.</returns>
    private static string Item(string key, OpenSrsValue value)
    {
        var inner = value is OpenSrsScalar scalar ? SecurityElement.Escape(scalar.Text) : Write(value);
        return $"<item key=\"{SecurityElement.Escape(key)}\">{inner}</item>";
    }
}
