namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>The processor a 16-bit DOS program is compiled for.</summary>
public enum DosProcessor
{
    Intel8088,
    NecV20,
    Intel80286,
}

/// <summary>How floating point is compiled.</summary>
public enum DosCoprocessor
{
    /// <summary>Uses a coprocessor when the machine has one, else an emulator (Open Watcom's default, <c>-fpi</c>).</summary>
    Auto,

    /// <summary>No coprocessor instructions at all: arithmetic is library calls (<c>-fpc</c>).</summary>
    None,

    /// <summary>Requires an 8087 (<c>-fpi87</c>).</summary>
    Intel8087,

    /// <summary>Requires an 80287 (<c>-fpi87 -fp2</c>).</summary>
    Intel80287,

    /// <summary>Requires an 80387 or a processor with a built-in unit, such as the 486DX (<c>-fpi87 -fp3</c>).</summary>
    Intel80387,
}

/// <summary>
/// A DOS project's processor and coprocessor choice, kept in <c>dos-compiler.cfg</c> in the project folder, which
/// <c>platforms/dos/runtime/build.bat</c> reads. Without the file a Hercules build is compiled for a NEC V20 with an
/// 8087 (<see cref="Hercules"/>), every other build for an 8088 with an automatic coprocessor.
/// </summary>
public sealed record DosCompilerOptions(DosProcessor Processor = DosProcessor.Intel8088, DosCoprocessor Coprocessor = DosCoprocessor.Auto)
{
    public const string FileName = "dos-compiler.cfg";

    private static readonly string[] Processors = ["8086", "v20", "286"];
    private static readonly string[] Coprocessors = ["auto", "none", "8087", "287", "387"];

    /// <summary>The standard for Hercules builds: a PC or XT with a NEC V20 and an 8087.</summary>
    public static DosCompilerOptions Hercules { get; } = new(DosProcessor.NecV20, DosCoprocessor.Intel8087);

    /// <summary>The choice of a project without its own, for a <c>build.bat</c> display backend.</summary>
    public static DosCompilerOptions DefaultsFor(string? displayBackend) => displayBackend == "hercules" ? Hercules : new();

    public static DosCompilerOptions Load(string projectDirectory, string? displayBackend = null)
    {
        var path = Path.Combine(projectDirectory, FileName);
        var options = DefaultsFor(displayBackend);
        if (!File.Exists(path))
        {
            return options;
        }

        foreach (var line in File.ReadAllLines(path))
        {
            var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2)
            {
                continue;
            }

            var processor = Array.FindIndex(Processors, p => p.Equals(parts[1], StringComparison.OrdinalIgnoreCase));
            var coprocessor = Array.FindIndex(Coprocessors, p => p.Equals(parts[1], StringComparison.OrdinalIgnoreCase));
            if (parts[0].Equals("cpu", StringComparison.OrdinalIgnoreCase) && processor >= 0)
            {
                options = options with { Processor = (DosProcessor)processor };
            }
            else if (parts[0].Equals("fpu", StringComparison.OrdinalIgnoreCase) && coprocessor >= 0)
            {
                options = options with { Coprocessor = (DosCoprocessor)coprocessor };
            }
        }

        return options;
    }

    public void Save(string projectDirectory) => File.WriteAllText(
        Path.Combine(projectDirectory, FileName),
        $"cpu={Processors[(int)Processor]}\r\nfpu={Coprocessors[(int)Coprocessor]}\r\n");
}
