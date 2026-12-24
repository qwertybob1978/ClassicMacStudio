using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Platforms.Emulators;

/// <summary>
/// The emulator of one <see cref="RetroMachine"/>: found through an environment variable or a folder under
/// <c>.local-tools</c>, and started with the hardware arguments of the profile.
/// </summary>
public sealed class MachineRunner : IEmulatorRunner
{
    private sealed record Emulator(
        string DisplayName, string Variable, string Folder, string[] Executables,
        Func<MachineProfile, string, string[]> Arguments, bool VariableIsFolder = false);

    private static string[] Vice(MachineProfile profile, string program) => ["-default", .. profile.EmulatorArguments, "-autostart", program];

    private static readonly Dictionary<string, Emulator> Emulators = new()
    {
        // VICE is one folder (VICE_HOME) with one executable per machine.
        ["vice-pet"] = new("VICE", "VICE_HOME", "vice", ["xpet.exe"], Vice, VariableIsFolder: true),
        ["vice-plus4"] = new("VICE", "VICE_HOME", "vice", ["xplus4.exe"], Vice, VariableIsFolder: true),
        // B-em selects the model with -m<n> and boots the disk with -autoboot (as if SHIFT+BREAK were pressed).
        ["b-em"] = new("B-em", "B_EM", "b-em", ["b-em.exe"],
            (profile, program) => [.. profile.EmulatorArguments, "-autoboot", program]),
        // The disk image holds one program, GAME; the override is also what makes Caprice32 see the disk.
        ["caprice32"] = new("Caprice32", "CAPRICE32", "caprice32", ["cap32.exe"],
            (profile, program) => [.. profile.EmulatorArguments, "-a", "run\"game", program]),
        // A disk image given without an option goes into drive 0 and boots.
        ["trs80gp"] = new("trs80gp", "TRS80GP", "trs80gp", ["trs80gp.exe", Path.Combine("windows", "trs80gp.exe")],
            (profile, program) => [.. profile.EmulatorArguments, program]),
        ["oricutron"] = new("Oricutron", "ORICUTRON", "oricutron", ["oricutron.exe"],
            (profile, program) => [.. profile.EmulatorArguments, "-t", program]),
    };

    private readonly Emulator _emulator;

    public MachineRunner(RetroMachine machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        _emulator = Emulators[machine.EmulatorId];
        Id = machine.EmulatorId;
        PlatformId = machine.PlatformId;
    }

    public string Id { get; }

    public string DisplayName => _emulator.DisplayName;

    public string PlatformId { get; }

    public string? Locate(string repositoryRoot, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var variable = environment(_emulator.Variable);
        var folder = Path.Combine(repositoryRoot, ".local-tools", _emulator.Folder);
        var folders = new List<string> { folder };
        if (Directory.Exists(folder))
        {
            folders.AddRange(Directory.EnumerateDirectories(folder)); // release archives unpack into a versioned folder
        }

        var candidates = new List<string?>();
        if (!string.IsNullOrWhiteSpace(variable))
        {
            if (_emulator.VariableIsFolder) folders.Insert(0, variable);
            else candidates.Add(variable);
        }

        candidates.AddRange(folders.SelectMany(directory => _emulator.Executables.Select(name => Path.Combine(directory, name))));
        return candidates.FirstOrDefault(File.Exists);
    }

    public bool Supports(MacTargetProfile profile) => profile.PlatformId == PlatformId;

    public EmulatorLaunch CreateLaunch(string executable, EmulatorRunRequest request)
    {
        var profile = RetroMachines.Find(PlatformId)!.Profile(request.Profile.Id);
        return new(executable, _emulator.Arguments(profile, request.ProgramPath), request.ProjectDirectory);
    }
}
