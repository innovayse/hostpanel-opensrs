namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// A stream that never ends and fails the test the moment more than a given number of bytes are read from it, so a
/// reader that does not bound its input cannot pass by luck.
/// </summary>
internal sealed class EndlessStream : Stream
{
    /// <summary>The most bytes a reader may take before the stream fails.</summary>
    private readonly long _failAfter;

    /// <summary>How many bytes have been handed out.</summary>
    private long _served;

    /// <summary>Initializes a new instance of the <see cref="EndlessStream"/> class.</summary>
    /// <param name="failAfter">The most bytes a reader may take; the read that would pass it throws.</param>
    public EndlessStream(long failAfter)
    {
        _failAfter = failAfter;
    }

    /// <summary>Gets a value that says the stream can be read.</summary>
    public override bool CanRead => true;

    /// <summary>Gets a value that says the stream cannot seek.</summary>
    public override bool CanSeek => false;

    /// <summary>Gets a value that says the stream cannot be written.</summary>
    public override bool CanWrite => false;

    /// <summary>Gets the length, which is not known.</summary>
    public override long Length => throw new NotSupportedException();

    /// <summary>Gets or sets the position, which a stream that cannot seek does not have.</summary>
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Fills a buffer with text bytes, or fails when the reader has taken more than it may.</summary>
    /// <param name="buffer">The buffer to fill.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The number of bytes written, always the size of the buffer.</returns>
    /// <exception cref="InvalidOperationException">The reader asked for more than the stream lets it take.</exception>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult(Read(buffer.Span));
    }

    /// <summary>Fills a buffer with text bytes, or fails when the reader has taken more than it may.</summary>
    /// <param name="buffer">The buffer to fill.</param>
    /// <returns>The number of bytes written, always the size of the buffer.</returns>
    /// <exception cref="InvalidOperationException">The reader asked for more than the stream lets it take.</exception>
    public override int Read(Span<byte> buffer)
    {
        _served += buffer.Length;
        if (_served > _failAfter)
        {
            throw new InvalidOperationException("The reader took more bytes than it may.");
        }

        buffer.Fill((byte)'a');
        return buffer.Length;
    }

    /// <summary>Fills an array with text bytes, or fails when the reader has taken more than it may.</summary>
    /// <param name="buffer">The array.</param>
    /// <param name="offset">Where to start.</param>
    /// <param name="count">How many bytes to write.</param>
    /// <returns>The number of bytes written, always <paramref name="count"/>.</returns>
    /// <exception cref="InvalidOperationException">The reader asked for more than the stream lets it take.</exception>
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <summary>Does nothing, because nothing is written.</summary>
    public override void Flush()
    {
    }

    /// <summary>Seeking is not supported.</summary>
    /// <param name="offset">The offset.</param>
    /// <param name="origin">The origin.</param>
    /// <returns>Never returns.</returns>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    /// <summary>Setting the length is not supported.</summary>
    /// <param name="value">The length.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    /// <summary>Writing is not supported.</summary>
    /// <param name="buffer">The array.</param>
    /// <param name="offset">Where to start.</param>
    /// <param name="count">How many bytes.</param>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }
}
