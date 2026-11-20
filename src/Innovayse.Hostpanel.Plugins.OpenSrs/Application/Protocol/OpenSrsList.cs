namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application.Protocol;

/// <summary>An array of values, in order.</summary>
internal sealed class OpenSrsList : OpenSrsValue
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsList"/> class.</summary>
    /// <param name="items">The values, in order; empty for an empty array.</param>
    public OpenSrsList(IReadOnlyList<OpenSrsValue> items)
    {
        Items = items;
    }

    /// <summary>Gets the values, in order.</summary>
    public IReadOnlyList<OpenSrsValue> Items { get; }

    /// <summary>Prints the number of values only, because they can hold secrets.</summary>
    /// <returns>The type name and the count.</returns>
    public override string ToString()
    {
        return $"{nameof(OpenSrsList)} ({Items.Count} items)";
    }
}
