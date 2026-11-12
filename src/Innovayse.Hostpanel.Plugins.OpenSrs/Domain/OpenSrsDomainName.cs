using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>
/// A domain name in the form OpenSRS takes: lower case, ASCII (an internationalized name in its punycode form), without
/// a trailing dot, made of valid labels. It is also the reference the plugin gives the host for a domain, because
/// OpenSRS addresses every domain by its name.
/// </summary>
internal sealed class OpenSrsDomainName
{
    /// <summary>The character that separates the labels of a domain name.</summary>
    private const char LabelSeparator = '.';

    /// <summary>The character a label may hold but may not start or end with.</summary>
    private const char Hyphen = '-';

    /// <summary>The fewest labels of a domain name: a name and a top level domain.</summary>
    private const int MinLabels = 2;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsDomainName"/> class.</summary>
    /// <param name="value">The normalized name.</param>
    private OpenSrsDomainName(string value)
    {
        Value = value;
    }

    /// <summary>Gets the normalized name, lower case and ASCII.</summary>
    public string Value { get; }

    /// <summary>Reads a domain name as the host stores it.</summary>
    /// <param name="text">The name, or <see langword="null"/>.</param>
    /// <returns>The name, or <see langword="null"/> when the text is not a valid domain name.</returns>
    public static OpenSrsDomainName? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string ascii;
        try
        {
            ascii = new IdnMapping().GetAscii(text.Trim().TrimEnd(LabelSeparator)).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (ascii.Length == 0 || ascii.Length > OpenSrsLimits.MaxDomainLength)
        {
            return null;
        }

        var labels = ascii.Split(LabelSeparator);
        if (labels.Length < MinLabels)
        {
            return null;
        }

        foreach (var label in labels)
        {
            if (label.Length > OpenSrsLimits.MaxLabelLength || !IsLabel(label))
            {
                return null;
            }
        }

        return new OpenSrsDomainName(ascii);
    }

    /// <summary>Prints the name.</summary>
    /// <returns>The normalized name.</returns>
    public override string ToString()
    {
        return Value;
    }

    /// <summary>
    /// Tells whether a label is made of lower case letters, digits and hyphens, and neither starts nor ends with a
    /// hyphen. It is a plain scan, so its time is bounded by the length of the label.
    /// </summary>
    /// <param name="label">The label, in lower case.</param>
    /// <returns><see langword="true"/> for a valid label.</returns>
    private static bool IsLabel(string label)
    {
        return label.Length > 0
            && label[0] != Hyphen
            && label[^1] != Hyphen
            && label.All(character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or Hyphen);
    }
}
