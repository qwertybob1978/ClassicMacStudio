using System.Collections.Concurrent;
using System.Text;
using ClassicMacIde.Core.RetroLink;

namespace ClassicMacIde.Core.Tests.RetroLink;

/// <summary>The IDE's session against the C agent core (host build). Needs GCC; passes without it otherwise.</summary>
public sealed class RetroLinkAgentCoreTests
{
    [Fact]
    public async Task HelloReportsProtocol2AndTheAgentsCapabilities()
    {
        if (RetroLinkTools.HostAgent is null) return;
        var directory = Directory.CreateTempSubdirectory("retrolink-").FullName;
        await using var session = RetroLinkTools.StartHostAgent(directory, out _);

        var agent = await session.ConnectAsync();

        Assert.Equal(2, agent.ProtocolVersion);
        Assert.Equal("Host reference agent", agent.Name);
        Assert.Equal(1024, agent.MaximumPayload);
        Assert.True(agent.Has(
            RetroLinkCapabilities.Put | RetroLinkCapabilities.ChunkedPut | RetroLinkCapabilities.Run |
            RetroLinkCapabilities.Stop | RetroLinkCapabilities.MemoryRead | RetroLinkCapabilities.MemoryWrite |
            RetroLinkCapabilities.Registers | RetroLinkCapabilities.Breakpoints | RetroLinkCapabilities.Execute |
            RetroLinkCapabilities.Console | RetroLinkCapabilities.Log));
    }

    [Fact]
    public async Task FilesArriveIntactAndRunOnlyWithTheirBuildId()
    {
        if (RetroLinkTools.HostAgent is null) return;
        var directory = Directory.CreateTempSubdirectory("retrolink-").FullName;
        await using var session = RetroLinkTools.StartHostAgent(directory, out _);
        var logs = new ConcurrentQueue<RetroLinkLogRecord>();
        session.LogReceived += logs.Enqueue;
        await session.ConnectAsync();
        var content = new byte[5000];
        new Random(7).NextBytes(content);

        await session.PutAsync(content[..100], "PROG.BIN");
        var buildId = await session.PutAsync(content, "PROG.BIN");

        Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(directory, "PROG.BIN")));
        Assert.False(File.Exists(Path.Combine(directory, "RETROLNK.TMP")));
        var wrong = new byte[16];
        await Assert.ThrowsAsync<RetroLinkException>(() => session.RunAsync(wrong));
        await session.RunAsync(buildId);
        await session.StopAsync(buildId);
        await WaitFor(() => logs.Any(record => record.Text == "running PROG.BIN"));
    }

    [Fact]
    public async Task MemoryBreakpointsRegistersAndConsole()
    {
        if (RetroLinkTools.HostAgent is null) return;
        var directory = Directory.CreateTempSubdirectory("retrolink-").FullName;
        await using var session = RetroLinkTools.StartHostAgent(directory, out _);
        var logs = new ConcurrentQueue<RetroLinkLogRecord>();
        session.LogReceived += logs.Enqueue;
        await session.ConnectAsync();
        var code = Enumerable.Repeat((byte)0xEA, 3000).Append((byte)0x60).ToArray();

        await session.WriteMemoryAsync(0x4000, code);
        Assert.Equal(code, await session.ReadMemoryAsync(0x4000, code.Length));
        await Assert.ThrowsAsync<RetroLinkException>(() => session.ReadMemoryAsync(0xFFFF, 2));

        await session.SetBreakpointAsync(0x4004);
        var stopped = await session.ExecuteAsync(0x4000);
        Assert.Equal(new RetroLinkExecution(RetroLinkStop.Breakpoint, 0x4004), stopped);
        var registers = await session.ReadRegistersAsync();
        Assert.Contains(registers, register => register is { Name: "PC", Value: 0x4004 });
        var finished = await session.ResumeAsync();
        Assert.Equal(new RetroLinkExecution(RetroLinkStop.Returned, 0x4000 + 3000), finished);
        await Assert.ThrowsAsync<RetroLinkException>(() => session.ClearBreakpointAsync(0x4004));

        await session.SendConsoleAsync("hello");
        await WaitFor(() => string.Concat(logs.Select(r => r.Text)).Contains("echo: hello", StringComparison.Ordinal));
        Assert.Contains(logs, record => record.Text == "exec started");
    }

    [Fact]
    public async Task TheAgentRecoversFromNoiseAndDamagedFrames()
    {
        if (RetroLinkTools.HostAgent is null) return;
        var directory = Directory.CreateTempSubdirectory("retrolink-").FullName;
        await using var session = RetroLinkTools.StartHostAgent(directory, out var process);
        var input = process.StandardInput.BaseStream;
        var damaged = MacStudioAgentProtocol.Encode(new MacStudioAgentFrame(1, new byte[16], new byte[] { 1, 2, 1, 0 }));
        damaged[^1] ^= 0xFF;
        var huge = damaged.ToArray();
        huge[24] = 0xFF;
        await input.WriteAsync(Encoding.ASCII.GetBytes("MMMSAnoiseMSAG"));
        await input.WriteAsync(damaged);
        await input.WriteAsync(huge);
        await input.FlushAsync();

        var agent = await session.ConnectAsync();

        Assert.Equal(2, agent.ProtocolVersion);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 200 && !condition(); attempt++) await Task.Delay(25);
        Assert.True(condition());
    }
}
