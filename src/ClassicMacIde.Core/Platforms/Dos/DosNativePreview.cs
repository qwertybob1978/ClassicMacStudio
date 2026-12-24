using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>
/// Pixels of a native LVGL preview. Depth 1: one byte per pixel (non-zero is lit). Depth 8, 16 and 32: four bytes per
/// pixel in R,G,B,A order, already converted from the LVGL colour format (so RGB332/RGB565 quantisation is visible).
/// </summary>
public sealed record NativePreviewImage(int Width, int Height, int DepthBits, byte[] Pixels);

/// <summary>What the native preview needs: the project, the runtime sources and a cache folder.</summary>
public sealed record NativePreviewRequest(
    string ProjectDirectory,
    string RuntimeDirectory,
    string PreviewDirectory,
    string CacheDirectory,
    int Width,
    int Height,
    string GccPath,
    int ColorDepth = 1);

/// <summary>
/// Designer preview drawn by the real LVGL: the project's generated GUI code and LVGL are built with a host C
/// compiler against a framebuffer host (platforms/dos/preview) and run once. The LVGL objects are cached per
/// widget configuration, so only the generated form is recompiled on each change.
/// </summary>
public static class DosNativePreview
{
    /// <summary>Finds a host C compiler (MinGW-w64/MSYS2 gcc): CMS_GCC, a local tool folder, MSYS2, then PATH.</summary>
    public static string? LocateGcc(IEnumerable<string> searchRoots, Func<string, string?>? environment = null)
    {
        environment ??= ToolDirectories.Environment;
        var explicitPath = environment("CMS_GCC");
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
        {
            return explicitPath;
        }

        var candidates = new List<string>();
        foreach (var root in searchRoots)
        {
            candidates.Add(Path.Combine(root, ".local-tools", "mingw64", "bin", "gcc.exe"));
            candidates.Add(Path.Combine(root, ".local-tools", "msys64", "mingw64", "bin", "gcc.exe"));
        }

        candidates.Add(@"C:\msys64\mingw64\bin\gcc.exe");
        candidates.Add(@"C:\mingw64\bin\gcc.exe");
        foreach (var directory in (environment("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            candidates.Add(Path.Combine(directory.Trim('"'), "gcc.exe"));
            candidates.Add(Path.Combine(directory.Trim('"'), "gcc"));
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>Parses the host's output file.</summary>
    public static NativePreviewImage ParseOutput(byte[] data)
    {
        if (data.Length < 10 || data[0] != 'C' || data[1] != 'M' || data[2] != 'S' || data[3] != 'P')
        {
            throw new InvalidDataException("Not a native preview file.");
        }

        var width = BitConverter.ToUInt16(data, 4);
        var height = BitConverter.ToUInt16(data, 6);
        var depth = BitConverter.ToUInt16(data, 8);
        var count = width * height * (depth == 1 ? 1 : 4);
        if (data.Length < 10 + count)
        {
            throw new InvalidDataException("Native preview file is truncated.");
        }

        return new NativePreviewImage(width, height, depth, data.AsSpan(10, count).ToArray());
    }

    /// <summary>Converts a preview to BGRA32 bytes for WPF (Bgra32). Depth 1 maps lit pixels to white and the rest to black.</summary>
    public static byte[] ToBgra32(NativePreviewImage image)
    {
        var count = image.Width * image.Height;
        var result = new byte[count * 4];
        if (image.DepthBits == 1)
        {
            for (var i = 0; i < count; i++)
            {
                var value = image.Pixels[i] != 0 ? (byte)255 : (byte)0;
                result[i * 4] = value;
                result[i * 4 + 1] = value;
                result[i * 4 + 2] = value;
                result[i * 4 + 3] = 255;
            }

            return result;
        }

        for (var i = 0; i < count; i++)
        {
            result[i * 4] = image.Pixels[i * 4 + 2];
            result[i * 4 + 1] = image.Pixels[i * 4 + 1];
            result[i * 4 + 2] = image.Pixels[i * 4];
            result[i * 4 + 3] = image.Pixels[i * 4 + 3];
        }

        return result;
    }

    public static async Task<NativePreviewImage> RenderAsync(NativePreviewRequest request, CancellationToken cancellationToken = default)
    {
        var generated = Path.Combine(request.ProjectDirectory, GameWorkspace.ResolveSourceFolder(request.ProjectDirectory, "generated"));
        var guiTask = Path.Combine(generated, "gui_task.c");
        var widgetConfig = Path.Combine(generated, "lvgl_widget_config.h");
        var manifest = Path.Combine(generated, "lvgl_widget_sources.txt");
        foreach (var required in new[] { guiTask, widgetConfig, manifest })
        {
            if (!File.Exists(required))
            {
                throw new FileNotFoundException("Generate and save the project before the native preview.", required);
            }
        }

        var lvgl = Path.Combine(request.RuntimeDirectory, "third_party", "lvgl-v8.3");
        var lvglConfigDirectory = Path.Combine(request.RuntimeDirectory, "lvgl");
        var hostSource = Path.Combine(request.PreviewDirectory, "preview_host.c");
        var hostHeaders = Path.Combine(request.PreviewDirectory, "host");
        var gccDirectory = Path.GetDirectoryName(request.GccPath)!;

        var depth = request.ColorDepth;
        if (depth is not (1 or 8 or 16 or 32))
        {
            throw new ArgumentOutOfRangeException(nameof(request), depth, "Colour depth must be 1, 8, 16 or 32.");
        }

        var configHash = Hash(
            "depth" + depth + "-shim1",
            File.ReadAllText(widgetConfig),
            File.ReadAllText(Path.Combine(lvglConfigDirectory, "lv_conf.h")),
            File.ReadAllText(manifest));
        var objectDirectory = Path.Combine(request.CacheDirectory, "lvgl-" + configHash, "obj");
        Directory.CreateDirectory(objectDirectory);

        // The generated widget config fixes LV_COLOR_DEPTH; the preview shadows it with a copy that leaves the depth to -D.
        var shimDirectory = Path.Combine(request.CacheDirectory, "lvgl-" + configHash, "shim");
        Directory.CreateDirectory(shimDirectory);
        var shimLines = File.ReadAllLines(widgetConfig)
            .Where(line => !line.TrimStart().StartsWith("#define LV_COLOR_DEPTH", StringComparison.Ordinal));
        File.WriteAllLines(Path.Combine(shimDirectory, "lvgl_widget_config.h"), shimLines);

        var flags = new[]
        {
            "-std=gnu99", "-O1", "-w", "-DLV_CONF_INCLUDE_SIMPLE", "-DLV_COLOR_DEPTH=" + depth,
            "-I" + shimDirectory, "-I" + hostHeaders, "-I" + lvglConfigDirectory, "-I" + generated, "-I" + request.RuntimeDirectory,
            "-I" + lvgl, "-I" + Path.Combine(lvgl, "src"),
        };

        // A project with the extended PC package links it with a stand-in that finds no card and no EMS driver.
        var extendedSources = new List<string>();
        if (DosExtendedPackage.IsEnabled(request.ProjectDirectory))
        {
            var extended = Path.Combine(request.ProjectDirectory, DosExtendedPackage.FolderName);
            flags = [.. flags, "-I" + extended, "-DXPC_ENABLED"];
            extendedSources.AddRange(Directory.EnumerateFiles(extended, "*.c")
                .Where(path => !Path.GetFileName(path).Equals("xpc_hw.c", StringComparison.OrdinalIgnoreCase)));
            extendedSources.Add(Path.Combine(request.PreviewDirectory, "xpc_hw_none.c"));
        }

        var sources = LvglSources(lvgl, manifest);
        var objects = new List<string>();
        var pending = new List<(string Source, string Object)>();
        foreach (var source in sources)
        {
            var objectPath = Path.Combine(objectDirectory, Path.GetRelativePath(lvgl, source).Replace('\\', '_').Replace('/', '_') + ".o");
            objects.Add(objectPath);
            if (!File.Exists(objectPath))
            {
                pending.Add((source, objectPath));
            }
        }

        await Parallel.ForEachAsync(
            pending,
            new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount), CancellationToken = cancellationToken },
            async (item, token) =>
            {
                var partial = item.Object + ".tmp";
                await RunAsync(request.GccPath, gccDirectory, flags.Concat(new[] { "-c", item.Source, "-o", partial }).ToArray(), null, token);
                File.Move(partial, item.Object, overwrite: true);
            });

        var userEvents = Path.Combine(generated, "user_events.c");
        var formHash = Hash(
            configHash,
            File.ReadAllText(guiTask),
            File.Exists(userEvents) ? File.ReadAllText(userEvents) : "",
            File.ReadAllText(hostSource),
            string.Join('\u0001', extendedSources.Select(File.ReadAllText)));
        var buildDirectory = Path.Combine(request.CacheDirectory, "form-" + formHash);
        Directory.CreateDirectory(buildDirectory);
        var executable = Path.Combine(buildDirectory, "preview.exe");
        if (!File.Exists(executable))
        {
            var formObjects = new List<string>();
            foreach (var source in new[] { guiTask, hostSource }.Concat(extendedSources))
            {
                var output = Path.Combine(buildDirectory, Path.GetFileNameWithoutExtension(source) + ".o");
                await RunAsync(request.GccPath, gccDirectory, flags.Concat(new[] { "-c", source, "-o", output }).ToArray(), null, cancellationToken);
                formObjects.Add(output);
            }

            if (File.Exists(userEvents))
            {
                var output = Path.Combine(buildDirectory, "user_events.o");
                try
                {
                    await RunAsync(request.GccPath, gccDirectory, flags.Concat(new[] { "-c", userEvents, "-o", output }).ToArray(), null, cancellationToken);
                    formObjects.Add(output);
                }
                catch (InvalidOperationException)
                {
                    // Event handlers that need the target's libraries are left out of the preview.
                }
            }

            var response = Path.Combine(buildDirectory, "link.rsp");
            File.WriteAllLines(response, formObjects.Concat(objects).Select(path => "\"" + path.Replace('\\', '/') + "\""));
            await RunAsync(request.GccPath, gccDirectory, new[] { "-o", executable + ".tmp", "@" + response, "-lm" }, null, cancellationToken);
            File.Move(executable + ".tmp", executable, overwrite: true);
        }

        var outputFile = Path.Combine(buildDirectory, "preview.raw");
        if (File.Exists(outputFile))
        {
            File.Delete(outputFile);
        }

        await RunAsync(executable, gccDirectory, new[] { request.Width.ToString(), request.Height.ToString(), outputFile }, buildDirectory, cancellationToken);
        return ParseOutput(await File.ReadAllBytesAsync(outputFile, cancellationToken));
    }

    private static IEnumerable<string> LvglSources(string lvgl, string manifest)
    {
        var sources = new List<string>();
        foreach (var folder in new[] { "core", "hal", "draw", "font", "misc" })
        {
            sources.AddRange(Directory.EnumerateFiles(Path.Combine(lvgl, "src", folder), "*.c", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith("lv_tlsf.c", StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var line in File.ReadAllLines(manifest).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')))
        {
            sources.Add(Path.Combine(lvgl, "src", line.Replace('/', Path.DirectorySeparatorChar)));
        }

        sources.Add(Path.Combine(lvgl, "src", "extra", "lv_extra.c"));
        return sources.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase);
    }

    private static string Hash(params string[] parts)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u0001', parts)));
        return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
    }

    private static async Task RunAsync(string file, string pathPrefix, string[] arguments, string? workingDirectory, CancellationToken token)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (workingDirectory is not null)
        {
            start.WorkingDirectory = workingDirectory;
        }

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["PATH"] = pathPrefix + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start " + file);
        var output = process.StandardOutput.ReadToEndAsync(token);
        var error = process.StandardError.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{Path.GetFileName(file)} failed ({process.ExitCode}): {await error}{await output}".Trim());
        }
    }
}
