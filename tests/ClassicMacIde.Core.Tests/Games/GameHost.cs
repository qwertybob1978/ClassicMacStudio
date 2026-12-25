using System.Diagnostics;
using System.Reflection;
using ClassicMacIde.Core.Platforms.Source;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// Builds a portable game from its template sources with a plain gcc and the host graphics backend
/// (retro_gfx_host.c), runs it with scripted keys and returns the state the game printed. No emulator is involved.
/// </summary>
internal static class GameHost
{
    public static string? Gcc
    {
        get
        {
            foreach (var candidate in new[] { @"C:\msys64\mingw64\bin\gcc.exe", "/usr/bin/gcc" })
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                foreach (var name in new[] { "gcc.exe", "gcc" })
                {
                    if (directory.Length > 0 && File.Exists(Path.Combine(directory, name)))
                    {
                        return Path.Combine(directory, name);
                    }
                }
            }

            return null;
        }
    }

    public static string? SkipReason => Gcc is null && Environment.GetEnvironmentVariable("CMS_REQUIRE_GCC") != "1"
        ? "gcc is not installed (set CMS_REQUIRE_GCC=1 to make this an error)."
        : null;

    /// <summary>The C that follows the game's main.c in the test program: it runs the game and prints its state.</summary>
    private static string Driver(string game) => """
        #define main game_main
        #include "main.c"
        #undef main
        #include "retro_gfx_host.h"
        int main(int argc, char **argv)
        {
            int code;
            retro_gfx_host_script(argc > 1 ? argv[1] : "");
            code = game_main();
            printf("exit=%d\n", code);
            printf("checksum=%lu\ncolors=%d\nframes=%lu\n", retro_gfx_host_checksum(), retro_gfx_host_colors(), retro_gfx_host_frames());
        #ifdef RETRO_HOST_MONO
            printf("mono_missing=%lu\n", retro_gfx_host_mono_missing());
        #endif
        """ + "\n" + game switch
        {
            "depot-shift" => "    printf(\"level=%u\\nmoves=%lu\\npushes=%lu\\nsolved=%d\\n\", (unsigned)level_index, moves, pushes, solved());",
            "touchline-football" => "    printf(\"home=%u\\naway=%u\\nelapsed=%u\\n\", (unsigned)score[0], (unsigned)score[1], (unsigned)elapsed);",
            "watershed-strategy" => "    printf(\"year=%u\\ngold=%u\\nunits=%d\\ntowns=%u\\noutcome=%d\\n\", year, factions[PLAYER].treasury, (int)selected, (unsigned)controlled(PLAYER), outcome);",
            "harbor-management" => "    printf(\"day=%u\\ncash=%ld\\nport=%u\\nhold=%u\\n\", (unsigned)company.day, company.cash, (unsigned)company.port, (unsigned)cargo_used(&company));",
            "cellar-chase" => "    printf(\"score=%lu\\nlives=%u\\ndots=%u\\noutcome=%d\\n\", score, (unsigned)lives, (unsigned)dots_left, (int)maze_outcome);",
            "starfall-guard" => "    printf(\"score=%lu\\nlives=%u\\nwave=%u\\nalive=%u\\noutcome=%d\\n\", arc_score, (unsigned)arc_lives, (unsigned)arc_wave, (unsigned)arc_alive_count, (int)arc_outcome);",
            "ember-ledges" => "    printf(\"score=%lu\\nlives=%u\\nlevel=%u\\ngems=%u\\npy=%d\\nground=%d\\noutcome=%d\\n\", ledge_score, (unsigned)ledge_lives, (unsigned)ledge_level, (unsigned)ledge_gems, (int)ledge_y, (int)ledge_ground, (int)ledge_outcome);",
            "canyon-strike" => "    printf(\"score=%lu\\nlives=%u\\nscroll=%u\\nboss=%u\\noutcome=%d\\n\", can_score, (unsigned)can_lives, (unsigned)can_scroll, (unsigned)can_boss_on, (int)can_outcome);",
            "comet-courier" => "    printf(\"score=%u\\nlives=%u\\nhp=%u\\nammo=%u\\ngems=%u\\nkey=%u\\nx=%d\\ny=%d\\ncam=%u\\noutcome=%d\\n\", (unsigned)cm.score, (unsigned)cm.lives, (unsigned)cm.hp, (unsigned)cm.ammo, (unsigned)cm.gems, (unsigned)cm.key, (int)cm.x, (int)cm.y, (unsigned)cm.cam_x, (int)cm.outcome);",
            "orbit-pinball" => "    printf(\"score=%lu\\nball=%u\\nmult=%u\\nstate=%u\\ncam=%u\\noutcome=%d\\n\", pin_score, (unsigned)pin_ball, (unsigned)pin_mult, (unsigned)pin_state, (unsigned)pin_cam_row, (int)pin_outcome);",
            "torchlight-crypt" => "    printf(\"score=%lu\\nhp=%u\\nroom=%u\\nkey=%u\\noutcome=%d\\n\", td_score, (unsigned)td_hp, (unsigned)td_room, (unsigned)td_key, (int)td_outcome);",
            "sunset-circuit" => "    printf(\"outcome=%d\\nlap=%u\\nrank=%u\\ntime=%d\\ncrashes=%u\\nscore=%lu\\n\", (int)race_outcome, (unsigned)race_p.lap, (unsigned)race_rank(), (int)race_time, (unsigned)race_crashes, race_score);",
            "lantern-reach" => "    printf(\"credits=%ld\\nhull=%d\\nkills=%d\\nending=%d\\nmode=%u\\n\", credits, hull, kills, ending, (unsigned)mode);",
            "thistle-raid" => "    printf(\"score=%ld\\nlives=%u\\nmission=%u\\ndone=%u\\nending=%d\\nmode=%u\\n\", score, (unsigned)lives, (unsigned)mission, (unsigned)done, ending, (unsigned)mode);",
            "metro-planner" => "    printf(\"pop=%u\\nfunds=%ld\\nmonths=%u\\napproval=%u\\nending=%d\\n\", (unsigned)pop, funds, (unsigned)months, (unsigned)approval, ending);",
            _ => "",
        } + "\n    return 0;\n}\n";

    /// <summary>Writes the graphical template's sources next to the host backend and compiles them; returns the executable.</summary>
    public static string Build(string game, string directory, params string[] defines)
    {
        var templateId = game + PortableGameTemplate.GraphicsSuffix;
        var sources = PortableGameTemplate.ReadSourceFiles("retro_gfx_host.c", templateId);
        Directory.CreateDirectory(directory);
        foreach (var (name, text) in sources)
        {
            File.WriteAllText(Path.Combine(directory, name), text);
        }

        var assembly = typeof(PortableGameTemplate).Assembly;
        foreach (var name in new[] { "retro_gfx_host.h", "retro_gfx_host.c" })
        {
            using var stream = assembly.GetManifestResourceStream("ClassicMacIde.Games." + name)
                ?? throw new InvalidOperationException(name);
            using var reader = new StreamReader(stream);
            File.WriteAllText(Path.Combine(directory, name), reader.ReadToEnd());
        }

        // The driver replaces nothing: it includes the unmodified main.c of the template.
        File.WriteAllText(Path.Combine(directory, "driver.c"), "#include <stdio.h>\n" + Driver(game));
        var exe = Path.Combine(directory, "game.exe");
        var compile = Run(Gcc!, directory, ["-std=gnu99", "-Wall", "-Wno-unused-function", "-DRETRO_GRAPHICS=1", .. defines, "-o", exe, "driver.c", "retro_gfx_host.c", .. FlightGameAssets.Handles(game) ? new[] { "-DRETRO_TEST_HOOKS=1", "-Wno-unused-variable" } : [],
            .. sources.Keys.Where(Core.Assets.EditorAssetExport.IsRuntimeSource)]);
        Assert.True(compile.ExitCode == 0 && File.Exists(exe), "gcc failed:\n" + compile.Output);
        Assert.DoesNotContain("warning", compile.Output);
        return exe;
    }

    /// <summary>Runs the built game with a key script; returns the printed key=value lines. <paramref name="png"/> receives the final frame.</summary>
    public static Dictionary<string, string> Play(string exe, string keys, string? png = null)
    {
        var result = Run(exe, Path.GetDirectoryName(exe)!, [keys], png is null ? null : new Dictionary<string, string> { ["RETRO_HOST_OUT"] = png });
        Assert.Equal(0, result.ExitCode);
        return result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('=', 2))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => parts[0], parts => parts[1]);
    }

    private static (int ExitCode, string Output) Run(string file, string directory, params string[] arguments) =>
        Run(file, directory, arguments, null);

    private static (int ExitCode, string Output) Run(string file, string directory, string[] arguments, Dictionary<string, string>? environment)
    {
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        // MinGW's cc1 and the games it builds load their DLLs from the compiler folder.
        if (Gcc is { } gcc && Path.GetDirectoryName(gcc) is { } bin)
        {
            info.Environment["PATH"] = bin + Path.PathSeparator + info.Environment["PATH"];
        }

        foreach (var (name, value) in environment ?? [])
        {
            info.Environment[name] = value;
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(file);
        }

        return (process.ExitCode, output.Result + error.Result);
    }
}

public sealed class GameHostFactAttribute : FactAttribute
{
    public GameHostFactAttribute() => Skip = GameHost.SkipReason;
}
