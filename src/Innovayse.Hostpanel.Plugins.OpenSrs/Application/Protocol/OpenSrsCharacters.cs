namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>
/// Tells whether a text can be sent to OpenSRS at all. A text that cannot is a fault of the input that no retry will
/// mend, so the plugin finds it before it sends anything and refuses, instead of failing the call again and again.
/// </summary>
internal static class OpenSrsCharacters
{
    /// <summary>The first printable ASCII character, the space; the control characters lie below it.</summary>
    private const char FirstPrintable = ' ';

    /// <summary>The last printable ASCII character.</summary>
    private const char LastPrintable = '~';

    /// <summary>
    /// Tells whether an XML 1.0 document can carry a text: only tab, line feed, carriage return and the characters from
    /// the space up, with no lone surrogate and without the two last code points of the basic plane. This is the rule
    /// the XML writer applies, so a text that passes is never turned into a failure there.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/>, which is carried as nothing.</param>
    /// <returns><see langword="true"/> when every character can be written in an XML document.</returns>
    public static bool IsCarriedByXml(string? text)
    {
        if (text is null)
        {
            return true;
        }

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsHighSurrogate(character) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                index++;
            }
            else if (!IsXmlCharacter(character))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Tells whether a text is made of printable ASCII only, so it can be the value of an HTTP header without being
    /// rejected or reinterpreted.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when every character is printable ASCII.</returns>
    public static bool IsPrintableAscii(string text)
    {
        return text.All(character => character is >= FirstPrintable and <= LastPrintable);
    }

    /// <summary>Tells whether a character that is not half of a surrogate pair is allowed in an XML document.</summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a character of the XML 1.0 character set.</returns>
    private static bool IsXmlCharacter(char character)
    {
        return character is '\t' or '\n' or '\r'
            || character is >= FirstPrintable and <= '\uD7FF'
            || character is >= '\uE000' and <= '\uFFFD';
    }
}
