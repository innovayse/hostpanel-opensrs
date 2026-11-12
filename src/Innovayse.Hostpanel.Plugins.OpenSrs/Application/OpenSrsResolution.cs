namespace Innovayse.Hostpanel.Plugins.OpenSrs.Application;

/// <summary>
/// The outcome of looking for the domain an operation names: found, not held, or not allowed to look.
/// </summary>
internal sealed class OpenSrsResolution
{
    /// <summary>Initializes a new instance of the <see cref="OpenSrsResolution"/> class.</summary>
    /// <param name="held">The domain, or <see langword="null"/> when it was not found.</param>
    /// <param name="isDenied">Whether the account is not configured, so nothing was asked.</param>
    private OpenSrsResolution(OpenSrsHeldDomain? held, bool isDenied)
    {
        Held = held;
        IsDenied = isDenied;
    }

    /// <summary>Gets the domain, or <see langword="null"/> when it was not found.</summary>
    public OpenSrsHeldDomain? Held { get; }

    /// <summary>Gets a value that says the account is not configured, so nothing was asked.</summary>
    public bool IsDenied { get; }

    /// <summary>Builds the outcome of a domain that was found.</summary>
    /// <param name="held">The domain.</param>
    /// <returns>The outcome.</returns>
    public static OpenSrsResolution Found(OpenSrsHeldDomain held)
    {
        return new OpenSrsResolution(held, false);
    }

    /// <summary>Builds the outcome of a domain the reseller does not hold.</summary>
    /// <returns>The outcome.</returns>
    public static OpenSrsResolution Missing()
    {
        return new OpenSrsResolution(null, false);
    }

    /// <summary>Builds the outcome of an account that is not configured.</summary>
    /// <returns>The outcome.</returns>
    public static OpenSrsResolution Denied()
    {
        return new OpenSrsResolution(null, true);
    }
}
