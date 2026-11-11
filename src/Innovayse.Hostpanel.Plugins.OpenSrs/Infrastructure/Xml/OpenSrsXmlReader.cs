using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

/// <summary>
/// Reads the XML document OpenSRS answers with. The parser refuses every document type declaration; the one declaration
/// OpenSRS itself writes, which names its own document type and holds no definitions, is taken off the text first, so
/// nothing is ever loaded or expanded. Anything that is not a well formed document of the protocol is malformed, and no
/// text of the document reaches an exception.
/// </summary>
internal static partial class OpenSrsXmlReader
{
    /// <summary>
    /// The group of the pattern that keeps the XML declaration while the document type declaration goes.
    /// </summary>
    private const string DeclarationReplacement = "${declaration}";

    /// <summary>Reads an answer.</summary>
    /// <param name="text">The document.</param>
    /// <returns>What the answer says.</returns>
    /// <exception cref="OpenSrsApiException">The text is not a well formed document of the protocol.</exception>
    public static OpenSrsReply Read(string text)
    {
        string withoutDoctype;
        try
        {
            withoutDoctype = OpenSrsDoctype().Replace(text, DeclarationReplacement, 1);
        }
        catch (RegexMatchTimeoutException)
        {
            throw OpenSrsApiException.Malformed();
        }

        var document = Load(withoutDoctype);
        var block = document.Root is { } root && root.Name.LocalName == OpenSrsXmlNames.Envelope
            ? root.Element(OpenSrsXmlNames.Body)?.Element(OpenSrsXmlNames.DataBlock)
            : null;
        if (block is null || block.Elements().SingleOrDefault() is not { } top
            || ReadContainer(top, 0) is not OpenSrsAssoc message)
        {
            throw OpenSrsApiException.Malformed();
        }

        var success = OpenSrsFlags.Read(message.Text(OpenSrsKeys.IsSuccess));
        if (success is null
            || !int.TryParse(
                message.Text(OpenSrsKeys.ResponseCode),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var code))
        {
            throw OpenSrsApiException.Malformed();
        }

        var attributes = message.Get(OpenSrsKeys.Attributes) switch
        {
            null => OpenSrsAssoc.Empty,
            OpenSrsAssoc assoc => assoc,
            OpenSrsScalar { Text.Length: 0 } => OpenSrsAssoc.Empty,
            _ => throw OpenSrsApiException.Malformed(),
        };
        return new OpenSrsReply(success.Value, code, attributes);
    }

    /// <summary>
    /// The document type declaration OpenSRS writes: <c>OPS_envelope</c>, optionally with its own system document, and
    /// nothing else. A declaration with an internal subset does not match and is refused by the parser.
    /// </summary>
    /// <returns>The pattern, which keeps the XML declaration in the group <c>declaration</c>.</returns>
    [GeneratedRegex(
        @"\A(?<declaration>\s*<\?xml[^>]*\?>)?\s*<!DOCTYPE OPS_envelope"
        + @"(?:\s+SYSTEM\s+(?:'ops\.dtd'|""ops\.dtd""))?\s*>",
        RegexOptions.CultureInvariant,
        OpenSrsLimits.MatchTimeoutMilliseconds)]
    private static partial Regex OpenSrsDoctype();

    /// <summary>Parses the text, with document type declarations prohibited.</summary>
    /// <param name="text">The document.</param>
    /// <returns>The document.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The text is not well formed, holds a document type declaration or is too large.
    /// </exception>
    private static XDocument Load(string text)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = OpenSrsLimits.MaxReplyBytes,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true,
        };

        try
        {
            using var reader = XmlReader.Create(new StringReader(text), settings);
            return XDocument.Load(reader);
        }
        catch (XmlException)
        {
            throw OpenSrsApiException.Malformed();
        }
    }

    /// <summary>Reads a container element: an associative array, an array or a scalar.</summary>
    /// <param name="element">The element.</param>
    /// <param name="depth">How deep the element is nested.</param>
    /// <returns>The value.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The element is none of the three, is nested too deep or repeats an item name.
    /// </exception>
    private static OpenSrsValue ReadContainer(XElement element, int depth)
    {
        if (depth > OpenSrsLimits.MaxValueDepth)
        {
            throw OpenSrsApiException.Malformed();
        }

        switch (element.Name.LocalName)
        {
            case OpenSrsXmlNames.Assoc:
                var items = new Dictionary<string, OpenSrsValue>(StringComparer.Ordinal);
                foreach (var item in element.Elements())
                {
                    if (item.Name.LocalName != OpenSrsXmlNames.Item
                        || item.Attribute(OpenSrsXmlNames.Key)?.Value is not { } key
                        || !items.TryAdd(key, ReadItem(item, depth + 1)))
                    {
                        throw OpenSrsApiException.Malformed();
                    }
                }

                return new OpenSrsAssoc(items);
            case OpenSrsXmlNames.Array:
                var values = new List<OpenSrsValue>();
                foreach (var item in element.Elements())
                {
                    if (item.Name.LocalName != OpenSrsXmlNames.Item)
                    {
                        throw OpenSrsApiException.Malformed();
                    }

                    values.Add(ReadItem(item, depth + 1));
                }

                return new OpenSrsList(values);
            case OpenSrsXmlNames.Scalar:
                return new OpenSrsScalar(element.Value);
            default:
                throw OpenSrsApiException.Malformed();
        }
    }

    /// <summary>Reads the value of an item: its text, or the one container it holds.</summary>
    /// <param name="item">The item element.</param>
    /// <param name="depth">How deep the item is nested.</param>
    /// <returns>The value.</returns>
    /// <exception cref="OpenSrsApiException">
    /// The item holds text next to a container, or more than one container.
    /// </exception>
    private static OpenSrsValue ReadItem(XElement item, int depth)
    {
        var children = item.Elements().ToList();
        if (children.Count == 0)
        {
            return new OpenSrsScalar(item.Value);
        }

        if (children.Count > 1 || item.Nodes().OfType<XText>().Any(text => !string.IsNullOrWhiteSpace(text.Value)))
        {
            throw OpenSrsApiException.Malformed();
        }

        return ReadContainer(children[0], depth);
    }
}
