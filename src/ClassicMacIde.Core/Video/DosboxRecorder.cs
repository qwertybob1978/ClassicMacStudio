using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ClassicMacIde.Core.Video;

/// <summary>What to record: a DOS program, for how long, and how the MP4 comes out.</summary>
public sealed record VideoRecordingRequest
{
    /// <summary>The built DOS program; its folder is drive C: of the recording machine.</summary>
    public required string ProgramPath { get; init; }
    public string Arguments { get; init; } = "";
    public required string OutputPath { get; init; }
    /// <summary>Length of the finished video in seconds.</summary>
    public required double Seconds { get; init; }
    /// <summary>Time the program gets to set its video mode before the recorder starts.</summary>
    public double WarmUpSeconds { get; init; } = 5;
    /// <summary>Keys typed before the recorder starts, for example <c>" r"</c> to pause and rewind the tracker.</summary>
    public string KeysBefore { get; init; } = "";
    /// <summary>Keys typed once the recorder runs, for example <c>" "</c> to play.</summary>
    public string KeysAfter { get; init; } = "";
    /// <summary>Height of the video; the width follows the 4:3 picture of a VGA monitor.</summary>
    public int Height { get; init; } = 1080;
    public double FadeSeconds { get; init; } = 2;
    /// <summary>Seconds cut from the start of the capture: the time before the program was told to play.</summary>
    public double SkipSeconds { get; init; }
    public bool KeepCapture { get; init; }
    /// <summary>DOSBox's machine: <c>svga_s3</c>, or <c>hercules</c> for a Hercules program.</summary>
    public string Machine { get; init; } = "svga_s3";

    public int Width => Height * 4 / 3 / 2 * 2;
}

/// <summary>
/// Records a DOS program with DOSBox's own recorder (picture and emulated sound only: no window frame, no other sounds of
/// the computer) and turns the capture into an MP4 with FFmpeg.
/// </summary>
public static class DosboxRecorder
{
    /// <summary>A request prepared for the DOS tracker: it starts paused at the first row, so the song is recorded whole.</summary>
    public static VideoRecordingRequest ForTracker(VideoRecordingRequest request) => request with
    {
        Arguments = request.Arguments.Length > 0 ? request.Arguments : "/C:sb16 /V:vga /R:44100",
        KeysBefore = " r",
        KeysAfter = " ",
    };

    /// <summary>The DOSBox configuration of a recording: a Sound Blaster 16, no other sound sources, all the speed it can get.</summary>
    public static string Configuration(VideoRecordingRequest request, string captureFolder)
    {
        var program = Path.GetFullPath(request.ProgramPath);
        return string.Join("\r\n",
            "[sdl]", "fullscreen=false", "output=surface", "priority=highest,highest",
            "[dosbox]", "machine=" + request.Machine, "memsize=32", "captures=" + Path.GetFullPath(captureFolder),
            "[render]", "frameskip=0", "aspect=false", "scaler=none",
            "[cpu]", "core=dynamic", "cputype=auto", "cycles=max",
            "[mixer]", "nosound=false", "rate=44100", "blocksize=1024", "prebuffer=40",
            "[midi]", "mpu401=none", "mididevice=none",
            "[sblaster]", "sbtype=sb16", "sbbase=220", "irq=7", "dma=1", "hdma=5", "sbmixer=true", "oplmode=auto", "oplrate=44100",
            "[gus]", "gus=false",
            "[speaker]", "pcspeaker=false", "tandy=off", "disney=false",
            "[autoexec]", "set BLASTER=A220 I7 D1 H5 T6",
            $"mount c \"{Path.GetDirectoryName(program)}\"", "c:",
            $"{Path.GetFileName(program)} {request.Arguments}".TrimEnd(),
            "");
    }

    /// <summary>
    /// The FFmpeg arguments that turn the captured AVI files (DOSBox starts a new one when the video mode changes) into one
    /// MP4: sharp pixels, 4:3, H.264 and AAC as video sites expect them.
    /// </summary>
    public static IReadOnlyList<string> FfmpegArguments(IReadOnlyList<string> captures, VideoRecordingRequest request)
    {
        if (captures.Count == 0) { throw new ArgumentException("There is nothing to convert.", nameof(captures)); }
        var arguments = new List<string> { "-hide_banner", "-nostdin", "-y", "-loglevel", "error" };
        foreach (var capture in captures) { arguments.AddRange(["-i", capture]); }

        var culture = CultureInfo.InvariantCulture;
        // A whole-number upscale first keeps the pixel edges even, then one smooth step to the video size.
        var scale = string.Create(culture, $"fps=60,scale=iw*3:ih*3:flags=neighbor,scale={request.Width}:{request.Height}:flags=bicubic,setsar=1,format=yuv420p");
        var graph = string.Concat(captures.Select((_, i) => $"[{i}:v]{scale}[v{i}];[{i}:a]aresample=48000[a{i}];")) +
                    string.Concat(captures.Select((_, i) => $"[v{i}][a{i}]")) +
                    $"concat=n={captures.Count}:v=1:a=1[vj][aj];" +
                    string.Create(culture, $"[vj]trim=start={request.SkipSeconds:0.###},setpts=PTS-STARTPTS[vc];[aj]atrim=start={request.SkipSeconds:0.###},asetpts=PTS-STARTPTS[ac]");
        var fade = Math.Clamp(request.FadeSeconds, 0, request.Seconds);
        var start = string.Create(culture, $"{request.Seconds - fade:0.###}");
        var length = string.Create(culture, $"{fade:0.###}");
        graph += fade > 0 ? $";[vc]fade=t=out:st={start}:d={length}[v];[ac]afade=t=out:st={start}:d={length}[a]" : ";[vc]null[v];[ac]anull[a]";
        arguments.AddRange(["-filter_complex", graph, "-map", "[v]", "-map", "[a]",
            "-t", string.Create(culture, $"{request.Seconds:0.###}"),
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-c:a", "aac", "-b:a", "320k",
            "-movflags", "+faststart", Path.GetFullPath(request.OutputPath)]);
        return arguments;
    }

    /// <summary>Runs DOSBox, records, converts, and returns the MP4's path.</summary>
    [SupportedOSPlatform("windows")]
    public static async Task<string> RecordAsync(string dosbox, string ffmpeg, VideoRecordingRequest request,
        IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        if (!File.Exists(request.ProgramPath)) { throw new FileNotFoundException("Build the program first.", request.ProgramPath); }
        if (request.Seconds is <= 0 or > 3600) { throw new ArgumentOutOfRangeException(nameof(request), "Record between one second and one hour."); }
        var work = Path.Combine(Path.GetTempPath(), "classicstudio-record-" + Guid.NewGuid().ToString("N"));
        var captures = Path.Combine(work, "capture");
        Directory.CreateDirectory(captures);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(request.OutputPath))!);
        var configuration = Path.Combine(work, "record.conf");
        await File.WriteAllTextAsync(configuration, Configuration(request, captures), cancel);

        var info = new ProcessStartInfo(dosbox) { UseShellExecute = false, WorkingDirectory = work };
        info.ArgumentList.Add("-conf");
        info.ArgumentList.Add(configuration);
        info.ArgumentList.Add("-noconsole");
        // Window messages reach SDL only with the windib driver.
        info.Environment["SDL_VIDEODRIVER"] = "windib";
        using var process = Process.Start(info) ?? throw new InvalidOperationException("DOSBox did not start.");
        try
        {
            progress?.Report("DOSBox is starting the program...");
            await Wait(process, request.WarmUpSeconds, cancel);
            foreach (var key in request.KeysBefore) { await Window.Type(process, key, cancel); }
            await Wait(process, 0.5, cancel);
            await Window.ToggleCapture(process, cancel);
            var lead = Stopwatch.StartNew();
            if (request.KeysAfter.Length > 0)
            {
                await Wait(process, 0.5, cancel);
                foreach (var key in request.KeysAfter) { await Window.Type(process, key, cancel); }
                // What was captured before the program played is cut off again.
                request = request with { SkipSeconds = request.SkipSeconds + lead.Elapsed.TotalSeconds + 0.2 };
            }

            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalSeconds < request.Seconds + request.SkipSeconds + 1)
            {
                progress?.Report($"Recording {watch.Elapsed:m\\:ss} of {TimeSpan.FromSeconds(request.Seconds):m\\:ss}. Leave the DOSBox window open.");
                await Wait(process, Math.Min(1, request.Seconds + request.SkipSeconds + 1 - watch.Elapsed.TotalSeconds), cancel);
            }

            await Window.ToggleCapture(process, cancel);
            await Wait(process, 1, cancel);
        }
        finally
        {
            if (!process.HasExited) { process.Kill(); process.WaitForExit(5000); }
        }

        var files = Directory.GetFiles(captures, "*.avi").Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (files.Count == 0) { throw new InvalidOperationException("DOSBox recorded nothing."); }

        progress?.Report("Converting to MP4...");
        await Convert(ffmpeg, FfmpegArguments(files, request), cancel);
        progress?.Report("Checking the sound...");
        await VideoSound.Require(ffmpeg, request.OutputPath, cancel);
        if (request.KeepCapture)
        {
            for (var i = 0; i < files.Count; i++) { File.Copy(files[i], Path.ChangeExtension(request.OutputPath, i == 0 ? ".avi" : $".{i}.avi"), true); }
        }

        try { Directory.Delete(work, true); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return Path.GetFullPath(request.OutputPath);
    }

    private static async Task Wait(Process process, double seconds, CancellationToken cancel)
    {
        if (seconds > 0) { await Task.Delay(TimeSpan.FromSeconds(seconds), cancel); }
        if (process.HasExited) { throw new InvalidOperationException("DOSBox closed before the recording was complete."); }
    }

    private static async Task Convert(string ffmpeg, IReadOnlyList<string> arguments, CancellationToken cancel)
    {
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var argument in arguments) { info.ArgumentList.Add(argument); }
        using var process = Process.Start(info) ?? throw new InvalidOperationException("FFmpeg did not start.");
        try
        {
            var errors = await process.StandardError.ReadToEndAsync(cancel);
            await process.WaitForExitAsync(cancel);
            if (process.ExitCode != 0) { throw new InvalidOperationException("FFmpeg failed: " + errors.Trim()); }
        }
        finally
        {
            if (!process.HasExited) { process.Kill(); }
        }
    }

    /// <summary>
    /// Keys posted to the DOSBox window itself, so it needs no keyboard focus and the user can go on working. The window is
    /// told it is active first: SDL drops keys otherwise.
    /// </summary>
    [SupportedOSPlatform("windows")]
    private static class Window
    {
        private const uint Activate = 0x0006, SetFocus = 0x0007, KeyDown = 0x0100, KeyUp = 0x0101, SysKeyDown = 0x0104, SysKeyUp = 0x0105;
        private const int Control = 0x11, Alt = 0x12, F5 = 0x74;

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] private static extern short VkKeyScan(char character);

        private static IntPtr Wake(Process process)
        {
            process.Refresh();
            var window = process.MainWindowHandle;
            if (window == IntPtr.Zero) { throw new InvalidOperationException("The DOSBox window was not found."); }
            PostMessage(window, Activate, 1, 0);
            PostMessage(window, SetFocus, 0, 0);
            return window;
        }

        private static async Task Send(IntPtr window, int key, bool up, bool system, CancellationToken cancel)
        {
            long bits = 1 | ((long)MapVirtualKey((uint)key, 0) << 16);
            if (system) { bits |= 1L << 29; }
            if (up) { bits |= 0xC0000000L; }
            PostMessage(window, up ? system ? SysKeyUp : KeyUp : system ? SysKeyDown : KeyDown, key, (IntPtr)bits);
            await Task.Delay(80, cancel);
        }

        public static async Task Type(Process process, char character, CancellationToken cancel)
        {
            var window = Wake(process);
            var key = VkKeyScan(character) & 0xFF;
            await Send(window, key, false, false, cancel);
            await Send(window, key, true, false, cancel);
            await Task.Delay(200, cancel);
        }

        /// <summary>Ctrl+Alt+F5: DOSBox's own start and stop of a video capture.</summary>
        public static async Task ToggleCapture(Process process, CancellationToken cancel)
        {
            var window = Wake(process);
            await Send(window, Control, false, false, cancel);
            await Send(window, Alt, false, true, cancel);
            await Send(window, F5, false, true, cancel);
            await Send(window, F5, true, true, cancel);
            await Send(window, Alt, true, false, cancel);
            await Send(window, Control, true, false, cancel);
        }
    }
}
