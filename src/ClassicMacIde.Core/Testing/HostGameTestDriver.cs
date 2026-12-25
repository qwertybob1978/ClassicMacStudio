using System.Diagnostics;
using System.Text;

namespace ClassicMacIde.Core.Testing;

/// <summary>
/// Runs a portable game headless: builds the game's C sources with gcc against the host graphics backend
/// (retro_gfx_host.c) plus a small driver that prints the game's test hooks, and feeds the script as scripted keys.
/// </summary>
public sealed class HostGameTestDriver : IGameTestDriver
{
    private const string DriverSource = """
        #include <stdio.h>
        #include <stdlib.h>
        #define main game_main
        #include "main.c"
        #undef main
        #include "retro_gfx_host.h"
        int main(int argc, char **argv)
        {
            int code, i, n = (int)(sizeof test_endings / sizeof test_endings[0]);
            char *keys = (char *)calloc(1, 1);
            if (argc > 1) {
                FILE *file = fopen(argv[1], "rb");
                long size;
                if (file) {
                    fseek(file, 0, SEEK_END);
                    size = ftell(file);
                    fseek(file, 0, SEEK_SET);
                    keys = (char *)realloc(keys, (size_t)size + 1);
                    size = (long)fread(keys, 1, (size_t)size, file);
                    keys[size] = 0;
                    fclose(file);
                }
            }
            retro_gfx_host_script(keys);
            code = game_main();
            printf("exit=%d\n", code);
            printf("frames=%lu\n", retro_gfx_host_frames());
            printf("endings=");
            for (i = 0; i < n; ++i) printf("%s%s", i ? "," : "", test_endings[i]);
            printf("\n");
            i = test_ending();
            printf("ending=%s\n", i >= 0 && i < n ? test_endings[i] : "none");
            test_dump();
            for (i = 0; i < RETRO_GFX_ROWS; ++i) printf("text.%d=%s\n", i, retro_gfx_host_text((unsigned char)i));
            return 0;
        }
        """;

    private static readonly object BuildLock = new();
    private readonly string _directory;
    private readonly IReadOnlyDictionary<string, string> _sources;
    private readonly string? _driver;
    private string? _exe;
    private string? _buildError;

    /// <param name="sources">The game's C sources by file name (main.c, the engine header, the data headers, retro_gfx.h ...) without a graphics backend.</param>
    /// <param name="workDirectory">An empty or private directory the build may write to.</param>
    /// <param name="driver">A C file to use instead of the script player: it includes <c>main.c</c> and has its own <c>main</c>,
    /// for tests that drive the engine directly (build it with <see cref="Build"/> and run the program).</param>
    public HostGameTestDriver(IReadOnlyDictionary<string, string> sources, string workDirectory, string? driver = null)
    {
        _sources = sources;
        _directory = workDirectory;
        _driver = driver;
    }

    public string Name => "host (gcc, headless)";

    /// <summary>The gcc to use: an installed MinGW or system gcc, or null.</summary>
    public static string? FindGcc()
    {
        foreach (var candidate in new[] { @"C:\msys64\mingw64\bin\gcc.exe", @"C:\msys64\ucrt64\bin\gcc.exe", "/usr/bin/gcc" })
        {
            if (File.Exists(candidate)) return candidate;
        }

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator))
        {
            foreach (var name in new[] { "gcc.exe", "gcc" })
            {
                if (directory.Length > 0 && File.Exists(Path.Combine(directory, name))) return Path.Combine(directory, name);
            }
        }

        return null;
    }

    public bool CanRun(GameTestScript script, out string reason)
    {
        reason = string.Empty;
        if (FindGcc() is null)
        {
            reason = "gcc was not found; install MinGW-w64 or gcc to run game tests on the host.";
            return false;
        }

        if (script.ToHostKeys(script.Steps.Count, out var problem) is null)
        {
            reason = problem ?? "The host harness cannot play this script.";
            return false;
        }

        return true;
    }

    public GameTestSnapshot Play(GameTestScript script, int stepCount)
    {
        var exe = Build();
        var keys = script.ToHostKeys(stepCount, out var problem) ?? throw new InvalidOperationException(problem);
        // Games stop when the script ends; a script that is shorter than MaxFrames is padded with idle frames.
        if (script.MaxFrames > keys.Length) keys += new string('.', script.MaxFrames - keys.Length);
        var scriptFile = Path.Combine(_directory, "script-" + Environment.CurrentManagedThreadId + ".keys");
        File.WriteAllText(scriptFile, keys, Encoding.ASCII);
        var result = Run(exe, _directory, scriptFile);
        if (result.ExitCode != 0) throw new InvalidOperationException("The game exited with code " + result.ExitCode + ":\n" + result.Output);
        var values = new Dictionary<string, string>();
        var text = new string[24];
        foreach (var line in result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.TrimEnd('\r').Split('=', 2);
            if (parts.Length != 2) continue;
            if (parts[0].StartsWith("text.", StringComparison.Ordinal) && int.TryParse(parts[0].AsSpan(5), out var row) && row is >= 0 and < 24) text[row] = parts[1];
            else values[parts[0]] = parts[1];
        }

        var ending = values.Remove("ending", out var e) ? e : "none";
        var endings = values.Remove("endings", out var list) ? list.Split(',', StringSplitOptions.RemoveEmptyEntries) : [];
        var frames = values.Remove("frames", out var f) && long.TryParse(f, out var n) ? n : 0;
        values.Remove("exit");
        return new GameTestSnapshot(values, ending, text.Select(row => row ?? string.Empty).ToArray(), frames, endings);
    }

    /// <summary>Compiles the game (once) and returns the executable path.</summary>
    public string Build()
    {
        lock (BuildLock)
        {
            if (_exe is not null) return _exe;
            if (_buildError is not null) throw new InvalidOperationException(_buildError);
            try
            {
                Directory.CreateDirectory(_directory);
                foreach (var (name, content) in _sources)
                {
                    if (name.StartsWith("retro_gfx_", StringComparison.Ordinal) && name.EndsWith(".c", StringComparison.Ordinal)) continue;
                    if (name.StartsWith("retro_game_", StringComparison.Ordinal) && name.EndsWith(".c", StringComparison.Ordinal)) continue;
                    File.WriteAllText(Path.Combine(_directory, name), content);
                }

                var assembly = typeof(HostGameTestDriver).Assembly;
                foreach (var name in new[] { "retro_gfx_host.h", "retro_gfx_host.c", "retro_gfx.h" })
                {
                    using var stream = assembly.GetManifestResourceStream("ClassicMacIde.Games." + name) ?? throw new InvalidOperationException(name);
                    using var reader = new StreamReader(stream);
                    File.WriteAllText(Path.Combine(_directory, name), reader.ReadToEnd());
                }

                File.WriteAllText(Path.Combine(_directory, "cms_test_driver.c"), _driver ?? DriverSource);
                var exe = Path.Combine(_directory, OperatingSystem.IsWindows() ? "game.exe" : "game");
                var gcc = FindGcc() ?? throw new InvalidOperationException("gcc was not found.");
                var dialect = _sources.ContainsKey("expedition_loop.h") || _sources.ContainsKey("mars_engine.h")
                    ? new[] { "-std=c89", "-pedantic", "-Wall" }
                    : new[] { "-std=gnu99", "-Wno-unused-function", "-Wno-unused-variable" };
                var compile = Run(gcc, _directory,
                    [.. dialect, "-DRETRO_GRAPHICS=1", "-DRETRO_TEST_HOOKS=1",
                     .. _sources.ContainsKey("mars_palette.h") ? new[] { "-DRETRO_MARS_PALETTE=1" } : [],
                     "-o", exe, "cms_test_driver.c", "retro_gfx_host.c", .. _sources.Keys.Where(Assets.EditorAssetExport.IsRuntimeSource)]);
                if (compile.ExitCode != 0 || !File.Exists(exe)) throw new InvalidOperationException("gcc failed:\n" + compile.Output);
                return _exe = exe;
            }
            catch (InvalidOperationException error)
            {
                _buildError = error.Message;
                throw;
            }
        }
    }

    private static (int ExitCode, string Output) Run(string file, string directory, params string[] arguments)
    {
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);
        // MinGW's cc1 and the games it builds load their DLLs from the compiler folder.
        if (FindGcc() is { } gcc && Path.GetDirectoryName(gcc) is { Length: > 0 } bin)
        {
            info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(120_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(file);
        }

        return (process.ExitCode, output.Result + error.Result);
    }
}
