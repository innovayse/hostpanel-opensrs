using System.Net;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// The body of an answer that never ends: it hands out an <see cref="EndlessStream"/>, and it can declare a length
/// or leave it out, as a chunked answer does.
/// </summary>
internal sealed class EndlessContent : HttpContent
{
    /// <summary>The length the answer declares, or <see langword="null"/> for none.</summary>
    private readonly long? _declaredLength;

    /// <summary>The most bytes the reader may take from the stream.</summary>
    private readonly long _failAfter;

    /// <summary>Initializes a new instance of the <see cref="EndlessContent"/> class.</summary>
    /// <param name="declaredLength">The length the answer declares, or <see langword="null"/> for none.</param>
    /// <param name="failAfter">The most bytes the reader may take from the stream.</param>
    public EndlessContent(long? declaredLength, long failAfter)
    {
        _declaredLength = declaredLength;
        _failAfter = failAfter;
    }

    /// <summary>Opens the stream the reader takes the body from.</summary>
    /// <returns>The stream that never ends.</returns>
    protected override Task<Stream> CreateContentReadStreamAsync()
    {
        return Task.FromResult<Stream>(new EndlessStream(_failAfter));
    }

    /// <summary>Writing the body to a stream is not supported: the tests only read it.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="context">The transport context.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="NotSupportedException">Always.</exception>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        throw new NotSupportedException();
    }

    /// <summary>Tells the length: the one declared, or none.</summary>
    /// <param name="length">The declared length, or zero when there is none.</param>
    /// <returns><see langword="true"/> when a length is declared.</returns>
    protected override bool TryComputeLength(out long length)
    {
        length = _declaredLength ?? 0;
        return _declaredLength is not null;
    }
}
