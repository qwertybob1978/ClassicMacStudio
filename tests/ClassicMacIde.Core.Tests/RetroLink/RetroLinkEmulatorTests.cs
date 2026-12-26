using System.Collections.Concurrent;
using System.Diagnostics;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.RetroLink;
using ClassicMacIde.Core.Tests.Basic;

namespace ClassicMacIde.Core.Tests.RetroLink;

/// <summary>
/// The target agents in emulators, over their virtual serial ports connected to 127.0.0.1. No real serial port is
/// named anywhere: every port of the emulator is pointed at the test's loopback listener or switched off.
/// Passes without doing anything when the compiler or the emulator is not installed.
/// </summary>
public sealed class RetroLinkEmulatorTests
{
    private static string? FindUpwards(Func<string, string?> locate)
    {
        for (var directory = new DirectoryInfo(BasicTestTools.RepositoryRoot); directory is not null; directory = directory.Parent)
        {
            if (locate(directory.FullName) is { } found) return found;
        }

        return null;
    }

    [Fact]
    public async Task DosAgentInDosboxTransfersRunsAndPokes()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM") ?? @"C:\WATCOM";
        var dosbox = Environment.GetEnvironmentVariable("DOSBOX") ?? @"C:\Program Files (x86)\DOSBox-0.74-3\DOSBox.exe";
        if (!File.Exists(Path.Combine(watcom, "binnt64", "wcl.exe")) || !File.Exists(dosbox)) return;
        var folder = Directory.CreateTempSubdirectory("retrolink-dos-").FullName;
        var drive = Directory.CreateDirectory(Path.Combine(folder, "c")).FullName;
        RetroLinkTools.Run("powershell.exe", folder,
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Path.Combine(RetroLinkTools.RetroLinkFolder, "build.ps1"),
            "-Target", "dos", "-Output", drive);

        using var listener = TcpRetroLink.Listen();
        var configuration = Path.Combine(folder, "dosbox.conf");
        await File.WriteAllLinesAsync(configuration,
        [
            "[cpu]", "cycles=fixed 20000",
            "[serial]", $"serial1=nullmodem server:127.0.0.1 port:{listener.Port} transparent:1",
            "serial2=disabled", "serial3=disabled", "serial4=disabled",
            "[autoexec]", $"mount c \"{drive}\"", "c:", "RLAGENT.EXE COM1 9600",
        ]);
        using var emulator = Start(dosbox, folder, [("SDL_VIDEODRIVER", "dummy"), ("SDL_AUDIODRIVER", "dummy")],
            "-noconsole", "-conf", configuration);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            await using var session = new RetroLinkSession(
                await listener.AcceptAsync(limit.Token), new RetroLinkOptions { Attempts = 20, ResponseTimeout = TimeSpan.FromSeconds(2) });
            var logs = new ConcurrentQueue<string>();
            session.LogReceived += record => logs.Enqueue(record.Text);

            var agent = await session.ConnectAsync(limit.Token);
            Assert.Equal("MS-DOS PC", agent.Name);
            await WaitFor(() => logs.Contains("DOS agent ready"));

            var screen = "RETROLINK"u8.ToArray().SelectMany(c => new byte[] { c, 0x1F }).ToArray();
            await session.WriteMemoryAsync(0xB8000, screen, limit.Token);
            Assert.Equal(screen, await session.ReadMemoryAsync(0xB8000, screen.Length, limit.Token));

            // A .COM program that creates RAN.TXT, followed by padding so the transfer needs several blocks.
            byte[] program = [0xB4, 0x3C, 0x31, 0xC9, 0xBA, 0x0E, 0x01, 0xCD, 0x21, 0xB8, 0x00, 0x4C, 0xCD, 0x21,
                .. "RAN.TXT\0"u8, .. new byte[1500]];
            var buildId = await session.PutAsync(program, "PROBE.COM", cancellationToken: limit.Token);
            Assert.Equal(program, await File.ReadAllBytesAsync(Path.Combine(drive, "PROBE.COM"), limit.Token));
            await Assert.ThrowsAsync<RetroLinkException>(() => session.PutAsync(program, "TOOLONGNAME.COM", cancellationToken: limit.Token));
            buildId = await session.PutAsync(program, "PROBE.COM", cancellationToken: limit.Token);
            await session.RunAsync(buildId, limit.Token);
            Assert.True(File.Exists(Path.Combine(drive, "RAN.TXT")));

            await session.SendConsoleAsync("PING", limit.Token);
            await WaitFor(() => string.Concat(logs).Contains("PING", StringComparison.Ordinal));
        }
        finally
        {
            Stop(emulator);
        }
    }

    [Fact]
    public async Task TheRetroLinkWindowOfPanelsReceivesFiles()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM") ?? @"C:\WATCOM";
        var dosbox = Environment.GetEnvironmentVariable("DOSBOX") ?? @"C:\Program Files (x86)\DOSBox-0.74-3\DOSBox.exe";
        var desktop = Path.GetFullPath(Path.Combine(RetroLinkTools.RetroLinkFolder, "..", "dos", "desktop"));
        var kernel = Environment.GetEnvironmentVariable("FREERTOS_KERNEL") ??
                     Path.Combine(BasicTestTools.RepositoryRoot, ".local-tools", "FreeRTOS-LTS", "FreeRTOS", "FreeRTOS-Kernel");
        if (!File.Exists(Path.Combine(watcom, "binnt64", "wcc.exe")) || !File.Exists(dosbox) ||
            !File.Exists(Path.Combine(kernel, "tasks.c"))) return;
        var folder = Directory.CreateTempSubdirectory("retrolink-panels-").FullName;
        var drive = Directory.CreateDirectory(Path.Combine(folder, "c")).FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "apps.cfg"), "retrolink|RetroLink|builtin||2048|1\r\n");
        RetroLinkTools.Run("powershell.exe", folder, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
            Path.Combine(desktop, "build-desktop.ps1"), "-ProjectDirectory", folder);
        File.Copy(Path.Combine(folder, "build", "DWM.EXE"), Path.Combine(drive, "DWM.EXE"));
        // Start listening (Enter), then stay up while the test talks to it.
        await File.WriteAllTextAsync(Path.Combine(drive, "RUN.DWS"), "wait 150\r\nkey enter\r\nwait 6000\r\nquit\r\n");

        using var listener = TcpRetroLink.Listen();
        var configuration = Path.Combine(folder, "dosbox.conf");
        await File.WriteAllLinesAsync(configuration,
        [
            "[dosbox]", "machine=svga_s3", "[cpu]", "core=dynamic", "cycles=max",
            "[serial]", $"serial1=nullmodem server:127.0.0.1 port:{listener.Port} transparent:1",
            "serial2=disabled", "serial3=disabled", "serial4=disabled",
            "[autoexec]", $"mount c \"{drive}\"", "c:", "DWM.EXE /s RUN.DWS", "exit",
        ]);
        using var emulator = Start(dosbox, folder, [("SDL_VIDEODRIVER", "dummy"), ("SDL_AUDIODRIVER", "dummy")],
            "-noconsole", "-conf", configuration);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(90));
            await using var session = new RetroLinkSession(
                await listener.AcceptAsync(limit.Token), new RetroLinkOptions { Attempts = 40, ResponseTimeout = TimeSpan.FromSeconds(2) });
            var logs = new ConcurrentQueue<string>();
            session.LogReceived += record => logs.Enqueue(record.Text);

            var agent = await session.ConnectAsync(limit.Token);
            Assert.Equal("MS-DOS Panels", agent.Name);
            await WaitFor(() => logs.Contains("DOS agent ready"));

            var content = Enumerable.Range(0, 5000).Select(i => (byte)(i * 7)).ToArray();
            await session.PutAsync(content, "PROBE.BIN", cancellationToken: limit.Token);
            Assert.Equal(content, await File.ReadAllBytesAsync(Path.Combine(drive, "PROBE.BIN"), limit.Token));
            await session.SendConsoleAsync("PING", limit.Token);
            await WaitFor(() => string.Concat(logs).Contains("PING", StringComparison.Ordinal));
        }
        finally
        {
            Stop(emulator);
        }
    }

    [Fact]
    public async Task C64AgentInViceReadsWritesRunsBreaksAndStoresFiles()
    {
        var vice = FindUpwards(root => new ViceRunner().Locate(root));
        if (BasicTestTools.Cc65 is not { } cc65 || vice is null) return;
        var folder = Directory.CreateTempSubdirectory("retrolink-c64-").FullName;
        var source = RetroLinkTools.RetroLinkFolder;
        foreach (var file in new[] { "src/retrolink.c", "include/retrolink.h", "c64/rl_c64.c", "c64/rl_c64_asm.s" })
            File.Copy(Path.Combine(source, file), Path.Combine(folder, Path.GetFileName(file)));
        var program = Path.Combine(folder, "rlagent.prg");
        RetroLinkTools.Run(Path.Combine(cc65.Home, "bin", "cl65.exe"), folder,
            "-t", "c64", "-O", "-I", ".", "-DRL_MAX_PAYLOAD=256", "-o", program, "rl_c64.c", "retrolink.c", "rl_c64_asm.s");
        var disk = Path.Combine(folder, "files.d64");
        RetroLinkTools.Run(Path.Combine(Path.GetDirectoryName(vice)!, "c1541.exe"), folder, "-format", "retrolink,01", "d64", disk);

        using var listener = TcpRetroLink.Listen();
        var endpoint = $"127.0.0.1:{listener.Port}";
        using var emulator = Start(vice, folder, [],
            "-default", "-minimized", "+sound", "-warp",
            "-acia1", "-acia1base", "0xde00", "-acia1mode", "0", "-acia1irq", "1", "-myaciadev", "0",
            "-rsdev1", endpoint, "-rsdev2", endpoint, "-rsdev3", endpoint, "-rsdev4", endpoint,
            "-rsdev1baud", "2400", "+rsdev1ip232",
            "+drive8truedrive", "-trapdevice8", "-8", disk,
            "-autostartprgmode", "1", "-autostart", program);
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            await using var session = new RetroLinkSession(
                await listener.AcceptAsync(limit.Token), new RetroLinkOptions { ResponseTimeout = TimeSpan.FromSeconds(10) });
            var logs = new ConcurrentQueue<string>();
            session.LogReceived += record => logs.Enqueue(record.Text);

            var agent = await session.ConnectAsync(limit.Token);
            Assert.Equal("Commodore 64", agent.Name);
            Assert.Equal(256, agent.MaximumPayload);
            await WaitFor(() => logs.Contains("C64 agent ready"));

            // LDA #$01 / LDX #$02 / LDY #$03 / STA $D020 / RTS at $C000
            byte[] code = [0xA9, 0x01, 0xA2, 0x02, 0xA0, 0x03, 0x8D, 0x20, 0xD0, 0x60];
            await session.WriteMemoryAsync(0xC000, code, limit.Token);
            Assert.Equal(code, await session.ReadMemoryAsync(0xC000, code.Length, limit.Token));
            var block = Enumerable.Range(0, 600).Select(i => (byte)i).ToArray();
            await session.WriteMemoryAsync(0x6000, block, limit.Token);
            Assert.Equal(block, await session.ReadMemoryAsync(0x6000, block.Length, limit.Token));
            await Assert.ThrowsAsync<RetroLinkException>(() => session.WriteMemoryAsync(0x0801, code, limit.Token));

            Assert.Equal(RetroLinkStop.Returned, (await session.ExecuteAsync(0xC000, limit.Token)).Stop);

            // Stop in front of the STA, look at the registers, continue twice to prove the stack survives.
            for (var round = 0; round < 2; round++)
            {
                await session.SetBreakpointAsync(0xC006, limit.Token);
                Assert.Equal(new RetroLinkExecution(RetroLinkStop.Breakpoint, 0xC006), await session.ExecuteAsync(0xC000, limit.Token));
                var registers = (await session.ReadRegistersAsync(limit.Token)).ToDictionary(r => r.Name, r => r.Value);
                Assert.Equal((1u, 2u, 3u, 0xC006u), (registers["A"], registers["X"], registers["Y"], registers["PC"]));
                Assert.Equal(code, await session.ReadMemoryAsync(0xC000, code.Length, limit.Token));
                Assert.Equal(RetroLinkStop.Returned, (await session.ResumeAsync(limit.Token)).Stop);
            }

            await session.SendConsoleAsync("PING", limit.Token);
            await WaitFor(() => string.Concat(logs).Contains("PING", StringComparison.Ordinal));

            var content = Enumerable.Range(0, 700).Select(i => (byte)(i * 7)).ToArray();
            await session.PutAsync(content, "PROBE", cancellationToken: limit.Token);
            var extracted = Path.Combine(folder, "probe.bin");
            RetroLinkTools.Run(Path.Combine(Path.GetDirectoryName(vice)!, "c1541.exe"), folder,
                "-attach", disk, "-read", "probe", extracted);
            Assert.Equal(content, await File.ReadAllBytesAsync(extracted));
        }
        finally
        {
            Stop(emulator);
        }
    }

    private static Process Start(string program, string directory, (string, string)[] environment, params string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Minimized,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (name, value) in environment) start.Environment[name] = value;
        return Process.Start(start)!;
    }

    private static void Stop(Process process)
    {
        if (!process.HasExited) process.Kill();
        process.WaitForExit(10000);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 400 && !condition(); attempt++) await Task.Delay(25);
        Assert.True(condition());
    }
}
