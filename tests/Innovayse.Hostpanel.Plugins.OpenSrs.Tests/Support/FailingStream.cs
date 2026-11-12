namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// A stream whose every read fails with a given exception, as a connection that breaks mid-body does.
/// </summary>
internal sealed class FailingStream : Stream
{
    /// <summary>The exception every read throws.</summary>
    private readonly Exception _failure;

    /// <summary>Initializes a new instance of the <see cref="FailingStream"/> class.</summary>
    /// <param name="failure">The exception every read throws.</param>
    public FailingStream(Exception failure)
    {
        _failure = failure;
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

    /// <summary>Fails the read.</summary>
    /// <param name="buffer">The buffer, which is not filled.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Never returns.</returns>
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        throw _failure;
    }

    /// <summary>Fails the read.</summary>
    /// <param name="buffer">The array, which is not filled.</param>
    /// <param name="offset">Where to start.</param>
    /// <param name="count">How many bytes to read.</param>
    /// <returns>Never returns.</returns>
    public override int Read(byte[] buffer, int offset, int count)
    {
        throw _failure;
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
