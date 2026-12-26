namespace ClassicMacIde.Core.Platforms.Toolchains;

/// <summary>A file copy to do before the build steps run (for example the ProDOS template disk).</summary>
public sealed record BuildCopy(string Source, string Destination);

/// <summary>A small generated file to write before the build steps run (for example the BASIC STARTUP program).</summary>
public sealed record BuildFile(string Path, string Content);

/// <summary>
/// Everything needed to build one source-platform project: the steps to run, the program they produce, and what
/// is missing when the toolchain is incomplete.
/// </summary>
public sealed record SourceBuildPlan(
    IReadOnlyList<BuildCopy> Copies,
    IReadOnlyList<BuildFile> Files,
    IReadOnlyList<ToolCommand> Steps,
    string ProgramPath,
    string? RunnerPlatformId,
    IReadOnlyList<string> Missing,
    IReadOnlyList<Action>? PostSteps = null,
    string? RunPath = null,
    string? SystemDiskPath = null,
    string? CartridgePath = null)
{
    /// <summary>The file the emulator starts (the built program, or the disk image that holds it).</summary>
    public string EmulatorPath => RunPath ?? ProgramPath;

    public bool CanBuild => Missing.Count == 0;

    public static string ProgramNameFor(string projectName)
    {
        var name = new string(projectName.Where(char.IsAsciiLetterOrDigit).ToArray());
        return name.Length == 0 ? "program" : name;
    }

    /// <summary>
    /// Plans a build of <c>src/*.c</c> in <paramref name="projectDirectory"/> into <c>build/</c> for a source platform.
    /// Returns a plan whose <see cref="Missing"/> lists the absent tools when they are not installed.
    /// </summary>
    public static SourceBuildPlan Create(
        string platformId,
        string profileId,
        string projectName,
        string projectDirectory,
        string repositoryRoot,
        Func<string, string?>? environment = null)
    {
        var sourceDirectory = Path.Combine(projectDirectory, "src");
        var buildDirectory = Path.Combine(projectDirectory, "build");
        var sources = Directory.Exists(sourceDirectory)
            ? Directory.EnumerateFiles(sourceDirectory, "*.c").OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray()
            : [];
        // A graphical portable game carries a retro_gfx_<platform>.c backend; it is built with -DRETRO_GRAPHICS=1.
        var graphics = sources.Any(path => Path.GetFileName(path).StartsWith("retro_gfx_", StringComparison.OrdinalIgnoreCase) &&
                                           !Path.GetFileName(path).Equals("retro_gfx_host.c", StringComparison.OrdinalIgnoreCase));
        var settings = environment ?? ToolDirectories.Environment;
        var fps = graphics && settings("RETRO_FPS") == "1";
        var name = ProgramNameFor(projectName);

        var missing = new List<string>();
        var copies = new List<BuildCopy>();
        var files = new List<BuildFile>();
        var post = new List<Action>();
        string? runPath = null;
        string? systemDisk = null;
        string? cartridge = null;
        var steps = new List<ToolCommand>();
        string program;
        string? runner = platformId == "c64" && Source.Petwin.C128Native.IsNative(profileId) ? "c128" : platformId;
        switch (platformId)
        {
            case Dos.DosDesktopRetroPlatform.PlatformId:
            {
                program = Path.Combine(buildDirectory, "DWM.EXE");
                runner = "dos-x86";                 // DOSBox-X or PCem, as for the other DOS programs
                var script = Path.Combine(repositoryRoot, "platforms", "dos", "desktop", "build-desktop.ps1");
                var tools = Dos.DosToolchain.Locate([repositoryRoot], environment);
                missing.AddRange(tools.GetMissing(requiresKernel: true));
                if (!File.Exists(script)) missing.Add("the DOS desktop runtime (platforms/dos/desktop)");
                if (missing.Count == 0)
                {
                    // "hercules" builds the drivers for every card, chosen at start; the 386 profile adds the 32-bit build.
                    string[] processor = profileId == Dos.DosDesktopRetroPlatform.ProtectedProfileId ? ["-Cpu", "386"] : [];
                    steps.Add(new ToolCommand("powershell.exe",
                        ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-ProjectDirectory", projectDirectory,
                            "-Display", profileId == Dos.DosDesktopRetroPlatform.CgaProfileId ? "cga640" : "hercules", .. processor],
                        projectDirectory,
                        new Dictionary<string, string> { ["WATCOM"] = tools.WatcomDirectory!, ["FREERTOS_KERNEL"] = tools.KernelDirectory! }));
                }

                break;
            }

            case AmigaPanelsPlatform.PlatformId:
            {
                program = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".adf");
                runner = "amiga";                   // WinUAE, booting the floppy the build writes
                if (AmigaGccToolchain.Locate(environment) is { } compiler)
                {
                    var objects = Path.Combine(buildDirectory, "panels");
                    steps.Add(AmigaPanelsPlatform.CreateBuild(compiler, repositoryRoot, objects));
                    var floppy = program;
                    post.Add(() => File.WriteAllBytes(floppy,
                        AmigaPanelsPlatform.CreateFloppy(File.ReadAllBytes(Path.Combine(objects, "Panels")), projectDirectory)));
                }
                else
                {
                    missing.Add("amiga-gcc in WSL (run .local-tools/amiga-build.sh to build it into ~/amiga/opt)");
                }

                break;
            }

            case "c64":
            case "c64u":
            {
                var ultimate = platformId == PlatformFamily.UltimateId;
                if (ultimate)
                {
                    // Only the runtime modules the program includes are compiled and linked.
                    sources = [.. Source.UltimateRuntime.SelectSources(sources, File.ReadAllText)];
                }

                // A sound project links its assembler player; cl65 takes .s files next to the C sources.
                if (Sound.SidTrackerProject.IsSoundProject(sourceDirectory))
                {
                    sources = [.. sources, Path.Combine(sourceDirectory, Sound.SidTrackerProject.PlayerFile)];
                }

                // A split screen program links the raster interrupt of the splitscreen library.
                if (File.Exists(Path.Combine(sourceDirectory, Source.SplitScreenProject.InterruptFile)))
                {
                    sources = [.. sources, Path.Combine(sourceDirectory, Source.SplitScreenProject.InterruptFile)];
                }

                program = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".prg");
                // A c64gfx program keeps its screen and bitmap from $8C00 up: program and C stack stay below.
                var bitmapGraphics = File.Exists(Path.Combine(sourceDirectory, Source.C64BitmapLibrary.MarkerFile));
                // A dual screen program (C128D / DCR) is built into a cartridge that also carries its manual.
                var dualConfig = Path.Combine(sourceDirectory, Source.DualScreenEditions.ConfigName);
                var dual = !ultimate && Source.DualScreenEditions.IsDual(profileId) && File.Exists(dualConfig);
                var cartridgeBinary = Path.Combine(sourceDirectory, "cartridge.bin");
                if (ultimate && File.Exists(cartridgeBinary))
                {
                    // A program that ships a prebuilt cartridge binary gets an EasyFlash image next to the PRG (CrtWriter).
                    cartridge = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".crt");
                    var crtPath = cartridge;
                    var crtName = name.ToUpperInvariant();
                    post.Add(() => File.WriteAllBytes(crtPath, CrtWriter.EasyFlash(crtName, File.ReadAllBytes(cartridgeBinary), subType: 1)));
                }

                if (Cc65Toolchain.Locate(repositoryRoot, environment) is { } cc65)
                {
                    steps.Add(cc65.CreateBuild(
                        Source.Petwin.C128Native.IsNative(profileId) ? "c128" : "c64", sources, program, projectDirectory, graphics,
                        fps: fps, c64Spans: graphics && settings("RETRO_C64_SPANS") == "1",
                        defines: bitmapGraphics
                            ? [.. ultimate ? Cc65Toolchain.UltimateDefines(profileId) : [], .. Source.C64BitmapLibrary.LinkDefines]
                            : ultimate
                            // The large tile edition keeps its screen and bitmap at $C800 and above: the C stack moves below.
                            ? IsLargeMars(sourceDirectory)
                                ? [.. Cc65Toolchain.UltimateDefines(profileId), "-Wl", "-D,__HIMEM__=0xC800,-D,__STACKSIZE__=0x0500"]
                                : Cc65Toolchain.UltimateDefines(profileId)
                            // The 80 column profile of the plain C128: the terminal programs switch to that screen themselves.
                            : !dual ? profileId == Source.Petwin.C128Native.Vdc80 &&
                                sources.Any(source => Path.GetFileName(source) == "ss_term_cc65.c") ? ["-DTERM_C128_80"] : null
                            // A game's screen and bitmap start at $8800: the C stack moves below them.
                            : graphics ? ["-DDUAL_SCREEN", "-Wl", "-D,__HIMEM__=0x8800,-D,__STACKSIZE__=0x0300"]
                            : ["-DDUAL_SCREEN"]));
                    if (dual)
                    {
                        if (GameWorkspace.FindData(projectDirectory, "src", Source.DualScreenEditions.ManualName) is not { } manualPath)
                        {
                            missing.Add("the manual (assets/manual/" + Source.DualScreenEditions.ManualName + ")");
                        }
                        else
                        {
                            var config = File.ReadAllText(dualConfig);
                            var columns = Source.DualScreenEditions.ManualColumnsOfConfig(config);
                            var document = Assets.ManualDocument.Parse(File.ReadAllText(manualPath));
                            var manual = document.Export(columns);
                            // The C128DCR's manual on the VDC is also drawn as bitmap pages, with its pictures.
                            byte[]? bitmap = null;
                            if (columns == 80 && Source.DualScreenEditions.HasBitmapManual(config))
                            {
                                var art = GameWorkspace.FindData(projectDirectory, "src", Assets.ManualBitmap.PictureFileName);
                                bitmap = Assets.ManualBitmap.Export(document,
                                    art is null ? null : Assets.SpriteDataset.FromJson(File.ReadAllText(art)));
                            }

                            var loader = Path.Combine(buildDirectory, "dual-cartridge.s");
                            var image = Path.Combine(buildDirectory, "dual-cartridge.bin");
                            cartridge = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".crt");
                            var crtPath = cartridge;
                            var crtName = name.ToUpperInvariant();
                            files.Add(new BuildFile(loader,
                                ReuCartridge.C128Loader(program, manual, bitmap, ReuCartridge.BitmapManualAddress)));
                            steps.Add(MarsBoot.Assemble(cc65, projectDirectory, loader, image, "0x8000"));
                            post.Add(() => File.WriteAllBytes(crtPath, ReuCartridge.C128Crt(crtName, File.ReadAllBytes(image))));
                            runPath = crtPath;
                        }
                    }

                    var edition = Path.Combine(sourceDirectory, "mars_edition.h");
                    if (ultimate && File.Exists(edition) && File.ReadAllText(edition).Contains("#define MARS_EDITION_ULTIMATE 1", StringComparison.Ordinal))
                    {
                        var loader = Path.Combine(buildDirectory, "mars-cartridge.s");
                        var image = Path.Combine(buildDirectory, "mars-cartridge.bin");
                        cartridge = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".crt");
                        var crtPath = cartridge;
                        var art = IsLargeMars(sourceDirectory) ? Path.Combine(sourceDirectory, "mars_large_art.inc") : null;
                        if (art is not null && !File.Exists(art)) missing.Add("the large tile art (mars_large_art.inc)");
                        // ca65 does not open an absolute include path on Windows: it is given relative to the loader.
                        files.Add(new BuildFile(loader, MarsBoot.Ultimate(program, art is null ? null : Path.GetRelativePath(buildDirectory, art))));
                        // The large tile edition only runs from the cartridge: it brings the tiles.
                        if (art is not null) runPath = cartridge;
                        steps.Add(MarsBoot.Assemble(cc65, projectDirectory, loader, image, "0x8000"));
                        post.Add(() => File.WriteAllBytes(crtPath, CrtWriter.MagicDesk("MARS CONQUEST", File.ReadAllBytes(image))));
                    }
                }
                else
                {
                    missing.Add("cc65 (extract it to .local-tools/cc65 or set CC65_HOME)");
                }

                break;
            }

            case "apple2":
            {
                // ProDOS file names start with a letter and have at most 15 characters.
                var diskName = (char.IsAsciiLetter(name[0]) ? name : "P" + name).ToUpperInvariant();
                diskName = diskName.Length > 15 ? diskName[..15] : diskName;
                var binary = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".apple");
                program = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".po");
                var template = AppleCommanderTool.LocateProDosTemplate(repositoryRoot, environment);
                // A program that uses the enhanced IIe features (MouseText, 80 columns) builds for apple2enh.
                var enhanced = sources.Any(path => File.ReadAllText(path).Contains("<apple2enh.h>", StringComparison.Ordinal));
                var large = graphics && Source.AppleGraphics.Is128K(profileId);
                var mars = large && File.Exists(Path.Combine(sourceDirectory, "mars_engine.h"));
                var bootFile = Path.Combine(buildDirectory, "mars.system");
                var linkerConfig = Path.Combine(buildDirectory, Apple128k.ConfigFileName);
                if (Cc65Toolchain.Locate(repositoryRoot, environment) is { } cc65)
                {
                    if (large)
                    {
                        // Enhanced IIe with 128 KB: 65C02 library, Language Card image in a second file (GAME.LCX).
                        files.Add(new BuildFile(linkerConfig, (mars ? MarsBoot.AppleLinker : Apple128k.LinkerConfig).ReplaceLineEndings("\n")));
                        steps.Add(cc65.CreateBuild("apple2enh", sources, binary, projectDirectory, graphics, linkerConfig,
                            fps, settings("RETRO_A2_AUX_SPRITES") == "1"));
                        if (mars)
                        {
                            var loader = Path.Combine(buildDirectory, "mars-loader.s");
                            files.Add(new BuildFile(loader, MarsBoot.Apple(binary)));
                            steps.Add(MarsBoot.Assemble(cc65, projectDirectory, loader, bootFile, "0x2000"));
                        }
                    }
                    else
                    {
                        steps.Add(cc65.CreateBuild(Cc65Toolchain.TargetFor("apple2", enhanced), sources, binary, projectDirectory, graphics, fps: fps));
                    }
                }
                else
                {
                    missing.Add("cc65 (extract it to .local-tools/cc65 or set CC65_HOME)");
                }

                if (AppleCommanderTool.Locate(repositoryRoot, environment) is not { } commander)
                {
                    missing.Add("AppleCommander (put ac.exe in .local-tools/applecommander or set APPLECOMMANDER)");
                }
                else if (template is null)
                {
                    missing.Add("a bootable ProDOS image (ProDOS_2_4_3.po in the AppleWin folder)");
                }
                else
                {
                    var startup = Path.Combine(buildDirectory, "startup.bas");
                    copies.Add(new BuildCopy(template, program));
                    files.Add(new BuildFile(startup, $"10 PRINT CHR$(4);\"-{diskName}\"\n"));
                    if (graphics || enhanced || sources.Any(source => Path.GetFileName(source) == "ss_term_cc65.c" || File.ReadAllText(source).Contains("hcm_engine.h", StringComparison.Ordinal)))
                    {
                        // A graphics program (or the 30 KB HCM text edition) is large; the stock template disk only has room once its utilities are removed.
                        foreach (var utility in new[]
                                 {
                                     "COPYIIPLUS.8.4", "CAT.DOCTOR", "UNSHRINK", "BLOCKWARDEN", "MR.FIXIT.Y2K",
                                     "FASTDSK", "FASTDSK.CONF", "FASTDSK.SYSTEM", "MINIBAS",
                                 })
                        {
                            steps.Add(new ToolCommand(commander.Executable, ["-d", program, utility], projectDirectory));
                        }
                    }

                    if (mars)
                    {
                        foreach (var existing in new[] { "BASIC.SYSTEM", "QUIT.SYSTEM" })
                            steps.Add(new ToolCommand(commander.Executable, ["-d", program, existing], projectDirectory));
                        steps.Add(new ToolCommand(commander.Executable, ["-p", program, "MARS.SYSTEM", "sys", "0x2000"],
                            projectDirectory, StdinFile: bootFile));
                    }
                    else steps.AddRange(commander.CreateDiskSteps(program, binary, diskName, projectDirectory));
                    if (large)
                    {
                        steps.Add(commander.CreateBinaryStep(program, binary + ".lcx", Apple128k.LanguageCardFile, projectDirectory));
                    }
                    // ProDOS starts the first .SYSTEM file; QUIT.SYSTEM would show the menu instead of BASIC.SYSTEM + STARTUP.
                    if (!mars)
                    {
                        steps.Add(new ToolCommand(commander.Executable, ["-d", program, "QUIT.SYSTEM"], projectDirectory));
                        steps.Add(new ToolCommand(commander.Executable, ["-bas", program, "STARTUP"], projectDirectory, StdinFile: startup));
                    }
                }

                break;
            }

            case "cpm-z80":
            {
                program = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".com");
                runner = null;
                if (Z88dkToolchain.Locate(repositoryRoot, environment) is { } z88dk)
                {
                    steps.Add(z88dk.CreateBuild("cpm", sources, program, projectDirectory, graphics));

                    // The C128 boots the owner's CP/M 3 system disk (never shipped) in drive A and the program sits on a
                    // generated 1581 data disk in drive B: run it with  B:  then the program name.
                    systemDisk = LocateCpmSystemDisk(repositoryRoot, environment);
                    if (systemDisk is not null)
                    {
                        var dataDisk = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".d81");
                        var cpmName = (name.Length > 8 ? name[..8] : name).ToUpperInvariant() + ".COM";
                        post.Add(() => Cpm1581DataDisk.Create(dataDisk, [(cpmName, File.ReadAllBytes(program))]));
                        runPath = dataDisk;
                        runner = "c128";
                    }
                }
                else
                {
                    missing.Add("Z88DK (extract it to .local-tools/z88dk or set Z88DK_HOME)");
                }

                break;
            }

            case "amiga":
            {
                program = Path.Combine(buildDirectory, name.ToLowerInvariant());
                if (AmigaGccToolchain.Locate(environment) is { } gcc)
                {
                    var runtime = AmigaGccToolchain.LvglRuntimeDirectory(repositoryRoot);
                    if (AmigaGccToolchain.UsesLvgl(sources) && File.Exists(Path.Combine(runtime, "build.sh")))
                    {
                        // LVGL form: the runtime supplies main(), the display driver and LVGL itself.
                        steps.Add(gcc.CreateLvglBuild(runtime, projectDirectory, program,
                            kickstart13: profileId == Source.AmigaWorkbench.A500));
                    }
                    else
                    {
                        steps.Add(gcc.CreateBuild(sources, program, projectDirectory, graphics,
                            !Source.AmigaGraphics.MachineForProfile(profileId).BootsFromFolder, fps,
                            graphics && settings("RETRO_ASM_AMIGA_BLIT") == "1"));
                    }
                }
                else
                {
                    missing.Add("amiga-gcc in WSL (run .local-tools/amiga-build.sh to build it into ~/amiga/opt)");
                }

                break;
            }

            case Source.ClassicComputers.Atari8Id:
            case Source.ClassicComputers.SpectrumId:
            case Source.ClassicComputers.Vic20Id:
                program = Source.ClassicComputers.PlanBuild(platformId, profileId, name, sources, projectDirectory, repositoryRoot, environment, files, steps, missing);
                break;

            case Source.AtariSt.Id:
            {
                program = Path.Combine(buildDirectory, Source.AtariSt.ProgramName(projectName).ToLowerInvariant() + ".prg");
                if (AtariStToolchain.Locate(repositoryRoot, environment) is { } atari)
                {
                    var defines = new List<string>();
                    if (Source.AtariSt.IsMono(profileId)) defines.Add("-DRETRO_ST_MONO=1");
                    if (Source.AtariSt.IsSte(profileId)) defines.Add("-DRETRO_STE=1");
                    var gem = sources.Any(path => File.ReadAllText(path).Contains("<gem.h>", StringComparison.Ordinal));
                    if (AmigaGccToolchain.UsesLvgl(sources) && !HasLvglSources(repositoryRoot))
                    {
                        missing.Add(MissingLvglSources);
                    }
                    else if (AmigaGccToolchain.UsesLvgl(sources))
                    {
                        var mono = Source.AtariSt.IsMono(profileId);
                        var (width, height) = Source.LvglForms.WindowSize(platformId, profileId);
                        defines.AddRange([mono ? "-DLV_COLOR_DEPTH=1" : "-DLV_COLOR_DEPTH=8",
                            "-DCS_GUI_WIDTH=" + width, "-DCS_GUI_HEIGHT=" + height]);
                        var drivers = Source.LvglForms.DriverSources(platformId, sources, repositoryRoot);
                        steps.AddRange(atari.CreateLvglBuild(
                            Source.LvglForms.LvglDirectory(repositoryRoot), Source.LvglForms.RuntimeDirectory(repositoryRoot),
                            Source.LvglForms.LvglSources(repositoryRoot), [.. sources, .. drivers],
                            Path.Combine(buildDirectory, mono ? "lvgl-mono" : "lvgl-colour"), program, projectDirectory, defines, gem, files));
                    }
                    else
                    {
                        steps.Add(atari.CreateBuild(sources, program, projectDirectory, graphics, defines, gem, fps));
                    }
                }
                else
                {
                    missing.Add("the m68k-atari-mintelf GCC (extract it to .local-tools/atari-gcc or set ATARI_GCC_HOME)");
                }

                break;
            }

            case Source.AcornComputers.ArchimedesId:
            case Source.AcornComputers.RiscPcId:
            {
                var application = AcornPackage.ApplicationName(name);
                var runImage = Path.Combine(buildDirectory, "RunImage");
                program = Path.Combine(buildDirectory, application, "!RunImage,ff8");
                var disc = Path.Combine(buildDirectory, name.ToLowerInvariant() + ".adf");
                runPath = disc;
                if (AcornToolchain.Locate(environment) is { } riscosGcc)
                {
                    var startup = Path.Combine(buildDirectory, "crt0.s");
                    files.Add(new BuildFile(startup, Source.AcornComputers.StartupAssembler(platformId).ReplaceLineEndings("\n")));
                    if (AmigaGccToolchain.UsesLvgl(sources) && !HasLvglSources(repositoryRoot))
                    {
                        missing.Add(MissingLvglSources);
                    }
                    else if (AmigaGccToolchain.UsesLvgl(sources))
                    {
                        var (width, height) = Source.LvglForms.WindowSize(platformId, profileId);
                        steps.Add(riscosGcc.CreateLvglBuild(platformId, profileId,
                            Source.LvglForms.LvglDirectory(repositoryRoot), Source.LvglForms.RuntimeDirectory(repositoryRoot),
                            Source.LvglForms.LvglSources(repositoryRoot),
                            [.. sources, .. Source.LvglForms.DriverSources(platformId, sources, repositoryRoot)],
                            startup, Path.Combine(buildDirectory, "obj"), runImage, projectDirectory,
                            ["-DCS_GUI_WIDTH=" + width, "-DCS_GUI_HEIGHT=" + height], files));
                    }
                    else
                    {
                        steps.Add(riscosGcc.CreateBuild(platformId, profileId, sources, startup, Path.Combine(buildDirectory, "obj"),
                            runImage, projectDirectory, graphics));
                    }
                    var desktop = sources.Any(path => Path.GetFileName(path).Equals("riscos_wimp.c", StringComparison.OrdinalIgnoreCase));
                    // The high-resolution games keep two 512 x 384 canvases and 16 x 16 tiles: more than the ordinary 640 KB slot.
                    var slot = AmigaGccToolchain.UsesLvgl(sources) || Source.HiResEditions.IsHiResRiscOs(profileId)
                        ? AcornPackage.LvglSlotKb : AcornPackage.DefaultSlotKb;
                    post.Add(() => AcornPackage.Write(runImage, buildDirectory, disc, name, desktop, DateTime.Now, slot));
                }
                else
                {
                    missing.Add("WSL with the GCCSDK APCS-26 compiler (set RISCOS_GCC to its prefix)");
                }

                break;
            }
            case Source.Msx.Id:
                program = Source.Msx.PlanBuild(profileId, name, sources, projectDirectory, repositoryRoot, environment, graphics,
                    steps, missing, post, ref runPath, ref runner);
                break;

            case Source.MegaDrive.Id:
                program = Source.MegaDrive.PlanBuild(profileId, name, sources, projectDirectory, repositoryRoot, environment, files, steps, missing, post);
                break;
            case Source.Nes.Id:
                program = Source.Nes.PlanBuild(profileId, name, sources, projectDirectory, repositoryRoot, environment, files, steps, missing, post);
                break;

            case Source.Sega.SmsId:
            case Source.Sega.GameGearId:
                program = Source.Sega.PlanBuild(platformId, name, sources, projectDirectory, repositoryRoot, environment, steps, missing, post);
                break;

            case Source.GameBoy.Id:
                program = Source.GameBoy.PlanBuild(profileId, name, sources, projectDirectory, repositoryRoot, environment, missing, steps, post);
                break;

            case Source.Lynx.Id:
                program = Source.Lynx.PlanBuild(name, sources, projectDirectory, repositoryRoot, environment, steps, missing, post);
                break;

            default:
                if (Source.RetroMachines.Find(platformId) is { } machine)
                {
                    program = Source.RetroMachines.PlanBuild(machine, profileId, name, sources, projectDirectory, repositoryRoot, environment, files, steps, missing);
                    runPath = Source.RetroMachines.DiskImage(machine, profileId, program, post);
                    break;
                }

                throw new ArgumentException($"Platform '{platformId}' has no source build.", nameof(platformId));
        }

        // MS-DOS Panels lists its programs in apps.cfg and Amiga Panels is built from the runtime's sources: a project of
        // either may have no C sources of its own.
        if (sources.Length == 0 && platformId != Dos.DosDesktopRetroPlatform.PlatformId && platformId != AmigaPanelsPlatform.PlatformId)
        {
            missing.Add("a C source file in the src folder");
        }

        return new SourceBuildPlan(copies, files, steps, program, runner, missing, post, runPath, systemDisk, cartridge);
    }

    private const string MissingLvglSources =
        "the LVGL sources of a ClassicStudio checkout (platforms/dos/runtime/third_party/lvgl-v8.3)";

    private static bool HasLvglSources(string repositoryRoot) =>
        Directory.Exists(Path.Combine(Source.LvglForms.LvglDirectory(repositoryRoot), "src"));

    /// <summary>
    /// Finds the CP/M 3 system disk (a .d71 image the owner supplies) via CPM128_SYSTEM_DISK or <c>.local-tools/cpm128</c>.
    /// </summary>
    public static string? LocateCpmSystemDisk(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var configured = environment("CPM128_SYSTEM_DISK");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return configured;
        }

        var folder = Path.Combine(repositoryRoot, ".local-tools", "cpm128");
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.d71", SearchOption.TopDirectoryOnly).OrderBy(path => path, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
            : null;
    }
    private static bool IsLargeMars(string sourceDirectory)
    {
        var edition = Path.Combine(sourceDirectory, "mars_edition.h");
        return File.Exists(edition) && File.ReadAllText(edition).Contains("#define MARS_LARGE 1", StringComparison.Ordinal);
    }

}
