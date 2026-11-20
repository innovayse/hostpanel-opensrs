using System.Globalization;
using System.Text;
using System.Xml;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

/// <summary>
/// Writes a command as the XML document of the OpenSRS protocol. Every text is escaped by the XML writer.
/// </summary>
internal static class OpenSrsXmlWriter
{
    /// <summary>Writes a command.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The document, without indentation, so the signature covers exactly what is sent.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The command holds a character that XML cannot carry. The plugin refuses a contact or a nameserver with such a
    /// character before it builds a command, so this is the last guard for the rest.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A value is none of the three kinds of the protocol, which is a fault of the plugin and not of the input.
    /// </exception>
    public static string Write(OpenSrsCommand command)
    {
        var builder = new StringBuilder(OpenSrsXmlNames.Declaration);
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            Indent = false,
            CheckCharacters = true,
            ConformanceLevel = ConformanceLevel.Document,
        };

        try
        {
            using (var writer = XmlWriter.Create(builder, settings))
            {
                writer.WriteDocType(OpenSrsXmlNames.Envelope, null, OpenSrsXmlNames.Dtd, null);
                writer.WriteStartElement(OpenSrsXmlNames.Envelope);
                writer.WriteStartElement(OpenSrsXmlNames.Header);
                writer.WriteElementString(OpenSrsXmlNames.Version, OpenSrsXmlNames.VersionNumber);
                writer.WriteEndElement();
                writer.WriteStartElement(OpenSrsXmlNames.Body);
                writer.WriteStartElement(OpenSrsXmlNames.DataBlock);
                WriteAssoc(writer, Envelope(command));
                writer.WriteEndElement();
                writer.WriteEndElement();
                writer.WriteEndElement();
            }
        }
        catch (ArgumentException)
        {
            // The exception text names the offending character, which can be part of a contact; it is not kept.
            throw OpenSrsApiException.InvalidRequest();
        }

        return builder.ToString();
    }

    /// <summary>Builds the top level associative array of a message from a command.</summary>
    /// <param name="command">The command.</param>
    /// <returns>The protocol, the action, the object and the attributes.</returns>
    private static OpenSrsAssoc Envelope(OpenSrsCommand command)
    {
        var message = OpenSrsAssoc.Empty
            .With(OpenSrsKeys.Protocol, OpenSrsKeys.ProtocolName)
            .With(OpenSrsKeys.Action, OpenSrsWireNames.For(command.Action))
            .With(OpenSrsKeys.TargetObject, OpenSrsWireNames.For(command.Target));
        return command.Attributes is null ? message : message.With(OpenSrsKeys.Attributes, command.Attributes);
    }

    /// <summary>Writes an associative array with its items.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="assoc">The associative array.</param>
    private static void WriteAssoc(XmlWriter writer, OpenSrsAssoc assoc)
    {
        writer.WriteStartElement(OpenSrsXmlNames.Assoc);
        foreach (var item in assoc.Items)
        {
            WriteItem(writer, item.Key, item.Value);
        }

        writer.WriteEndElement();
    }

    /// <summary>Writes an array with its items, named by their position.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="list">The array.</param>
    private static void WriteList(XmlWriter writer, OpenSrsList list)
    {
        writer.WriteStartElement(OpenSrsXmlNames.Array);
        for (var index = 0; index < list.Items.Count; index++)
        {
            WriteItem(writer, index.ToString(CultureInfo.InvariantCulture), list.Items[index]);
        }

        writer.WriteEndElement();
    }

    /// <summary>Writes one item: its name and its value.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="key">The name of the item.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="InvalidOperationException">
    /// The value is none of the three kinds of the protocol, which is a fault of the plugin and not of the input.
    /// </exception>
    private static void WriteItem(XmlWriter writer, string key, OpenSrsValue value)
    {
        writer.WriteStartElement(OpenSrsXmlNames.Item);
        writer.WriteAttributeString(OpenSrsXmlNames.Key, key);
        switch (value)
        {
            case OpenSrsScalar scalar:
                writer.WriteString(scalar.Text);
                break;
            case OpenSrsAssoc assoc:
                WriteAssoc(writer, assoc);
                break;
            case OpenSrsList list:
                WriteList(writer, list);
                break;
            default:
                throw new InvalidOperationException("Not a value of the protocol.");
        }

        writer.WriteFullEndElement();
    }
}
