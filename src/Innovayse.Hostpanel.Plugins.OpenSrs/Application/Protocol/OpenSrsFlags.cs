namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>Reads the flags of the OpenSRS XML API.</summary>
internal static class OpenSrsFlags
{
    /// <summary>Reads a flag.</summary>
    /// <param name="text">The text of the answer, or <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> for <c>1</c>, <see langword="false"/> for <c>0</c>, otherwise <see langword="null"/>.
    /// </returns>
    public static bool? Read(string? text)
    {
        return text switch
        {
            OpenSrsKeys.FlagOn => true,
            OpenSrsKeys.FlagOff => false,
            _ => null,
        };
    }
}
