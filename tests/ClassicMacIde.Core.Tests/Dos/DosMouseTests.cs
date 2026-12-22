using System.Diagnostics;
using System.Text;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>DOS mouse support: the INT 33h module's pure logic (compiled with Open Watcom and run on the host), the
/// user-supplied driver in the DOSBox-X and PCem run configurations, and its absence.</summary>
public sealed class DosMouseTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dosmouse-" + Guid.NewGuid().ToString("N"));

    public DosMouseTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    private static string? WatcomRoot()
    {
        var watcom = Environment.GetEnvironmentVariable("WATCOM");
        if (string.IsNullOrWhiteSpace(watcom))
        {
            watcom = @"C:\WATCOM";
        }

        return OperatingSystem.IsWindows() && (File.Exists(Path.Combine(watcom, "binnt64", "wcl386.exe")) || File.Exists(Path.Combine(watcom, "binnt", "wcl386.exe")))
            ? watcom
            : null;
    }

    private string FakeDriver(string name = "MOUSE.EXE", int length = 3000)
    {
        var folder = Path.Combine(_root, "driver");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name), Enumerable.Range(0, length).Select(i => (byte)(i % 251)).ToArray());
        return folder;
    }

    [Fact]
    public void LogicTableCompilesAndPassesOnTheHost()
    {
        var watcom = WatcomRoot();
        if (watcom is null)
        {
            return; // Open Watcom is not installed: the compile-and-run check is skipped
        }

        var root = RepoRoot();
        var work = Path.Combine(_root, "logic");
        Directory.CreateDirectory(work);
        File.Copy(Path.Combine(root, "tests", "dos-mouse", "dosmouse_logic_test.c"), Path.Combine(work, "t.c"));
        File.Copy(Path.Combine(root, "platforms", "dos", "runtime", "dos_mouse.h"), Path.Combine(work, "dos_mouse.h"));
        var bin = Directory.Exists(Path.Combine(watcom, "binnt64")) ? "binnt64" : "binnt";
        var compile = new ProcessStartInfo(Path.Combine(watcom, bin, "wcl386.exe"))
        {
            WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var argument in new[] { "-q", "-bt=nt", "-l=nt", "-we", "-DDOSMOUSE_NO_HW", "-fe=t.exe", "t.c" })
        {
            compile.ArgumentList.Add(argument);
        }

        compile.Environment["WATCOM"] = watcom;
        compile.Environment["INCLUDE"] = Path.Combine(watcom, "h", "nt") + ";" + Path.Combine(watcom, "h");
        compile.Environment["PATH"] = Path.Combine(watcom, bin) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        using (var build = Process.Start(compile)!)
        {
            var log = build.StandardOutput.ReadToEnd() + build.StandardError.ReadToEnd();
            build.WaitForExit();
            Assert.True(build.ExitCode == 0 && File.Exists(Path.Combine(work, "t.exe")), log);
        }

        var run = new ProcessStartInfo(Path.Combine(work, "t.exe")) { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        using var test = Process.Start(run)!;
        var output = test.StandardOutput.ReadToEnd();
        test.WaitForExit();
        Assert.True(test.ExitCode == 0, output);
        Assert.Contains("0 failures", output);
    }

    [Fact]
    public void DosGameProjectsCarryTheMouseModuleAndTheBackendsUseIt()
    {
        foreach (var backend in new[] { "retro_game_dos.c", "retro_gfx_dos.c" })
        {
            var templateId = backend == "retro_gfx_dos.c" ? PortableGameTemplate.DepotId + PortableGameTemplate.GraphicsSuffix : PortableGameTemplate.PuzzleId;
            var files = PortableGameTemplate.ReadSourceFiles(backend, templateId);
            Assert.Contains("dos_mouse.h", files.Keys);
            Assert.Contains("#include \"dos_mouse.h\"", files[backend]);
            Assert.Contains("dosmouse_reset", files[backend]);   // no driver: the module reports it and the keyboard keeps working
        }

        // Other platforms do not get the DOS module.
        Assert.DoesNotContain("dos_mouse.h", PortableGameTemplate.ReadSourceFiles("retro_game_cc65.c").Keys);
    }

    [Theory]
    [InlineData("harbor-management", "GFX_HERC")]
    [InlineData("harbor-management", "GFX_VGA")]
    [InlineData("depot-shift", "GFX_CGA4")]
    [InlineData("depot-shift", "GFX_CGA2")]
    public void GraphicsGamesWithMouseSupportBuildWithOpenWatcom(string game, string mode)
    {
        var watcom = WatcomRoot();
        if (watcom is null)
        {
            return;
        }

        var work = Path.Combine(_root, "game-" + game + mode);
        Directory.CreateDirectory(work);
        foreach (var (name, content) in PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", game + PortableGameTemplate.GraphicsSuffix))
        {
            File.WriteAllText(Path.Combine(work, name), content);
        }

        var bin = Directory.Exists(Path.Combine(watcom, "binnt64")) ? "binnt64" : "binnt";
        var info = new ProcessStartInfo(Path.Combine(watcom, bin, "wcl.exe"))
        {
            WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (var argument in new[] { "-q", "-za99", "-bt=dos", "-0", "-ml", "-os", "-dRETRO_GRAPHICS=1", "-d" + mode, "-fe=GAME.EXE", "main.c", "retro_gfx_dos.c" })
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["WATCOM"] = watcom;
        info.Environment["INCLUDE"] = Path.Combine(watcom, "h");
        info.Environment["PATH"] = Path.Combine(watcom, bin) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        using var process = Process.Start(info)!;
        var log = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0 && File.Exists(Path.Combine(work, "GAME.EXE")), log);
    }

    [Fact]
    public void CalibrationIsEmulatorOnlyAndOffWithoutTheEmulatorFlag()
    {
        var profile = TargetProfileCatalog.Find("dos-8088-hercules")!;
        Assert.Contains("set CSEMU=1", DosboxXRunner.CreateConfig(profile, "GAME.EXE", null, null));

        var root = RepoRoot();
        var header = File.ReadAllText(Path.Combine(root, "platforms", "dos", "runtime", "dos_mouse.h"));
        Assert.Contains("getenv(\"CSEMU\")", header);
        var games = Path.Combine(root, "src", "ClassicMacIde.Core", "Platforms", "Source", "Games");
        var gfx = File.ReadAllText(Path.Combine(games, "retro_gfx_dos.c"));
        Assert.Contains("gfx_emulator = (unsigned char)dosmouse_emulator();", gfx);
        Assert.Contains("!gfx_emulator) return 0;", gfx);          // no calibration without the flag
        Assert.Contains("if (gfx_emulator && gfx_mouse.present)", gfx);   // F9 ignored without the flag
        Assert.DoesNotContain("dosmouse_set_range(&gfx_mouse, 719", gfx); // real hardware keeps the driver's range
        Assert.Contains("game_emulator", File.ReadAllText(Path.Combine(games, "retro_game_dos.c")));
        Assert.Contains("ucMouseEmulator", File.ReadAllText(Path.Combine(root, "platforms", "dos", "runtime", "gui.c")));
    }

    [Fact]
    public void DesktopAppsUseTheSharedModuleAndTheirButtonsFitTheLabels()
    {
        var apps = Path.Combine(RepoRoot(), "src", "ClassicMacIde.Core", "Platforms", "Source", "Apps");
        foreach (var file in new[] { "ss_dos.c", "wp_dos_text.c" })
        {
            var source = File.ReadAllText(Path.Combine(apps, file));
            Assert.Contains("#include \"dos_mouse.h\"", source);
            Assert.Contains("dosmouse_reset", source);                 // no driver: detected, keyboard only
            Assert.DoesNotContain("int86(0x33", source);               // never call INT 33h without the presence check
        }

        // Spreadsheet toolbar: every label (8 pixels per character) plus a 4 pixel margin fits its button width.
        var sheet = File.ReadAllText(Path.Combine(apps, "ss_dos.c"));
        var buttons = System.Text.RegularExpressions.Regex.Matches(sheet, "\\{ \"([^\"]+)\", (\\d+), CMD_");
        Assert.True(buttons.Count >= 14);
        foreach (System.Text.RegularExpressions.Match button in buttons)
        {
            Assert.True(button.Groups[1].Value.Length * 8 + 4 <= int.Parse(button.Groups[2].Value), button.Groups[1].Value);
        }

        // The word processor click placement is in the portable core and has a host test (wp_core_test.c).
        Assert.Contains("wp_pos_at", File.ReadAllText(Path.Combine(apps, "wp_dos_text.c")));
    }

    [Fact]
    public void GraphicsGamesGetClickableHotspotsOnDos()
    {
        var harbor = PortableGameTemplate.ReadSourceFiles("retro_gfx_dos.c", PortableGameTemplate.HarborId + PortableGameTemplate.GraphicsSuffix);
        Assert.Contains("retro_gfx_mouse_hotspots", harbor["harbor_gfx.h"]);
        Assert.Contains("retro_gfx_mouse", harbor["retro_gfx.h"]);
    }

    [Fact]
    public void DriverIsFoundInAFolderOrByFileAndRejectedOtherwise()
    {
        var folder = FakeDriver();
        var driver = DosMouseDriver.Find(folder);
        Assert.NotNull(driver);
        Assert.Equal(DosMouseDriverKind.Program, driver!.Kind);
        Assert.Equal(@"B:\MOUSE.EXE", driver.LoadCommand("B:"));
        Assert.NotNull(DosMouseDriver.Find(Path.Combine(folder, "MOUSE.EXE")));
        Assert.Null(DosMouseDriver.Find(Path.Combine(_root, "empty")));
        Assert.Null(DosMouseDriver.Find(null));
        Directory.CreateDirectory(Path.Combine(_root, "other"));
        File.WriteAllText(Path.Combine(_root, "other", "README.TXT"), "x");
        Assert.Null(DosMouseDriver.Find(Path.Combine(_root, "other")));

        Directory.CreateDirectory(Path.Combine(_root, "sysonly"));
        File.WriteAllBytes(Path.Combine(_root, "sysonly", "MOUSE.SYS"), [1, 2, 3]);
        var sys = DosMouseDriver.Find(Path.Combine(_root, "sysonly"));
        Assert.Equal(DosMouseDriverKind.Device, sys!.Kind);
        Assert.Equal("DEVICE=B:\\MOUSE.SYS", sys.DeviceLine("B:"));
        Assert.Empty(sys.DosboxAutoexecLines());   // DOSBox-X cannot load a device driver: it keeps its built-in one
    }

    [Fact]
    public void ToolOptionsEntryAndEnvironmentVariableResolveTheDriver()
    {
        var definition = ToolDirectoryCatalog.Find("dos-mouse");
        Assert.NotNull(definition);
        Assert.Equal("CLASSICSTUDIO_DOS_MOUSE", definition!.EnvironmentVariable);
        Assert.Equal("DOS", definition.Group);

        var folder = FakeDriver();
        var found = DosMouseDriver.Resolve(_root, name => name == "CLASSICSTUDIO_DOS_MOUSE" ? folder : null);
        Assert.NotNull(found);
        Assert.Null(DosMouseDriver.Resolve(_root, _ => null));
        Assert.Null(DosMouseDriver.Resolve(_root, name => name == "CLASSICSTUDIO_DOS_MOUSE" ? Path.Combine(_root, "missing") : null));
    }

    [Fact]
    public void DosboxRunIncludesTheMouseDriverStepWhenConfiguredAndDegradesWhenMissing()
    {
        var profile = TargetProfileCatalog.Find("dos-8088-hercules")!;
        var driver = DosMouseDriver.Find(FakeDriver())!;

        var with = DosboxXRunner.CreateConfig(profile, "GAME.EXE", null, driver);
        Assert.Contains("int33 = false", with);
        Assert.Contains("serial1 = serialmouse", with);
        Assert.Contains($"mount d \"{driver.Folder}\"", with);
        Assert.Contains(@"d:\MOUSE.EXE", with);
        Assert.True(with.IndexOf(@"d:\MOUSE.EXE", StringComparison.Ordinal) < with.IndexOf("GAME.EXE", StringComparison.Ordinal), "the driver loads before the program");

        var without = DosboxXRunner.CreateConfig(profile, "GAME.EXE", null, null);
        Assert.DoesNotContain("int33", without);       // DOSBox-X's built-in INT 33h driver stays on
        Assert.DoesNotContain("serialmouse", without);
        Assert.DoesNotContain("mount d", without);
        Assert.Contains("GAME.EXE", without);
    }

    [Fact]
    public void LaunchUsesTheConfiguredDriverAndPcemGetsAFloppyAndAnAutoexecLine()
    {
        var project = Path.Combine(_root, "project");
        Directory.CreateDirectory(project);
        var driver = DosMouseDriver.Find(FakeDriver())!;
        var hercules = TargetProfileCatalog.Find("dos-8088-hercules")!;

        new DosboxXRunner().CreateLaunch("dosbox-x.exe", new EmulatorRunRequest(project, Path.Combine(project, "build", "X.EXE"), hercules, MouseDriver: driver));
        Assert.Contains("serialmouse", File.ReadAllText(Path.Combine(project, "build", "dosbox-run.conf")));

        new PcemRunner().CreateLaunch(Path.Combine(_root, "PCem.exe"), new EmulatorRunRequest(project, Path.Combine(project, "build", "X.EXE"), TargetProfileCatalog.Find("dos-80386-vga")!, MouseDriver: driver));
        var folder = Path.Combine(project, "build", "pcem-mouse");
        Assert.True(File.Exists(Path.Combine(folder, "MOUSE.EXE")));
        Assert.Contains(@"B:\MOUSE.EXE", File.ReadAllText(Path.Combine(folder, "AUTOEXEC.ADD")));

        // The floppy is a well-formed FAT12 image: the boot sector parameters, and the driver found by its directory entry.
        var image = File.ReadAllBytes(Path.Combine(folder, "mouse.img"));
        Assert.Equal(1_474_560, image.Length);
        Assert.Equal(0x55, image[510]);
        Assert.Equal(0xAA, image[511]);
        var root = 512 * (1 + 2 * 9);
        var name = Encoding.ASCII.GetString(image, root, 11);
        Assert.Equal("MOUSE   EXE", name);
        var cluster = BitConverter.ToUInt16(image, root + 26);
        var length = (int)BitConverter.ToUInt32(image, root + 28);
        Assert.Equal(3000, length);
        var data = root + 224 * 32 + (cluster - 2) * 512;
        Assert.Equal((byte)(7 % 251), image[data + 7]);
        Assert.Equal((byte)(2999 % 251), image[data + 2999]);

        // Without a driver nothing is prepared (and no error).
        var bare = Path.Combine(_root, "bare");
        Directory.CreateDirectory(bare);
        new PcemRunner().CreateLaunch(Path.Combine(_root, "PCem.exe"), new EmulatorRunRequest(bare, Path.Combine(bare, "X.EXE"), TargetProfileCatalog.Find("dos-80386-vga")!));
        Assert.False(Directory.Exists(Path.Combine(bare, "build", "pcem-mouse")));
    }
}
