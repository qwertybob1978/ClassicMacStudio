using System.Text;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Dos;
using ClassicMacIde.Core.Platforms.Emulators;

namespace ClassicMacIde.Core.Tests.Dos;

/// <summary>Running DOS programs in PCem: the boot floppy, the machine choice and leaving the user's install alone.
/// Every ROM, DOS file and program here is a made-up stand-in.</summary>
public sealed class PcemRunTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "pcemrun-" + Guid.NewGuid().ToString("N"));

    public PcemRunTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static MacTargetProfile Profile(string id) => FreeRTOSx86TargetProfiles.Hardware.First(profile => profile.Id == id);

    private string Write(string relative, byte[] data)
    {
        var path = Path.GetFullPath(Path.Combine(_root, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
        return path;
    }

    private string BootImage(string relative, int ioSize = 4000, params string[] system)
    {
        system = system.Length > 0 ? system : ["IO.SYS", "MSDOS.SYS"];
        var files = new Dictionary<string, byte[]>();
        foreach (var name in system)
        {
            files[name] = Enumerable.Repeat((byte)name[0], ioSize).ToArray();
        }

        files["SETUP.EXE"] = new byte[3000];
        files["COMMAND.COM"] = Encoding.ASCII.GetBytes("shell");
        var boot = new byte[512];
        boot[0] = 0xEB; boot[100] = 0x42; boot[510] = 0x55; boot[511] = 0xAA;
        return Write(relative, Fat12Floppy.Create("SOURCE", files, Fat12Geometry.K1440, boot));
    }

    private string Install(params string[] roms)
    {
        var executable = Write("install/PCem.exe", [1, 2, 3]);
        Write("install/SDL2.dll", [4]);
        Write("install/pcem.cfg", Encoding.ASCII.GetBytes("user settings"));
        Write("install/configs/Mine.cfg", Encoding.ASCII.GetBytes("user machine"));
        foreach (var rom in roms)
        {
            Write("install/roms/" + rom, [0]);
        }

        return executable;
    }

    private static List<string> RootNames(byte[] image)
    {
        var fatSectors = image[22] | image[23] << 8;
        var root = (1 + 2 * fatSectors) * 512;
        var names = new List<string>();
        for (var entry = root; image[entry] != 0; entry += 32)
        {
            var extension = Encoding.ASCII.GetString(image, entry + 8, 3).TrimEnd();
            names.Add(Encoding.ASCII.GetString(image, entry, 8).TrimEnd() + (extension.Length > 0 ? "." + extension : ""));
        }

        return names;
    }

    [Fact]
    public void BootDiskKeepsTheUsersDosAndAddsTheProgram()
    {
        var source = DosBootDisk.Read(BootImage("dos/disk1.img"))!;
        Assert.Equal(DosBootKind.MsDos, source.Kind);

        var image = DosBootDisk.Create(source, Fat12Geometry.K720, "FRTOSGUI.EXE", [9, 9, 9]);

        Assert.Equal(737_280, image.Length);
        Assert.Equal(0x42, image[100]);                          // the boot code is the user's
        Assert.Equal(1440, image[19] | image[20] << 8);          // with the geometry of the new disk
        Assert.Equal(9, image[24]);
        Assert.Equal(["IO.SYS", "MSDOS.SYS", "COMMAND.COM", "CONFIG.SYS", "AUTOEXEC.BAT", "FRTOSGUI.EXE"], RootNames(image));
        var copy = Write("copy.img", image);
        var again = DosBootDisk.Read(copy)!;
        Assert.Equal(source.SystemFiles[0].Data, again.SystemFiles[0].Data);
        Assert.Contains("FRTOSGUI.EXE", Encoding.ASCII.GetString(image));
    }

    [Fact]
    public void BootDiskSearchPrefersDos6AndSkipsOtherImages()
    {
        BootImage("images/a-win98.img", 200_000);
        BootImage("images/b-free.img", 4000, "KERNEL.SYS");
        var msdos = BootImage("images/DOS622/DISK01.IMG");
        Write("images/c-data.img", new byte[1_474_560]);

        Assert.Equal(msdos, DosBootDisk.FindIn(Path.Combine(_root, "images"))!.Path);
        Assert.Null(DosBootDisk.FindIn(Path.Combine(_root, "nothing")));
        Assert.Null(DosBootDisk.Read(Path.Combine(_root, "images", "c-data.img")));
    }

    [Fact]
    public void MachineFollowsProfileAndRoms()
    {
        var install = new PcemInstall(Install("mda.rom", "ibm_vga.bin", "genxt/pcxt.rom", "ami286/amic206.bin", "ami386dx/opt495sx.ami",
            "430vx/55xwuq0e.bin", "86c375_1.bin"));

        var hercules = install.SelectMachine(Profile("dos-8088-hercules"));
        Assert.Equal(("ami286", "287"), (hercules.Model, hercules.Coprocessor));
        var xt = install.SelectMachine(Profile("dos-8088-hercules"), new DosCompilerOptions(DosProcessor.Intel8088, DosCoprocessor.Intel8087));
        Assert.Equal(("genxt", "8087"), (xt.Model, xt.Coprocessor));
        Assert.Equal("genxt", install.SelectMachine(Profile("dos-8088-cga-640")).Model);
        Assert.Equal("ami386dx", install.SelectMachine(Profile("dos-80386-vga")).Model);
        Assert.Equal("430vx", install.SelectMachine(Profile("dos-pcem-virge375-800x600x8")).Model);
        var missing = Assert.Throws<InvalidOperationException>(() => install.SelectMachine(Profile("dos-pcem-et4000ax-800x600x8")));
        Assert.Contains("et4000.bin", missing.Message);
        var bare = new PcemInstall(Install("mda.rom"), Path.Combine(_root, "empty-roms"));
        Assert.Throws<InvalidOperationException>(() => bare.SelectMachine(Profile("dos-8088-hercules")));
    }

    [Theory]
    [InlineData("dos-8088-hercules", "hercules")]
    [InlineData("dos-8088-cga-640", "cga640")]
    [InlineData("dos-8088-cga-320-palette1", "cga320")]
    [InlineData("dos-80386-vga", "vga")]
    [InlineData("dos-pcem-et4000ax-320x200x8", "vga")]
    public void DisplayBackendMatchesTheScreen(string profile, string backend) =>
        Assert.Equal(backend, PcemInstall.DisplayBackendFor(Profile(profile)));

    [Fact]
    public void RunWritesDiskAndConfigAndLeavesTheInstallAlone()
    {
        var executable = Install("mda.rom", "ami286/amic206.bin", "430vx/55xwuq0e.bin");
        var before = Snapshot(Path.Combine(_root, "install"));
        var boot = BootImage("dos/disk1.img");
        var project = Path.Combine(_root, "project");
        var program = Write("project/build/FRTOSGUI.EXE", [1]);
        var home = Path.Combine(_root, "home");
        var runner = new PcemRunner(home, name => name == DosBootDisk.EnvironmentVariable ? boot : null);

        var launch = runner.CreateLaunch(executable, new EmulatorRunRequest(project, program, Profile("dos-8088-hercules"), SoundCardId: "adlib"));

        Assert.Equal(Path.Combine(home, "PCem.exe"), launch.FileName);
        Assert.Equal(home, launch.WorkingDirectory);
        var config = File.ReadAllText(launch.Arguments[1]);
        Assert.StartsWith(Path.Combine(project, "build", "pcem"), launch.Arguments[1]);
        Assert.Contains("model = ami286", config);
        Assert.Contains("fpu = 287", config);
        Assert.Contains("gfxcard = hercules", config);
        Assert.Contains("sndcard = adlib", config);
        Assert.Contains("drive_b_type = 0", config);
        Assert.Contains("disc_a = " + Path.Combine(project, "build", "pcem", "boot.img"), config);
        var settings = File.ReadAllText(Path.Combine(home, "pcem.cfg"));
        Assert.Contains($"roms_paths = {Path.Combine(home, "roms")}{Path.DirectorySeparatorChar};{Path.Combine(_root, "install", "roms")}", settings);
        Assert.True(Directory.Exists(Path.Combine(home, "roms", "430vx"))); // flash.bin writes land here
        Assert.False(File.Exists(Path.Combine(home, "roms", "430vx", "55xwuq0e.bin")));
        Assert.Equal(before, Snapshot(Path.Combine(_root, "install")));
    }

    [Fact]
    public void AHandMadeConfigWinsAndAMissingBootDiskIsReported()
    {
        var executable = Install("mda.rom", "ami286/amic206.bin");
        var project = Path.Combine(_root, "project");
        var program = Write("project/build/FRTOSGUI.EXE", [1]);
        var request = new EmulatorRunRequest(project, program, Profile("dos-8088-hercules"));
        var runner = new PcemRunner(Path.Combine(_root, "home"), name => name == DosBootDisk.EnvironmentVariable ? Path.Combine(_root, "none") : null);

        var error = Assert.Throws<InvalidOperationException>(() => runner.CreateLaunch(executable, request));
        Assert.Contains("boot", error.Message);

        var own = Write("project/pcem.cfg", Encoding.ASCII.GetBytes("model = ibmxt"));
        Assert.Equal(["--config", own], runner.CreateLaunch(executable, request).Arguments);
    }

    [Fact]
    public void FactoryCmosLosesItsHardDiskOnlyWhenTheChecksumIsUnderstood()
    {
        var cmos = new byte[128];
        cmos[0x10] = 0x40;
        cmos[0x12] = 0xF0;
        cmos[0x2F] = 0x30;
        cmos[0x2E] = 0x01;

        var cleared = PcemInstall.WithoutHardDisk(cmos);
        Assert.Equal(0, cleared[0x12]);
        Assert.Equal(0x40, cleared[0x2F]);
        Assert.Equal(0, cleared[0x2E]);
        var unknown = new byte[] { 1, 2, 3 };
        Assert.Same(unknown, PcemInstall.WithoutHardDisk(unknown));
    }

    [Theory]
    [InlineData("hercules", 0x75)]
    [InlineData("cga", 0x65)]
    [InlineData("vga", 0x45)]
    public void TheCmosDisplayTypeFollowsTheCard(string card, int equipment)
    {
        var cmos = new byte[128];
        cmos[0x14] = 0x45;
        cmos[0x2F] = 0x45;

        var set = PcemInstall.WithDisplayType(cmos, card);

        Assert.Equal(equipment, set[0x14]);
        Assert.Equal(equipment, set[0x2F]);
    }

    [Fact]
    public void PcemEmulatorChoiceIsOfferedForDosOnly()
    {
        Assert.True(PlatformRelevance.IsVisible("dos-x86", PlatformCommand.DosEmulatorChoice));
        Assert.False(PlatformRelevance.IsVisible("mac", PlatformCommand.DosEmulatorChoice));
        Assert.False(PlatformRelevance.IsVisible(null, PlatformCommand.DosEmulatorChoice));
    }

    private static List<string> Snapshot(string folder) =>
        [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .OrderBy(file => file)
            .Select(file => file + ":" + Convert.ToHexString(File.ReadAllBytes(file)))];
}
