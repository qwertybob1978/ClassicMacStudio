using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;

namespace ClassicMacIde.Core.RetroLink;

public sealed record RetroLinkOptions
{
    /// <summary>How long to wait for a reply before asking again.</summary>
    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Attempts for requests that are safe to repeat.</summary>
    public int Attempts { get; init; } = 3;

    /// <summary>How long opening or closing a file may take: a floppy drive needs many seconds.</summary>
    public TimeSpan FileTimeout { get; init; } = TimeSpan.FromSeconds(60);

    /// <summary>How long code started with EXEC may run before it returns or stops.</summary>
    public TimeSpan ExecuteTimeout { get; init; } = TimeSpan.FromSeconds(60);
}

/// <summary>
/// The IDE's side of RetroLink. One request runs at a time; log records from the agent arrive at any time and raise
/// <see cref="LogReceived"/>. The session owns the stream and also talks to protocol 1 agents (the Macintosh
/// Serial Agent): then only the operations they advertise are available.
/// </summary>
public sealed class RetroLinkSession : IAsyncDisposable
{
    private readonly IRetroLinkTransport _transport;
    private readonly RetroLinkOptions _options;
    private readonly SemaphoreSlim _commands = new(1, 1);
    private readonly SemaphoreSlim _writes = new(1, 1);
    private readonly Channel<MacStudioAgentFrame> _inbox = Channel.CreateUnbounded<MacStudioAgentFrame>();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task _pump;
    private byte[] _sessionId = [];
    private volatile Channel<byte>? _raw;
    private volatile bool _rawRequested;

    public RetroLinkSession(IRetroLinkTransport transport, RetroLinkOptions? options = null)
    {
        _transport = transport;
        _options = options ?? new RetroLinkOptions();
        _pump = Task.Run(PumpAsync);
    }

    public RetroLinkAgentInfo? Agent { get; private set; }

    public string Description => _transport.Description;

    /// <summary>Raised on a background thread.</summary>
    public event Action<RetroLinkLogRecord>? LogReceived;

    public async Task<RetroLinkAgentInfo> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _commands.WaitAsync(cancellationToken);
        try
        {
            Agent = null;
            _sessionId = RandomNumberGenerator.GetBytes(MacStudioAgentProtocol.SessionIdLength);
            var reply = await RequestAsync(
                RetroLinkMessage.Hello, new byte[] { 1, 2, 1, 0 }, RetroLinkMessage.HelloAck, null,
                _options.ResponseTimeout, _options.Attempts, cancellationToken);
            return Agent = ParseHello(reply.Payload.Span);
        }
        finally
        {
            _commands.Release();
        }
    }

    /// <summary>Stores a file on the target under a plain file name and returns the build id for RUN.</summary>
    public async Task<byte[]> PutAsync(
        ReadOnlyMemory<byte> content,
        string name,
        IProgress<long>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (content.Length == 0) throw new ArgumentException("The file is empty.", nameof(content));
        if (name.Length is 0 or > 31 || name[0] == '.' ||
            name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.')))
        {
            throw new ArgumentException("Use a plain file name of at most 31 letters, digits, '.', '_' and '-'.", nameof(name));
        }

        var agent = Require(RetroLinkCapabilities.Put);
        var chunked = agent.Has(RetroLinkCapabilities.ChunkedPut);
        var buildId = SHA256.HashData(content.Span)[..16];
        var crc = Crc32IsoHdlc.Compute(content.Span);
        var begin = new byte[26 + name.Length];
        buildId.CopyTo(begin, 0);
        BinaryPrimitives.WriteUInt32BigEndian(begin.AsSpan(16), (uint)content.Length);
        BinaryPrimitives.WriteUInt32BigEndian(begin.AsSpan(20), crc);
        begin[24] = (byte)(chunked ? 2 : 1);
        begin[25] = (byte)name.Length;
        Encoding.ASCII.GetBytes(name, begin.AsSpan(26));

        await _commands.WaitAsync(cancellationToken);
        try
        {
            _rawRequested = !chunked;
            var ready = await RequestAsync(
                RetroLinkMessage.PutBegin, begin, RetroLinkMessage.Ready, null,
                _options.FileTimeout, 1, cancellationToken);
            CheckResult(ready.Payload.Span, 0, "The agent refused the file");
            var complete = chunked
                ? await SendChunksAsync(content, buildId, progress, cancellationToken)
                : await SendXModemAsync(content, buildId, progress, cancellationToken);
            var span = complete.Payload.Span;
            if (span.Length != 21 || !span[..16].SequenceEqual(buildId))
                throw new InvalidDataException("The agent returned a malformed PUT_COMPLETE.");
            CheckResult(span, 16, "The transfer failed");
            if (BinaryPrimitives.ReadUInt32BigEndian(span[17..]) != crc)
                throw new InvalidDataException("The agent verified a different checksum.");
            progress?.Report(content.Length);
            return buildId;
        }
        finally
        {
            _rawRequested = false;
            _raw = null;
            _commands.Release();
        }
    }

    public Task RunAsync(ReadOnlyMemory<byte> buildId, CancellationToken cancellationToken = default) =>
        BuildCommandAsync(RetroLinkCapabilities.Run, RetroLinkMessage.Run, RetroLinkMessage.RunResult, buildId, cancellationToken);

    public Task StopAsync(ReadOnlyMemory<byte> buildId, CancellationToken cancellationToken = default) =>
        BuildCommandAsync(RetroLinkCapabilities.Stop, RetroLinkMessage.Stop, RetroLinkMessage.StopResult, buildId, cancellationToken);

    public async Task<byte[]> ReadMemoryAsync(uint address, int length, CancellationToken cancellationToken = default)
    {
        var agent = Require(RetroLinkCapabilities.MemoryRead);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, 1 << 20);
        var result = new byte[length];
        for (var done = 0; done < length;)
        {
            var count = Math.Min(length - done, agent.MaximumPayload - 5);
            var request = new byte[6];
            var at = address + (uint)done;
            BinaryPrimitives.WriteUInt32BigEndian(request, at);
            BinaryPrimitives.WriteUInt16BigEndian(request.AsSpan(4), (ushort)count);
            var reply = await CommandAsync(
                RetroLinkMessage.MemoryRead, request, RetroLinkMessage.MemoryData, AtAddress(at), cancellationToken);
            CheckResult(reply.Payload.Span, 4, $"Memory at ${at:X4} cannot be read");
            if (reply.Payload.Length != 5 + count) throw new InvalidDataException("Short MEM_DATA reply.");
            reply.Payload.Span[5..].CopyTo(result.AsSpan(done));
            done += count;
        }

        return result;
    }

    public async Task WriteMemoryAsync(uint address, ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        var agent = Require(RetroLinkCapabilities.MemoryWrite);
        for (var done = 0; done < data.Length;)
        {
            var count = Math.Min(data.Length - done, agent.MaximumPayload - 4);
            var request = new byte[4 + count];
            var at = address + (uint)done;
            BinaryPrimitives.WriteUInt32BigEndian(request, at);
            data.Slice(done, count).Span.CopyTo(request.AsSpan(4));
            var reply = await CommandAsync(
                RetroLinkMessage.MemoryWrite, request, RetroLinkMessage.MemoryAck, AtAddress(at), cancellationToken);
            CheckResult(reply.Payload.Span, 4, $"Memory at ${at:X4} cannot be written");
            done += count;
        }
    }

    public async Task<IReadOnlyList<RetroLinkRegister>> ReadRegistersAsync(CancellationToken cancellationToken = default)
    {
        Require(RetroLinkCapabilities.Registers);
        var reply = await CommandAsync(
            RetroLinkMessage.RegistersRead, default, RetroLinkMessage.Registers, null, cancellationToken);
        var span = reply.Payload.Span;
        CheckResult(span, 0, "The registers cannot be read");
        var registers = new List<RetroLinkRegister>();
        var offset = 2;
        for (var index = 0; index < span[1]; index++)
        {
            if (offset >= span.Length || offset + 1 + span[offset] + 4 > span.Length)
                throw new InvalidDataException("Malformed REGS reply.");
            var nameLength = span[offset++];
            var name = Encoding.ASCII.GetString(span.Slice(offset, nameLength));
            offset += nameLength;
            registers.Add(new RetroLinkRegister(name, BinaryPrimitives.ReadUInt32BigEndian(span[offset..])));
            offset += 4;
        }

        return registers;
    }

    /// <summary>Calls code on the target and waits until it returns or hits a breakpoint.</summary>
    public Task<RetroLinkExecution> ExecuteAsync(uint address, CancellationToken cancellationToken = default)
    {
        Require(RetroLinkCapabilities.Execute);
        var request = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(request, address);
        return ExecuteCoreAsync(RetroLinkMessage.Execute, request, cancellationToken);
    }

    /// <summary>Continues after a breakpoint.</summary>
    public Task<RetroLinkExecution> ResumeAsync(CancellationToken cancellationToken = default)
    {
        Require(RetroLinkCapabilities.Breakpoints);
        return ExecuteCoreAsync(RetroLinkMessage.Resume, default, cancellationToken);
    }

    public Task SetBreakpointAsync(uint address, CancellationToken cancellationToken = default) =>
        BreakpointAsync(RetroLinkMessage.BreakpointSet, address, cancellationToken);

    public Task ClearBreakpointAsync(uint address, CancellationToken cancellationToken = default) =>
        BreakpointAsync(RetroLinkMessage.BreakpointClear, address, cancellationToken);

    /// <summary>Sends text to the program's console input (ASCII; a full buffer on the target is an error).</summary>
    public async Task SendConsoleAsync(string text, CancellationToken cancellationToken = default)
    {
        Require(RetroLinkCapabilities.Console);
        var bytes = Encoding.ASCII.GetBytes(text);
        for (var done = 0; done < bytes.Length; done += 32)
        {
            var chunk = bytes.AsMemory(done, Math.Min(32, bytes.Length - done));
            var reply = await CommandAsync(
                RetroLinkMessage.ConsoleInput, chunk, RetroLinkMessage.ConsoleAck, null, cancellationToken, attempts: 1);
            CheckResult(reply.Payload.Span, 0, "The console input was not accepted");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_lifetime.IsCancellationRequested) return;
        if (Agent is not null)
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                await WriteAsync(RetroLinkMessage.Disconnect, default, timeout.Token);
            }
            catch (Exception error) when (error is IOException or ObjectDisposedException or OperationCanceledException)
            {
                // The link is already gone.
            }
        }

        Agent = null;
        await _lifetime.CancelAsync();
        await _transport.DisposeAsync();
        // A blocking pipe read cannot always be cancelled; do not wait for it forever.
        await Task.WhenAny(_pump, Task.Delay(TimeSpan.FromSeconds(1)));
    }

    private async Task PumpAsync()
    {
        var decoder = new MacStudioAgentFrameDecoder();
        var buffer = new byte[512];
        Exception? failure = null;
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                var read = await _transport.Stream.ReadAsync(buffer, _lifetime.Token);
                if (read == 0) break;
                for (var index = 0; index < read; index++)
                {
                    _raw?.Writer.TryWrite(buffer[index]);
                    foreach (var frame in decoder.Append(buffer.AsSpan(index, 1)))
                        await DispatchAsync(frame);
                }
            }
        }
        catch (Exception error)
        {
            failure = error;
        }
        finally
        {
            var closed = new IOException("The RetroLink connection closed.", failure);
            _inbox.Writer.TryComplete(closed);
            _raw?.Writer.TryComplete(closed);
        }
    }

    private async Task DispatchAsync(MacStudioAgentFrame frame)
    {
        if (!frame.SessionId.Span.SequenceEqual(_sessionId)) return;
        if (frame.MessageType == (byte)RetroLinkMessage.DebugRecord)
        {
            var span = frame.Payload.Span;
            if (span.Length < 7 || BinaryPrimitives.ReadUInt16BigEndian(span[5..]) != span.Length - 7) return;
            var record = new RetroLinkLogRecord(
                BinaryPrimitives.ReadUInt32BigEndian(span), span[4], Encoding.ASCII.GetString(span[7..]));
            var ack = new byte[5];
            span[..4].CopyTo(ack);
            await WriteAsync(RetroLinkMessage.DebugAck, ack, _lifetime.Token);
            LogReceived?.Invoke(record);
            return;
        }

        // XMODEM starts with the byte after an accepting READY, so the raw copy must begin here.
        if (_rawRequested && frame.MessageType == (byte)RetroLinkMessage.Ready &&
            frame.Payload.Length == 1 && frame.Payload.Span[0] == 0)
        {
            _raw = Channel.CreateUnbounded<byte>();
            _rawRequested = false;
        }

        _inbox.Writer.TryWrite(frame);
    }

    private async Task WriteAsync(RetroLinkMessage type, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken) =>
        await WriteBytesAsync(
            MacStudioAgentProtocol.Encode(new MacStudioAgentFrame((byte)type, _sessionId, payload)), cancellationToken);

    private async Task WriteBytesAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        await _writes.WaitAsync(cancellationToken);
        try
        {
            await _transport.Stream.WriteAsync(bytes, cancellationToken);
            await _transport.Stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _writes.Release();
        }
    }

    /// <summary>Waits for a reply of the expected type; other frames (late replies of an earlier attempt) are dropped.</summary>
    private async Task<MacStudioAgentFrame> ReadReplyAsync(
        RetroLinkMessage expected, Func<ReadOnlyMemory<byte>, bool>? matches, CancellationToken cancellationToken)
    {
        while (true)
        {
            MacStudioAgentFrame frame;
            try
            {
                frame = await _inbox.Reader.ReadAsync(cancellationToken);
            }
            catch (ChannelClosedException error)
            {
                throw new IOException("The RetroLink connection closed.", error.InnerException);
            }

            var payload = frame.Payload.Span;
            if (frame.MessageType == (byte)RetroLinkMessage.Error && payload.Length >= 4)
            {
                var code = BinaryPrimitives.ReadUInt16BigEndian(payload);
                var reason = Encoding.ASCII.GetString(payload.Slice(4, Math.Min(payload[3], payload.Length - 4)));
                throw new RetroLinkException($"The agent rejected the request ({code}): {reason}", code);
            }

            if (frame.MessageType == (byte)expected && (matches is null || matches(frame.Payload))) return frame;
        }
    }

    private async Task<MacStudioAgentFrame> RequestAsync(
        RetroLinkMessage type,
        ReadOnlyMemory<byte> payload,
        RetroLinkMessage expected,
        Func<ReadOnlyMemory<byte>, bool>? matches,
        TimeSpan timeout,
        int attempts,
        CancellationToken cancellationToken)
    {
        while (_inbox.Reader.TryRead(out _))
        {
        }

        for (var attempt = 1; ; attempt++)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(timeout);
            try
            {
                await WriteAsync(type, payload, limit.Token);
                return await ReadReplyAsync(expected, matches, limit.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt >= attempts)
                    throw new TimeoutException($"The agent did not answer {type} after {attempt} attempt(s).");
            }
        }
    }

    private async Task<MacStudioAgentFrame> CommandAsync(
        RetroLinkMessage type,
        ReadOnlyMemory<byte> payload,
        RetroLinkMessage expected,
        Func<ReadOnlyMemory<byte>, bool>? matches,
        CancellationToken cancellationToken,
        int? attempts = null)
    {
        await _commands.WaitAsync(cancellationToken);
        try
        {
            return await RequestAsync(
                type, payload, expected, matches, _options.ResponseTimeout, attempts ?? _options.Attempts, cancellationToken);
        }
        finally
        {
            _commands.Release();
        }
    }

    private static Func<ReadOnlyMemory<byte>, bool> AtAddress(uint address) =>
        payload => payload.Length >= 5 && BinaryPrimitives.ReadUInt32BigEndian(payload.Span) == address;

    private RetroLinkAgentInfo Require(RetroLinkCapabilities capability)
    {
        var agent = Agent ?? throw new InvalidOperationException("Not connected to an agent.");
        return agent.Has(capability)
            ? agent
            : throw new NotSupportedException($"The agent '{agent.Name}' does not offer {capability}.");
    }

    private static void CheckResult(ReadOnlySpan<byte> payload, int offset, string what)
    {
        if (payload.Length <= offset) throw new InvalidDataException("The agent returned a short reply.");
        if (payload[offset] != 0)
            throw new RetroLinkException($"{what}: {(RetroLinkResult)payload[offset]}.", payload[offset]);
    }

    private async Task<MacStudioAgentFrame> SendChunksAsync(
        ReadOnlyMemory<byte> content, byte[] buildId, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        // Small blocks keep a slow link responsive: a retry never costs more than a second at 2400 baud.
        var block = Math.Min(Agent!.MaximumPayload - 4, 512);
        var offset = 0;
        var stalls = 0;
        while (true)
        {
            var count = Math.Min(block, content.Length - offset);
            var request = new byte[4 + count];
            BinaryPrimitives.WriteUInt32BigEndian(request, (uint)offset);
            content.Slice(offset, count).Span.CopyTo(request.AsSpan(4));
            var last = offset + count == content.Length;
            var expectedNext = (uint)(offset + count);
            var reply = await RequestAsync(
                RetroLinkMessage.PutData, request,
                last ? RetroLinkMessage.PutComplete : RetroLinkMessage.PutDataAck,
                last
                    ? null
                    : payload => payload.Length == 5 &&
                        (payload.Span[4] != 0 || BinaryPrimitives.ReadUInt32BigEndian(payload.Span) >= expectedNext),
                last ? _options.FileTimeout : _options.ResponseTimeout, _options.Attempts, cancellationToken);
            if (last)
            {
                if (!reply.Payload.Span[..Math.Min(16, reply.Payload.Length)].SequenceEqual(buildId) && ++stalls < _options.Attempts)
                    continue;
                return reply;
            }

            CheckResult(reply.Payload.Span, 4, "The agent stopped the transfer");
            var next = (int)BinaryPrimitives.ReadUInt32BigEndian(reply.Payload.Span);
            if (next > content.Length) throw new InvalidDataException("The agent acknowledged more than was sent.");
            offset = next;
            progress?.Report(offset);
        }
    }

    private async Task<MacStudioAgentFrame> SendXModemAsync(
        ReadOnlyMemory<byte> content, byte[] buildId, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        var raw = _raw ?? throw new InvalidDataException("The agent did not accept the XMODEM transfer.");
        using var source = new MemoryStream(content.ToArray(), writable: false);
        await new XModemCrcSender().SendAsync(source, new RawStream(this, raw.Reader), content.Length, cancellationToken, progress);
        _raw = null;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(_options.FileTimeout);
        try
        {
            return await ReadReplyAsync(
                RetroLinkMessage.PutComplete,
                payload => payload.Length >= 16 && payload.Span[..16].SequenceEqual(buildId), limit.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The agent did not report the end of the transfer.");
        }
    }

    private async Task BuildCommandAsync(
        RetroLinkCapabilities capability, RetroLinkMessage request, RetroLinkMessage response,
        ReadOnlyMemory<byte> buildId, CancellationToken cancellationToken)
    {
        Require(capability);
        if (buildId.Length != 16) throw new ArgumentException("A build id has 16 bytes.", nameof(buildId));
        var reply = await CommandAsync(
            request, buildId, response,
            payload => payload.Length == 17 && payload.Span[..16].SequenceEqual(buildId.Span), cancellationToken, attempts: 1);
        if (reply.Payload.Span[16] != 0)
            throw new RetroLinkException($"{request} failed (result {reply.Payload.Span[16]}).", reply.Payload.Span[16]);
    }

    private async Task<RetroLinkExecution> ExecuteCoreAsync(
        RetroLinkMessage type, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        await _commands.WaitAsync(cancellationToken);
        try
        {
            // Never repeated: running code twice is not harmless.
            var reply = await RequestAsync(
                type, payload, RetroLinkMessage.ExecuteResult, null, _options.ExecuteTimeout, 1, cancellationToken);
            var span = reply.Payload.Span;
            if (span.Length != 9) throw new InvalidDataException("Malformed EXEC_RESULT.");
            var stop = (RetroLinkStop)span[4];
            return stop == RetroLinkStop.Failed
                ? throw new RetroLinkException("The agent could not run the code.", span[4])
                : new RetroLinkExecution(stop, BinaryPrimitives.ReadUInt32BigEndian(span[5..]));
        }
        finally
        {
            _commands.Release();
        }
    }

    private async Task BreakpointAsync(RetroLinkMessage type, uint address, CancellationToken cancellationToken)
    {
        Require(RetroLinkCapabilities.Breakpoints);
        var request = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(request, address);
        var reply = await CommandAsync(type, request, RetroLinkMessage.BreakpointAck, AtAddress(address), cancellationToken);
        CheckResult(reply.Payload.Span, 4, $"The breakpoint at ${address:X4} was refused");
    }

    private static RetroLinkAgentInfo ParseHello(ReadOnlySpan<byte> payload)
    {
        if (payload.Length < 20 || payload[0] is not (1 or 2))
            throw new InvalidDataException("The agent sent an unusable HELLO_ACK.");
        var version = payload[0];
        var capabilities = (RetroLinkCapabilities)BinaryPrimitives.ReadUInt32BigEndian(payload[8..]);
        var machine = BinaryPrimitives.ReadUInt16BigEndian(payload[6..]);
        var maximum = 1024;
        var name = version == 1 ? $"MSAG 1 agent (machine ${machine:X4})" : string.Empty;
        if (version == 2)
        {
            if (payload.Length < 23 || payload.Length != 23 + payload[22])
                throw new InvalidDataException("Malformed protocol 2 HELLO_ACK.");
            maximum = BinaryPrimitives.ReadUInt16BigEndian(payload[20..]);
            if (maximum is < 64 or > MacStudioAgentProtocol.MaximumPayloadSize)
                throw new InvalidDataException($"The agent's payload limit {maximum} is out of range.");
            name = Encoding.ASCII.GetString(payload[23..]);
        }

        return new RetroLinkAgentInfo(
            version,
            $"{payload[1]}.{payload[2]}.{payload[3]}",
            machine,
            capabilities,
            BinaryPrimitives.ReadUInt32BigEndian(payload[12..]),
            BinaryPrimitives.ReadUInt32BigEndian(payload[16..]),
            maximum,
            name);
    }

    /// <summary>The XMODEM sender's view of the link: raw bytes in, raw bytes out.</summary>
    private sealed class RawStream(RetroLinkSession session, ChannelReader<byte> reader) : Stream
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

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!await reader.WaitToReadAsync(cancellationToken)) return 0;
            var count = 0;
            while (count < buffer.Length && reader.TryRead(out var value)) buffer.Span[count++] = value;
            return count;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            new(session.WriteBytesAsync(buffer, cancellationToken));

        public override void Write(byte[] buffer, int offset, int count) =>
            WriteAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

        public override void Flush()
        {
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
