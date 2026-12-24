using System.Collections.Concurrent;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests;

public sealed class FloppyHardwareTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("cms floppy test ");

    [Fact]
    public void GreaseweazleSupportsEveryPlatformAndPreservesThePathAsOneArgument()
    {
        foreach (var platform in RetroPlatformCatalog.CreateDefault().All.Where(item => ProjectDiskImage.ForPlatform(item.Id) is not null))
        {
            var medium = ProjectDiskImage.ForPlatform(platform.Id)!;
            var image = Path.Combine(_root.FullName, "Lab & Development" + medium.Extension);
            var command = Assert.Single(FloppyHardware.WriteCommands(FloppyWriter.Greaseweazle, medium, Tool("gw"),
                image, "", new() { GreaseweazlePort = "COM3", GreaseweazleDrive = "B" }));
            Assert.Equal(new[] { "write", $"--format={medium.FluxFormat}", "--drive=B", "--retries=3", "--device=COM3", image },
                command.Arguments);
        }
    }

    [Fact]
    public void StepsShortMediaAndLetsTheUserDisableVerification()
    {
        var options = new FloppyHardwareSettings { GreaseweazleDoubleStep = true, GreaseweazleVerify = false };
        var apple = Assert.Single(FloppyHardware.WriteCommands(FloppyWriter.Greaseweazle, ProjectDiskImage.Apple, Tool("gw"),
            Tool("game.po"), "", options));
        Assert.Contains("--tracks=c=0-34:step=2", apple.Arguments);
        Assert.Contains("--no-verify", apple.Arguments);
        var amiga = Assert.Single(FloppyHardware.WriteCommands(FloppyWriter.Greaseweazle, ProjectDiskImage.Amiga, Tool("gw"),
            Tool("game.adf"), "", options));
        Assert.DoesNotContain(amiga.Arguments, argument => argument.StartsWith("--tracks=", StringComparison.Ordinal));
    }

    [Fact]
    public void FluxDriveChecksOnlyTheSelectedSlotAndRequiresTheCorrectGeometry()
    {
        var options = new FloppyHardwareSettings
        {
            GreaseweazleDrive = "B", GreaseweazleDensitySelect = "H",
            GreaseweazleDriveTypes = new Dictionary<string, FloppyDriveType>
            {
                ["A"] = FloppyDriveType.ThreeAndHalfHd,
                ["B"] = FloppyDriveType.FiveAndQuarterHd,
            },
        };
        Assert.NotNull(FloppyHardware.CheckFluxDrive(ProjectDiskImage.Dos360, options).Error);
        Assert.NotNull(FloppyHardware.CheckFluxDrive(ProjectDiskImage.Dos360, options with { GreaseweazleDoubleStep = true }).Warning);
        Assert.Null(FloppyHardware.CheckFluxDrive(ProjectDiskImage.Dos1200, options).Error);
        Assert.NotNull(FloppyHardware.CheckFluxDrive(ProjectDiskImage.Dos720, options).Error);
        Assert.NotNull(FloppyHardware.CheckFluxDrive(ProjectDiskImage.Dos720, options with { GreaseweazleDrive = "A" }).Warning);
        var command = Assert.Single(FloppyHardware.WriteCommands(FloppyWriter.Greaseweazle, ProjectDiskImage.Dos1200, Tool("gw.exe"),
            Tool("game.img"), "", options));
        Assert.Contains("--densel=H", command.Arguments);
    }

    [Theory]
    [InlineData("c64", ".d64", "d64copy.exe", "serial1")]
    [InlineData("c64u", ".d64", "d64copy.exe", "serial1")]
    [InlineData("cpm-z80", ".d81", "imgcopy.exe", "original")]
    public void XumWritesAndReadsTheSameDevice(string platform, string extension, string tool, string transfer)
    {
        var medium = ProjectDiskImage.ForPlatform(platform)!;
        var image = Tool("Game" + extension);
        var copy = Tool("Check" + extension);
        Assert.Equal(tool, FloppyHardware.XumCopyProgram(medium));
        var commands = FloppyHardware.WriteCommands(FloppyWriter.Xum1541, medium, Tool(tool), image, copy,
            new() { CommodoreDevice = 9, CommodoreTransfer = "serial1" });
        Assert.Equal(2, commands.Count);
        Assert.All(commands, command =>
        {
            Assert.Contains("--adapter=xum1541", command.Arguments);
            Assert.Contains("--transfer=" + transfer, command.Arguments);
        });
        Assert.Equal(new[] { image, "9" }, commands[0].Arguments.TakeLast(2));
        Assert.Equal(new[] { "--error-map=never", "9", copy }, commands[1].Arguments.TakeLast(3));
    }

    [Fact]
    public void D71ForcesTwoSided1571TransferAndCountsBothSides()
    {
        var medium = ProjectDiskImage.Commodore1571;
        var commands = FloppyHardware.WriteCommands(FloppyWriter.Xum1541, medium, Tool("d64copy.exe"),
            Tool("game.d71"), Tool("verify.d71"), new() { CommodoreTransfer = "original" });
        Assert.All(commands, command =>
        {
            Assert.Contains("--drive-type=1571", command.Arguments);
            Assert.Contains("--two-sided", command.Arguments);
            Assert.Contains("--transfer=auto", command.Arguments);
        });
        Assert.True(FloppyHardware.IsCommodoreCopyComplete("1366 blocks copied.", medium));
        Assert.False(FloppyHardware.IsCommodoreCopyComplete("683 blocks copied.", medium));
    }

    [Fact]
    public void IecPreflightUsesTheConfiguredDeviceAndKeepsFormattingArgumentsTogether()
    {
        var options = new FloppyHardwareSettings { CommodoreDevice = 10, CommodoreRetries = 5 };
        var control = Tool("cbmctrl.exe");
        Assert.Equal(new[] { "--adapter=xum1541", "dir", "10" }, FloppyHardware.XumDirectory(control, options).Arguments);
        Assert.Equal(new[] { "--adapter=xum1541", "reset" }, FloppyHardware.XumReset(control).Arguments);
        var label = CommodoreDiskLabel.TryCreate("Disk test", "42")!;
        var format = FloppyHardware.XumFormat(Tool("cbmformat.exe"), label, options);
        Assert.Equal(new[] { "--adapter=xum1541", "--original", "--verify", "--status", "10", "DISK TEST,42" }, format.Arguments);
        Assert.Contains("--retry-count=5", FloppyHardware.WriteCommands(FloppyWriter.Xum1541, ProjectDiskImage.Commodore,
            Tool("d64copy.exe"), Tool("disk.d64"), Tool("verify.d64"), options)[0].Arguments);
        Assert.True(FloppyHardware.IsIecStatusOk("00, OK,00,00"));
        Assert.False(FloppyHardware.IsIecStatusOk("26, WRITE PROTECT ON,18,01"));
        Assert.Equal("JiffyDOS 1571", FloppyHardware.DetectedCommodoreDrive("10: JiffyDOS 1571", 10));
        Assert.Null(FloppyHardware.DetectedCommodoreDrive("8: 1541-II", 10));
        Assert.Null(FloppyHardware.IecDriveMismatch(ProjectDiskImage.Commodore1571, "JiffyDOS 1571"));
        Assert.NotNull(FloppyHardware.IecDriveMismatch(ProjectDiskImage.Commodore1571, "1570"));
        Assert.NotNull(FloppyHardware.IecDriveMismatch(ProjectDiskImage.Commodore, "1581"));
        Assert.NotNull(FloppyHardware.IecDriveMismatch(ProjectDiskImage.Cpm, "1541-II"));
    }

    [Theory]
    [InlineData("dos-x86")]
    [InlineData("mac")]
    [InlineData("amiga")]
    [InlineData("apple2")]
    public void XumRejectsOtherPlatforms(string platform) =>
        Assert.Throws<ArgumentException>(() => FloppyHardware.WriteCommands(FloppyWriter.Xum1541,
            ProjectDiskImage.ForPlatform(platform)!, Tool("d64copy.exe"), Tool("Game"), "", new()));

    [Fact]
    public void ResolvesTheConfiguredFloppyToolsAndChecksForTheImageCopyProgram()
    {
        File.WriteAllText(Tool("gw.exe"), "");
        File.WriteAllText(Tool("cbmctrl.exe"), "");
        File.WriteAllText(Tool("d64copy.exe"), "");
        var resolver = new ToolDirectoryResolver(new Dictionary<string, string>
        {
            ["greaseweazle"] = _root.FullName, ["opencbm"] = _root.FullName,
        }, _ => null);
        Assert.Equal(Tool("gw.exe"), FloppyHardware.Locate(FloppyWriter.Greaseweazle, ProjectDiskImage.Dos, resolver));
        Assert.Equal(Tool("d64copy.exe"), FloppyHardware.Locate(FloppyWriter.Xum1541, ProjectDiskImage.Commodore, resolver));
        Assert.Null(FloppyHardware.Locate(FloppyWriter.Xum1541, ProjectDiskImage.Cpm, resolver));
    }

    [Fact]
    public void FloppySettingsRoundTripAndNormalizeOutOfRangeValues()
    {
        var store = new ClassicMacIdeSettingsStore(Tool("settings.json"));
        Assert.True(store.Load().FloppyHardware.GreaseweazleVerify);
        store.Save(new ClassicMacIdeSettings
        {
            FloppyHardware = new()
            {
                GreaseweazlePort = " COM8 ", GreaseweazleRetries = 20, CommodoreDevice = 7,
                CommodoreVerify = false, CommodoreTransfer = "unknown",
                GreaseweazleDriveTypes = new Dictionary<string, FloppyDriveType>
                {
                    ["A"] = FloppyDriveType.ThreeAndHalfHd, ["F"] = FloppyDriveType.ThreeAndHalfDd,
                },
            },
        });
        var hardware = store.Load().FloppyHardware;
        Assert.Equal("COM8", hardware.GreaseweazlePort);
        Assert.Equal(10, hardware.GreaseweazleRetries);
        Assert.Equal(8, hardware.CommodoreDevice);
        Assert.Equal("auto", hardware.CommodoreTransfer);
        Assert.False(hardware.CommodoreVerify);
        Assert.Equal(FloppyDriveType.ThreeAndHalfHd, hardware.GreaseweazleDriveTypes["A"]);
        Assert.False(hardware.GreaseweazleDriveTypes.ContainsKey("F"));
    }

    [Theory]
    [InlineData("All tracks verified", true, true)]
    [InlineData("No tracks verified (Reason: Verify disabled)", false, true)]
    [InlineData("No tracks verified (Reason: Verify unavailable)", true, false)]
    [InlineData("Command Failed: No Index", false, false)]
    public void RequiresACompletionReportFromGreaseweazle(string line, bool verify, bool success) =>
        Assert.Equal(success, FloppyHardware.IsGreaseweazleWriteComplete(line, verify));

    [Fact]
    public void ReportsTrackProgressAndRequiresAFullIecTransfer()
    {
        Assert.Equal(0.5, FloppyHardware.Progress(FloppyWriter.Greaseweazle, ProjectDiskImage.Apple,
            "T17.0 -> Drive 34.0: Writing Track (Verify Failure: Retry #1)")!.Value, 1);
        Assert.Equal(0.5, FloppyHardware.Progress(FloppyWriter.Greaseweazle, ProjectDiskImage.Amiga, "T40.0: Writing Track"));
        Assert.Null(FloppyHardware.Progress(FloppyWriter.Greaseweazle, ProjectDiskImage.Amiga, "T40.0: Erasing Track"));
        Assert.Equal(0.5, FloppyHardware.Progress(FloppyWriter.Xum1541, ProjectDiskImage.Cpm, "41: *****"));
        Assert.True(FloppyHardware.IsCommodoreCopyComplete("683 blocks copied.", ProjectDiskImage.Commodore));
        Assert.False(FloppyHardware.IsCommodoreCopyComplete("682 blocks copied.", ProjectDiskImage.Commodore));
        Assert.True(FloppyHardware.IsCommodoreCopyComplete("3200 blocks copied.", ProjectDiskImage.Cpm));
    }

    [Fact]
    public void SpindleSpeedUsesTheConfiguredDriveAndReadsTheMean()
    {
        var options = new FloppyHardwareSettings { GreaseweazleDrive = "0", GreaseweazlePort = "COM4" };
        var command = FloppyHardware.MeasureSpeed(Tool("gw.exe"), options);
        Assert.Equal(new[] { "rpm", "--nr=5", "--drive=0", "--device=COM4" }, command.Arguments);
        Assert.Equal(299.741, FloppyHardware.MeasuredRpm("Ar.Mean:  Rate: 299.741 rpm ; Period: 200.173 ms"));
        Assert.Null(FloppyHardware.MeasuredRpm("Command Failed: No Index"));
    }

    [Fact]
    public async Task RunnerStreamsBothOutputsAndReturnsTheExitCode()
    {
        if (!OperatingSystem.IsWindows()) return;
        var notes = new ConcurrentQueue<string>();
        var command = new ToolCommand(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            ["/d", "/c", "echo progress & echo diagnostic >&2 & exit /b 7"], _root.FullName);
        var code = await FloppyHardware.RunAsync(command, notes.Enqueue, TimeSpan.FromSeconds(10));
        Assert.Equal(7, code);
        Assert.Contains(notes, line => line.Trim() == "progress");
        Assert.Contains(notes, line => line.Trim() == "diagnostic");
    }

    [Fact]
    public async Task RunnerCanCancelAndTimeoutAStartedProcess()
    {
        if (!OperatingSystem.IsWindows()) return;
        var program = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var command = new ToolCommand(program, ["-NoLogo", "-NoProfile", "-Command", "Write-Output Ready; Start-Sleep 30"], _root.FullName);
        using var cancel = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FloppyHardware.RunAsync(command,
            line => { if (line == "Ready") cancel.Cancel(); }, TimeSpan.FromSeconds(15), cancel.Token));
        await Assert.ThrowsAsync<TimeoutException>(() => FloppyHardware.RunAsync(command, _ => { }, TimeSpan.FromMilliseconds(250)));
    }

    private string Tool(string name) => Path.Combine(_root.FullName, name);

    public void Dispose() => _root.Delete(recursive: true);
}
