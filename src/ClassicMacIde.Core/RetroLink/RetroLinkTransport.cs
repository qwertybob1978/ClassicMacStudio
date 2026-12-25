using System.Net;
using System.Net.Sockets;

namespace ClassicMacIde.Core.RetroLink;

/// <summary>A byte link to an agent: a COM port, a TCP connection (emulators) or a process's pipes.</summary>
public interface IRetroLinkTransport : IAsyncDisposable
{
    string Description { get; }

    Stream Stream { get; }
}

public sealed class StreamRetroLinkTransport(Stream stream, string description, Action? onDispose = null) : IRetroLinkTransport
{
    public string Description { get; } = description;

    public Stream Stream { get; } = stream;

    public async ValueTask DisposeAsync()
    {
        await Stream.DisposeAsync();
        onDispose?.Invoke();
    }
}

/// <summary>
/// TCP for emulators' virtual serial ports. Listening is bound to 127.0.0.1 only, so nothing else on the network can
/// reach the link.
/// </summary>
public static class TcpRetroLink
{
    public static async Task<IRetroLinkTransport> ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        var client = new TcpClient { NoDelay = true };
        try
        {
            await client.ConnectAsync(host, port, cancellationToken);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        return new StreamRetroLinkTransport(client.GetStream(), $"TCP {host}:{port}", client.Dispose);
    }

    /// <summary>Waits for an emulator that connects to the IDE. Port 0 picks a free port (see <see cref="Listener.Port"/>).</summary>
    public static Listener Listen(int port = 0) => new(port);

    public sealed class Listener : IDisposable
    {
        private readonly TcpListener _listener;

        internal Listener(int port)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start(1);
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public async Task<IRetroLinkTransport> AcceptAsync(CancellationToken cancellationToken = default)
        {
            var client = await _listener.AcceptTcpClientAsync(cancellationToken);
            client.NoDelay = true;
            return new StreamRetroLinkTransport(client.GetStream(), $"TCP 127.0.0.1:{Port}", client.Dispose);
        }

        public void Dispose() => _listener.Stop();
    }
}

/// <summary>One stream made of a readable and a writable one (the pipes of a process).</summary>
public sealed class DuplexStream(Stream input, Stream output) : Stream
{
    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => input.Read(buffer, offset, count);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        input.ReadAsync(buffer, cancellationToken);

    public override void Write(byte[] buffer, int offset, int count) => output.Write(buffer, offset, count);

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
        output.WriteAsync(buffer, cancellationToken);

    public override void Flush() => output.Flush();

    public override Task FlushAsync(CancellationToken cancellationToken) => output.FlushAsync(cancellationToken);

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            output.Dispose();
            input.Dispose();
        }

        base.Dispose(disposing);
    }
}
