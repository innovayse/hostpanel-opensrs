using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>Reads the dates of the OpenSRS XML API.</summary>
internal static class OpenSrsDates
{
    /// <summary>The format of a day in a command and in a listing, for example <c>2027-03-04</c>.</summary>
    public const string DayFormat = "yyyy-MM-dd";

    /// <summary>The format of a date and time in an answer, for example <c>2027-03-04 12:00:00</c>.</summary>
    private const string Format = "yyyy-MM-dd HH:mm:ss";

    /// <summary>Reads a date and time. OpenSRS does not state the time zone, so the plugin reads it as UTC.</summary>
    /// <param name="text">The text of the answer, or <see langword="null"/>.</param>
    /// <returns>The moment, or <see langword="null"/> when the text is missing or does not have the format.</returns>
    public static DateTimeOffset? Parse(string? text)
    {
        if (DateTimeOffset.TryParseExact(
            text,
            Format,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var moment))
        {
            return moment;
        }

        return null;
    }
}
