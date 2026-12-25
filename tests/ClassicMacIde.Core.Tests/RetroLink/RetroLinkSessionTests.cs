using System.Buffers.Binary;
using ClassicMacIde.Core.RetroLink;

namespace ClassicMacIde.Core.Tests.RetroLink;

/// <summary>The session against a scripted peer over loopback TCP: protocol 1 agents, retries and errors.</summary>
public sealed class RetroLinkSessionTests
{
    private static readonly RetroLinkOptions Quick = new() { ResponseTimeout = TimeSpan.FromMilliseconds(300) };

    [Fact]
    public async Task AProtocol1AgentKeepsItsMeaningAndReceivesFilesOverXModem()
    {
        using var listener = TcpRetroLink.Listen();
        var content = Enumerable.Range(0, 300).Select(i => (byte)i).ToArray();
        var received = new List<byte>();
        var peer = Task.Run(async () =>
        {
            await using var link = await TcpRetroLink.ConnectAsync("127.0.0.1", listener.Port);
            var agent = new Peer(link.Stream);
            var hello = await agent.ReadAsync();
            Assert.Equal(new byte[] { 1, 2, 1, 0 }, hello.Payload.ToArray());
            await agent.SendAsync(hello, RetroLinkMessage.HelloAck, HelloAck(1, 7));

            var begin = await agent.ReadAsync();
            Assert.Equal(1, begin.Payload.Span[24]); // XMODEM
            await agent.SendAsync(begin, RetroLinkMessage.Ready, [0]);
            await link.Stream.WriteAsync(new[] { (byte)'C' });
            var packet = new byte[133];
            while (true)
            {
                await link.Stream.ReadExactlyAsync(packet.AsMemory(0, 1));
                if (packet[0] == 0x04) break;
                await link.Stream.ReadExactlyAsync(packet.AsMemory(1));
                received.AddRange(packet[3..131]);
                await link.Stream.WriteAsync(new byte[] { 0x06 });
            }

            var complete = new byte[21];
            begin.Payload.Span[..16].CopyTo(complete);
            begin.Payload.Span[20..24].CopyTo(complete.AsSpan(17));
            await link.Stream.WriteAsync(new byte[] { 0x06 });
            await agent.SendAsync(begin, RetroLinkMessage.PutComplete, complete);
        });

        // Nothing is retried on purpose here, so allow for a busy test machine.
        await using var session = new RetroLinkSession(await listener.AcceptAsync(), Quick with { ResponseTimeout = TimeSpan.FromSeconds(10) });
        var info = await session.ConnectAsync();
        await session.PutAsync(content, "Probe");
        await peer;

        Assert.Equal(1, info.ProtocolVersion);
        Assert.False(info.Has(RetroLinkCapabilities.MemoryRead));
        await Assert.ThrowsAsync<NotSupportedException>(() => session.ReadMemoryAsync(0, 1));
        Assert.Equal(content, received.Take(content.Length));
    }

    [Fact]
    public async Task ALostReplyIsAskedForAgainAndForeignSessionsAreIgnored()
    {
        using var listener = TcpRetroLink.Listen();
        var peer = Task.Run(async () =>
        {
            await using var link = await TcpRetroLink.ConnectAsync("127.0.0.1", listener.Port);
            var agent = new Peer(link.Stream);
            await agent.ReadAsync(); // the first HELLO gets no answer
            var hello = await agent.ReadAsync();
            var foreign = new MacStudioAgentFrame(hello.MessageType, new byte[16], hello.Payload);
            await agent.SendAsync(foreign, RetroLinkMessage.HelloAck, HelloAck(1, 1));
            await agent.SendAsync(hello, RetroLinkMessage.HelloAck, HelloAck(1, 0x10));
            var read = await agent.ReadAsync();
            var data = new byte[6];
            read.Payload.Span[..4].CopyTo(data);
            data[5] = 0xAB;
            await agent.SendAsync(read, RetroLinkMessage.MemoryData, data);
        });

        await using var session = new RetroLinkSession(await listener.AcceptAsync(), Quick);
        var info = await session.ConnectAsync();
        var value = await session.ReadMemoryAsync(0x10, 1);
        await peer;

        Assert.Equal(RetroLinkCapabilities.MemoryRead, info.Capabilities);
        Assert.Equal(new byte[] { 0xAB }, value);
    }

    [Fact]
    public async Task SilenceAndDisconnectionAreReported()
    {
        using var listener = TcpRetroLink.Listen();
        var client = await TcpRetroLink.ConnectAsync("127.0.0.1", listener.Port);
        await using var session = new RetroLinkSession(await listener.AcceptAsync(), Quick);

        await Assert.ThrowsAsync<TimeoutException>(() => session.ConnectAsync());
        await client.DisposeAsync();
        await Assert.ThrowsAnyAsync<IOException>(() => session.ConnectAsync());
    }

    [Theory]
    [InlineData("$C000", 0xC000u)]
    [InlineData("0xb800", 0xB800u)]
    [InlineData("B800:0010", 0xB8010u)]
    public void AddressesAreParsed(string text, uint expected)
    {
        Assert.True(RetroLinkText.TryParseAddress(text, out var address));
        Assert.Equal(expected, address);
    }

    [Fact]
    public void BytesAreParsedAndDumped()
    {
        Assert.True(RetroLinkText.TryParseBytes("a9 01, 60", out var bytes));
        Assert.Equal(new byte[] { 0xA9, 0x01, 0x60 }, bytes);
        Assert.False(RetroLinkText.TryParseBytes("a", out _));
        Assert.False(RetroLinkText.TryParseAddress("xyz", out _));
        Assert.StartsWith("04000  A9 01 60 ", RetroLinkText.HexDump(0x4000, bytes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("c64", true)]
    [InlineData("c64u", true)]
    [InlineData("dos-x86", true)]
    [InlineData("mac", false)]
    [InlineData("amiga", false)]
    [InlineData(null, false)]
    public void TheWindowIsOfferedOnlyWhereThereIsAnAgent(string? platform, bool shown) =>
        Assert.Equal(shown, ClassicMacIde.Core.Platforms.PlatformRelevance.IsVisible(
            platform, ClassicMacIde.Core.Platforms.PlatformCommand.RetroLink));

    private static byte[] HelloAck(byte version, uint capabilities)
    {
        var payload = new byte[20];
        payload[0] = version;
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(8), capabilities);
        return payload;
    }

    private sealed class Peer(Stream stream)
    {
        private readonly MacStudioAgentFrameDecoder _decoder = new();

        public async Task<MacStudioAgentFrame> ReadAsync()
        {
            var one = new byte[1];
            while (true)
            {
                await stream.ReadExactlyAsync(one);
                var frames = _decoder.Append(one);
                if (frames.Count > 0) return frames[0];
            }
        }

        public async Task SendAsync(MacStudioAgentFrame request, RetroLinkMessage type, byte[] payload) =>
            await stream.WriteAsync(MacStudioAgentProtocol.Encode(new MacStudioAgentFrame((byte)type, request.SessionId, payload)));
    }
}
