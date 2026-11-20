using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;
using Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Infrastructure.Xml;

/// <summary>
/// Reads the XML document OpenSRS answers with. The parser refuses every document type declaration; the one declaration
/// OpenSRS itself writes, which names its own document type and holds no definitions, is taken off the text first, so
/// nothing is ever loaded or expanded. Anything that is not a well formed document of the protocol is malformed, and no
/// text of the document reaches an exception.
/// </summary>
internal static class OpenSrsXmlReader
{
    /// <summary>The start of an XML declaration.</summary>
    private const string DeclarationStart = "<?xml";

    /// <summary>The end of an XML declaration.</summary>
    private const string DeclarationEnd = "?>";

    /// <summary>The start of a document type declaration that names the envelope of the protocol.</summary>
    private const string DoctypeStart = "<!DOCTYPE " + OpenSrsXmlNames.Envelope;

    /// <summary>The keyword that introduces the system identifier of a document type declaration.</summary>
    private const string SystemKeyword = "SYSTEM";

    /// <summary>The character that ends a tag.</summary>
    private const char TagEnd = '>';

    /// <summary>Reads an answer.</summary>
    /// <param name="text">The document.</param>
    /// <returns>What the answer says.</returns>
    /// <exception cref="OpenSrsApiException">The text is not a well formed document of the protocol.</exception>
    public static OpenSrsReply Read(string text)
    {
        var document = Load(WithoutDoctype(text));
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
    /// Takes off the document type declaration OpenSRS writes: <c>OPS_envelope</c>, optionally with its own system
    /// document <c>ops.dtd</c>, and nothing else, after an optional XML declaration that stays. A declaration with an
    /// internal subset, or any other text in its place, is left in the document for the parser to refuse. It is a plain
    /// scan from the start of the text, so its time is bounded by the length of the document.
    /// </summary>
    /// <param name="text">The document.</param>
    /// <returns>The document without the declaration, or the text itself when it holds none of this form.</returns>
    private static string WithoutDoctype(string text)
    {
        var position = SkipWhite(text, 0);
        var kept = 0;
        if (text.AsSpan(position).StartsWith(DeclarationStart, StringComparison.Ordinal))
        {
            var close = text.IndexOf(TagEnd, position);
            if (close < position + DeclarationStart.Length + 1
                || !text.AsSpan(0, close + 1).EndsWith(DeclarationEnd, StringComparison.Ordinal))
            {
                return text;
            }

            kept = close + 1;
            position = SkipWhite(text, kept);
        }

        if (!text.AsSpan(position).StartsWith(DoctypeStart, StringComparison.Ordinal))
        {
            return text;
        }

        position = SkipSystemDocument(text, position + DoctypeStart.Length);
        position = SkipWhite(text, position);
        return position < text.Length && text[position] == TagEnd ? text[..kept] + text[(position + 1)..] : text;
    }

    /// <summary>Skips the optional <c>SYSTEM 'ops.dtd'</c> of a document type declaration, in either quote.</summary>
    /// <param name="text">The document.</param>
    /// <param name="position">Where the declaration continues after its name.</param>
    /// <returns>The position after the system document, or the position itself when there is none.</returns>
    private static int SkipSystemDocument(string text, int position)
    {
        var keyword = SkipWhite(text, position);
        if (keyword == position || !text.AsSpan(keyword).StartsWith(SystemKeyword, StringComparison.Ordinal))
        {
            return position;
        }

        var name = SkipWhite(text, keyword + SystemKeyword.Length);
        if (name == keyword + SystemKeyword.Length)
        {
            return position;
        }

        foreach (var quote in new[] { '\'', '"' })
        {
            var quoted = quote + OpenSrsXmlNames.Dtd + quote;
            if (text.AsSpan(name).StartsWith(quoted, StringComparison.Ordinal))
            {
                return name + quoted.Length;
            }
        }

        return position;
    }

    /// <summary>Skips white space.</summary>
    /// <param name="text">The document.</param>
    /// <param name="position">Where to start.</param>
    /// <returns>The position of the first character that is not white space, or the end of the text.</returns>
    private static int SkipWhite(string text, int position)
    {
        while (position < text.Length && char.IsWhiteSpace(text[position]))
        {
            position++;
        }

        return position;
    }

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
            {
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
            }

            case OpenSrsXmlNames.Array:
            {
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
            }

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
