using System.Diagnostics;
using ClassicMacIde.Core.Platforms.Toolchains;
using Xunit;

namespace ClassicMacIde.Core.Tests.Dos;

public sealed class AmigaGfxBackendTests
{
    private const string Stub = """
        #include "retro_gfx.h"
        int main(void)
        {
            unsigned char t[64] = {0}; RetroGfxInfo i; int k = 0;
            if (retro_gfx_open("t")) return 20;
            retro_gfx_get_info(&i);
            retro_gfx_define_tile(1, t); retro_gfx_clear(0); retro_gfx_tile(1, 1, 1);
            retro_gfx_fill(0, 0, 8, 8, 2); retro_gfx_frame(0, 0, 8, 8, 3); retro_gfx_line(0, 0, 9, 9, 4);
            retro_gfx_text(0, 0, 1, "x"); retro_gfx_sprite(0, 1, 1, 1); retro_gfx_sprite_ex(1, 1, 1, 1, 2, 2);
            retro_gfx_present(); retro_gfx_beep(); k = retro_gfx_poll_key(); retro_gfx_close();
            return k;
        }
        """;

    [Fact]
    public void AmigaGraphicsBackendCompilesWithTheRealToolchain()
    {
        var toolchain = AmigaGccToolchain.Locate();
        if (toolchain is null) return;   // skipped: amiga-gcc is not installed in WSL
        var games = FindGamesFolder();
        var work = Path.Combine(Path.GetTempPath(), "cms-amiga-gfx-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try
        {
            File.Copy(Path.Combine(games, "retro_gfx.h"), Path.Combine(work, "retro_gfx.h"));
            File.Copy(Path.Combine(games, "retro_gfx_dirty.h"), Path.Combine(work, "retro_gfx_dirty.h"));
            File.Copy(Path.Combine(games, "retro_gfx_fps.h"), Path.Combine(work, "retro_gfx_fps.h"));
            File.Copy(Path.Combine(games, "retro_gfx_amiga.c"), Path.Combine(work, "retro_gfx_amiga.c"));
            File.WriteAllText(Path.Combine(work, "main.c"), Stub);
            var output = Path.Combine(work, "gfxtest").Replace('\\', '/');
            var command = toolchain.CreateBuild(["main.c", "retro_gfx_amiga.c"], output, work.Replace('\\', '/'));
            var start = new ProcessStartInfo(command.FileName) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in command.Arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            Assert.True(process.WaitForExit(120_000), "compiler timed out");
            Assert.True(process.ExitCode == 0, await_(errors));
            Assert.True(File.Exists(Path.Combine(work, "gfxtest")));
        }
        finally
        {
            try { Directory.Delete(work, true); } catch (IOException) { }
        }
    }

    private static string await_(Task<string> task) => task.GetAwaiter().GetResult();

    private static string FindGamesFolder()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "ClassicMacIde.Core", "Platforms", "Source", "Games");
            if (Directory.Exists(candidate)) return candidate;
        }

        throw new DirectoryNotFoundException("Games source folder not found");
    }
}
