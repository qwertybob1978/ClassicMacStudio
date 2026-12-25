using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace ClassicMacIde.Core.Video;

/// <summary>What to record with a libretro core.</summary>
public sealed record LibretroRecordingRequest
{
    /// <summary>The core's library, such as <c>puae_libretro.dll</c>.</summary>
    public required string CorePath { get; init; }

    /// <summary>The disk or cartridge image the machine starts.</summary>
    public required string ContentPath { get; init; }

    /// <summary>The folder with the machine's firmware (for the Amiga the user's own Kickstart ROMs).</summary>
    public required string SystemDirectory { get; init; }

    public required string OutputPath { get; init; }
    public required double Seconds { get; init; }

    /// <summary>The core's options, by their libretro keys.</summary>
    public IReadOnlyDictionary<string, string> Options { get; init; } = new Dictionary<string, string>();

    public int Height { get; init; } = 1080;
    public double FadeSeconds { get; init; } = 2;
}

/// <summary>
/// Records a machine run by a libretro core. The recorder is the core's whole front end: it takes each picture and every
/// sound sample straight from the emulator, so there is no window, nothing is played aloud and nothing is dropped. The video
/// starts at the first sound. A core keeps global state, so one process records one video at a time.
/// </summary>
public sealed class LibretroRecorder
{
    private readonly LibretroRecordingRequest _request;
    private readonly Dictionary<string, IntPtr> _strings = [];
    private uint _pixelFormat;
    private byte[]? _frame;
    private int _width;
    private int _height;
    private readonly MemoryStream _audio = new();
    private byte[] _samples = [];
    private bool _recording;

    private LibretroRecorder(LibretroRecordingRequest request) => _request = request;

    public static async Task<double> RecordAsync(string ffmpeg, LibretroRecordingRequest request,
        IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        var output = Path.GetFullPath(request.OutputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cms-retro-" + Guid.NewGuid().ToString("N")));
        try
        {
            var picture = Path.Combine(work.FullName, "picture.mp4");
            var sound = Path.Combine(work.FullName, "sound.wav");
            progress?.Report("Recording...");
            await Task.Run(() => new LibretroRecorder(request).Run(ffmpeg, picture, sound, work.FullName, cancel), cancel);
            await FfmpegAsync(ffmpeg, MuxArguments(request, picture, sound, output), cancel);
            return await VideoSound.Require(ffmpeg, output, cancel);
        }
        finally
        {
            try { work.Delete(recursive: true); }
            catch (IOException) { }
        }
    }

    private static string Number(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    private static double FadeOf(LibretroRecordingRequest request) => Math.Min(request.FadeSeconds, request.Seconds / 2);

    public static IReadOnlyList<string> PictureArguments(LibretroRecordingRequest request, string pixelFormat, int width, int height,
        double fps, string output)
    {
        var fade = FadeOf(request);
        return
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "rawvideo", "-pix_fmt", pixelFormat, "-s", $"{width}x{height}", "-r", Number(fps), "-i", "pipe:0",
            "-vf", $"fps=60,scale=iw*2:ih*2:flags=neighbor,scale={request.Height * 4 / 3}:{request.Height}:flags=bicubic,setsar=1,format=yuv420p," +
                   $"fade=t=out:st={Number(request.Seconds - fade)}:d={Number(fade)}",
            "-t", Number(request.Seconds), "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", output,
        ];
    }

    public static IReadOnlyList<string> MuxArguments(LibretroRecordingRequest request, string picture, string sound, string output)
    {
        var fade = FadeOf(request);
        return
        [
            "-hide_banner", "-loglevel", "error", "-y", "-i", picture, "-i", sound, "-map", "0:v:0", "-map", "1:a:0",
            "-af", $"afade=t=out:st={Number(request.Seconds - fade)}:d={Number(fade)}", "-t", Number(request.Seconds),
            "-c:v", "copy", "-c:a", "aac", "-b:a", "320k", "-movflags", "+faststart", output,
        ];
    }

    private static Process StartFfmpeg(string ffmpeg, IEnumerable<string> arguments, bool input)
    {
        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = input };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return Process.Start(start) ?? throw new InvalidOperationException("FFmpeg did not start.");
    }

    private static async Task FfmpegAsync(string ffmpeg, IEnumerable<string> arguments, CancellationToken cancel)
    {
        using var process = StartFfmpeg(ffmpeg, arguments, input: false);
        await process.WaitForExitAsync(cancel);
        if (process.ExitCode != 0) throw new InvalidOperationException("FFmpeg failed.");
    }

    private void Run(string ffmpeg, string picture, string sound, string saves, CancellationToken cancel)
    {
        var library = NativeLibrary.Load(Path.GetFullPath(_request.CorePath));
        T Function<T>(string name) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

        _strings["system"] = Marshal.StringToHGlobalAnsi(Path.GetFullPath(_request.SystemDirectory));
        _strings["save"] = Marshal.StringToHGlobalAnsi(saves);
        foreach (var (key, value) in _request.Options) _strings["=" + key] = Marshal.StringToHGlobalAnsi(value);

        // The delegates must outlive the core, which only holds their addresses.
        EnvironmentCallback environment = Environment;
        VideoCallback video = Video;
        AudioSampleCallback sample = (left, right) => { Span<short> pair = [left, right]; _audio.Write(MemoryMarshal.AsBytes(pair)); };
        AudioBatchCallback batch = Audio;
        InputPollCallback poll = () => { };
        InputStateCallback state = (_, _, _, _) => 0;

        Function<SetCallback>("retro_set_environment")(Marshal.GetFunctionPointerForDelegate(environment));
        Function<SetCallback>("retro_set_video_refresh")(Marshal.GetFunctionPointerForDelegate(video));
        Function<SetCallback>("retro_set_audio_sample")(Marshal.GetFunctionPointerForDelegate(sample));
        Function<SetCallback>("retro_set_audio_sample_batch")(Marshal.GetFunctionPointerForDelegate(batch));
        Function<SetCallback>("retro_set_input_poll")(Marshal.GetFunctionPointerForDelegate(poll));
        Function<SetCallback>("retro_set_input_state")(Marshal.GetFunctionPointerForDelegate(state));
        Trace("init");
        Function<Action0>("retro_init")();
        Trace("load");

        var path = Marshal.StringToHGlobalAnsi(Path.GetFullPath(_request.ContentPath));
        var game = new GameInfo { Path = path };
        if (!Function<LoadGameFunction>("retro_load_game")(ref game)) throw new InvalidOperationException("The core did not load " + _request.ContentPath);
        Function<AvInfoFunction>("retro_get_system_av_info")(out var av);

        var run = Function<Action0>("retro_run");
        Trace("run " + av.Fps + " " + av.SampleRate);
        Process? encoder = null;
        var first = true;
        short rest = 0;
        var playing = false;
        var written = 0;
        var wanted = (int)Math.Ceiling(_request.Seconds * av.Fps);
        var limit = (int)(av.Fps * (int.TryParse(System.Environment.GetEnvironmentVariable("CMS_RETRO_LIMIT"), out var seconds) ? seconds : 240));
        try
        {
            for (var index = 0; written < wanted; index++)
            {
                cancel.ThrowIfCancellationRequested();
                var before = _audio.Length;
                run();
                if (!playing)
                {
                    var added = MemoryMarshal.Cast<byte, short>(_audio.GetBuffer().AsSpan((int)before, (int)(_audio.Length - before)));
                    for (var i = 0; i + 1 < added.Length && !playing; i += 2)
                    {
                        if (first) { rest = added[i]; first = false; }
                        playing = Math.Abs(added[i] - rest) > 300 || Math.Abs(added[i + 1] - rest) > 300;
                    }

                    if (!playing)
                    {
                        if (index > limit && _frame is not null && System.Environment.GetEnvironmentVariable("CMS_RETRO_TRACE") == "1")
                        {
                            File.WriteAllBytes(Path.ChangeExtension(_request.OutputPath, $".{_width}x{_height}.raw"), _frame);
                        }

                        if (index > limit) throw new InvalidOperationException("The machine made no sound in four minutes.");
                        _audio.SetLength(0);
                        continue;
                    }
                }

                if (_frame is null) continue;
                _recording = true;
                encoder ??= StartFfmpeg(ffmpeg, PictureArguments(_request, _pixelFormat == 1 ? "bgr0" : "rgb565le", _width, _height, av.Fps, picture), input: true);
                encoder.StandardInput.BaseStream.Write(_frame);
                written++;
            }

            encoder!.StandardInput.Close();
            encoder.WaitForExit();
            if (encoder.ExitCode != 0) throw new InvalidOperationException("FFmpeg failed to write the picture.");
            WriteWav(sound, (int)Math.Round(av.SampleRate));
        }
        finally
        {
            if (encoder is not null)
            {
                if (!encoder.HasExited) encoder.Kill();
                encoder.Dispose();
            }

            Function<Action0>("retro_unload_game")();
            Function<Action0>("retro_deinit")();
            Marshal.FreeHGlobal(path);
            GC.KeepAlive(environment);
            GC.KeepAlive(video);
            GC.KeepAlive(sample);
            GC.KeepAlive(batch);
            GC.KeepAlive(poll);
            GC.KeepAlive(state);
        }
    }

    private static void Trace(string step)
    {
        if (System.Environment.GetEnvironmentVariable("CMS_RETRO_TRACE") == "1") Console.Error.WriteLine(step);
    }

    private void WriteWav(string path, int rate)
    {
        using var writer = new BinaryWriter(File.Create(path));
        var length = (int)_audio.Length;
        writer.Write("RIFF"u8);
        writer.Write(36 + length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(rate);
        writer.Write(rate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(length);
        writer.Write(_audio.GetBuffer(), 0, length);
    }

    /// <summary>Takes a core's messages. It is printf-like; on x64 the unread arguments are the caller's to clean up.</summary>
    private static readonly LogCallback Log = (level, format) =>
    {
        if (level >= 1) Trace("core: " + Marshal.PtrToStringAnsi(format)?.TrimEnd());
    };

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void LogCallback(int level, IntPtr format);

    private bool Environment(uint command, IntPtr data)
    {
        if (System.Environment.GetEnvironmentVariable("CMS_RETRO_TRACE") == "1") Console.Error.WriteLine("env " + command);
        switch (command & 0xFFFF)
        {
            case 3: // can the front end repeat the last picture
                Marshal.WriteByte(data, 1);
                return true;
            case 9:
                Marshal.WriteIntPtr(data, _strings["system"]);
                return true;
            case 31:
                Marshal.WriteIntPtr(data, _strings["save"]);
                return true;
            case 27:
                // Some cores call the log function whether or not they were given one.
                Marshal.WriteIntPtr(data, Marshal.GetFunctionPointerForDelegate(Log));
                return true;
            case 10:
                _pixelFormat = (uint)Marshal.ReadInt32(data);
                return _pixelFormat is 1 or 2;
            case 15:
                var key = Marshal.PtrToStringAnsi(Marshal.ReadIntPtr(data));
                if (key is null || !_strings.TryGetValue("=" + key, out var value)) return false;
                Marshal.WriteIntPtr(data, IntPtr.Size, value);
                return true;
            case 17: // have the options changed
                Marshal.WriteByte(data, 0);
                return true;
            case 32: // new timing
            case 37: // new geometry
                return true;
            default:
                return false;
        }
    }

    private void Video(IntPtr data, uint width, uint height, nuint pitch)
    {
        if (data == IntPtr.Zero) return; // the picture did not change
        var row = (int)width * (_pixelFormat == 1 ? 4 : 2);
        if (_frame is null || _width != (int)width || _height != (int)height)
        {
            // The boot screens may differ in size from the program's; once recording, the size is fixed.
            if (_recording) return;
            (_width, _height) = ((int)width, (int)height);
            _frame = new byte[row * _height];
        }

        for (var y = 0; y < _height; y++) Marshal.Copy(data + y * (int)pitch, _frame, y * row, row);
    }

    private nuint Audio(IntPtr data, nuint frames)
    {
        var length = (int)frames * 4;
        if (_samples.Length < length) _samples = new byte[length];
        Marshal.Copy(data, _samples, 0, length);
        _audio.Write(_samples, 0, length);
        return frames;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GameInfo
    {
        public IntPtr Path;
        public IntPtr Data;
        public nuint Size;
        public IntPtr Meta;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AvInfo
    {
        public uint BaseWidth, BaseHeight, MaxWidth, MaxHeight;
        public float AspectRatio;
        public double Fps, SampleRate;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool EnvironmentCallback(uint command, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void VideoCallback(IntPtr data, uint width, uint height, nuint pitch);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void AudioSampleCallback(short left, short right);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint AudioBatchCallback(IntPtr data, nuint frames);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void InputPollCallback();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate short InputStateCallback(uint port, uint device, uint index, uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetCallback(IntPtr callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void Action0();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private delegate bool LoadGameFunction(ref GameInfo game);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void AvInfoFunction(out AvInfo info);
}
