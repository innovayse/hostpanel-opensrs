namespace Innovayse.Hostpanel.Plugins.OpenSrs.Domain;

/// <summary>An associative array of values, by name. It never changes: <see cref="With"/> makes a copy.</summary>
internal sealed class OpenSrsAssoc : OpenSrsValue
{
    /// <summary>The associative array with no item.</summary>
    public static readonly OpenSrsAssoc Empty = new(new Dictionary<string, OpenSrsValue>(StringComparer.Ordinal));

    /// <summary>The items by name, in the order they were added.</summary>
    private readonly IReadOnlyDictionary<string, OpenSrsValue> _items;

    /// <summary>Initializes a new instance of the <see cref="OpenSrsAssoc"/> class.</summary>
    /// <param name="items">The items by name. The caller hands the dictionary over and never changes it again.</param>
    public OpenSrsAssoc(IReadOnlyDictionary<string, OpenSrsValue> items)
    {
        _items = items;
    }

    /// <summary>Gets the items, in the order they were added.</summary>
    public IEnumerable<KeyValuePair<string, OpenSrsValue>> Items => _items;

    /// <summary>Gets the number of items.</summary>
    public int Count => _items.Count;

    /// <summary>Makes a copy with one item added, or replaced when the name is already there.</summary>
    /// <param name="key">The name of the item.</param>
    /// <param name="value">The value of the item.</param>
    /// <returns>The new associative array.</returns>
    public OpenSrsAssoc With(string key, OpenSrsValue value)
    {
        var copy = new Dictionary<string, OpenSrsValue>(_items, StringComparer.Ordinal)
        {
            [key] = value,
        };
        return new OpenSrsAssoc(copy);
    }

    /// <summary>Reads an item.</summary>
    /// <param name="key">The name of the item.</param>
    /// <returns>The value, or <see langword="null"/> when the item is not there.</returns>
    public OpenSrsValue? Get(string key)
    {
        return _items.TryGetValue(key, out var value) ? value : null;
    }

    /// <summary>Reads a text item.</summary>
    /// <param name="key">The name of the item.</param>
    /// <returns>The text, or <see langword="null"/> when the item is not there or is not a text.</returns>
    public string? Text(string key)
    {
        return Get(key) is OpenSrsScalar scalar ? scalar.Text : null;
    }

    /// <summary>Reads an item that is an associative array.</summary>
    /// <param name="key">The name of the item.</param>
    /// <returns>
    /// The array, or <see langword="null"/> when the item is not there or is not an associative array.
    /// </returns>
    public OpenSrsAssoc? Assoc(string key)
    {
        return Get(key) as OpenSrsAssoc;
    }

    /// <summary>Reads an item that is an array.</summary>
    /// <param name="key">The name of the item.</param>
    /// <returns>The array, or <see langword="null"/> when the item is not there or is not an array.</returns>
    public OpenSrsList? List(string key)
    {
        return Get(key) as OpenSrsList;
    }

    /// <summary>Prints the number of items only, because they can hold secrets.</summary>
    /// <returns>The type name and the count.</returns>
    public override string ToString()
    {
        return $"{nameof(OpenSrsAssoc)} ({_items.Count} items)";
    }
}
