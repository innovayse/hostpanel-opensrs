namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>A text value.</summary>
internal sealed class OpenSrsScalar : OpenSrsValue
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsScalar"/> class.</summary>
    /// <param name="text">The text, which can be empty.</param>
    public OpenSrsScalar(string text)
    {
        Text = text;
    }

    /// <summary>Gets the text.</summary>
    public string Text { get; }

    /// <summary>Makes the scalar of a flag.</summary>
    /// <param name="on">Whether the flag is on.</param>
    /// <returns>The scalar <c>1</c> for a flag that is on and <c>0</c> for one that is off.</returns>
    public static OpenSrsScalar Flag(bool on)
    {
        return new OpenSrsScalar(on ? OpenSrsKeys.FlagOn : OpenSrsKeys.FlagOff);
    }

    /// <summary>Prints the type only, because the text can be a secret.</summary>
    /// <returns>The type name.</returns>
    public override string ToString()
    {
        return nameof(OpenSrsScalar);
    }
}
