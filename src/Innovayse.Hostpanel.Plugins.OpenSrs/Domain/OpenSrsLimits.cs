namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>The limits the OpenSRS XML API sets and the plugin keeps to.</summary>
internal static class OpenSrsLimits
{
    /// <summary>The shortest registration or renewal period, in years.</summary>
    public const int MinYears = 1;

    /// <summary>The longest registration or renewal period, in years.</summary>
    public const int MaxYears = 10;

    /// <summary>The position of the first nameserver of a command; positions start at 1 and have no gap.</summary>
    public const int FirstSortOrder = 1;

    /// <summary>The most names a request for suggestions asks for; OpenSRS answers 1 to 100.</summary>
    public const int MaxSuggestions = 100;

    /// <summary>The longest domain name, in characters, in its ASCII form.</summary>
    public const int MaxDomainLength = 253;

    /// <summary>The longest label of a domain name, in characters, in its ASCII form.</summary>
    public const int MaxLabelLength = 63;

    /// <summary>The most bytes of an answer the plugin reads before it refuses the answer as malformed.</summary>
    public const int MaxReplyBytes = 4 * 1024 * 1024;

    /// <summary>The longest the plugin waits for the answer of OpenSRS, for its headers and for its body.</summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The deepest nesting of values the plugin reads in an answer.</summary>
    public const int MaxValueDepth = 16;

    /// <summary>
    /// The length of the user name of the registrant profile an order creates; OpenSRS takes 3 to 20 characters.
    /// </summary>
    public const int ProfileUsernameLength = 16;

    /// <summary>
    /// The length of the password of the registrant profile an order creates; OpenSRS takes 10 to 20 characters.
    /// </summary>
    public const int ProfilePasswordLength = 20;
}
