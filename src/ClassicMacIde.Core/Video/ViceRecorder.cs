using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Video;

/// <summary>What to record in VICE and how.</summary>
public sealed record ViceRecordingRequest
{
    public required string ProgramPath { get; init; }
    public required string OutputPath { get; init; }
    public required double Seconds { get; init; }

    /// <summary>How often the player's interrupt runs; one video frame is taken at each.</summary>
    public required double FrameRate { get; init; }

    /// <summary>The C128 in native mode (x128); its 80 column screen is the VDC's.</summary>
    public bool C128 { get; init; }

    public bool Vdc { get; init; }

    /// <summary>Further VICE options, such as <c>-sidextra</c> for the 8 SID arrangement.</summary>
    public IReadOnlyList<string> Options { get; init; } = [];

    public int Height { get; init; } = 1080;
    public double FadeSeconds { get; init; } = 2;
}

/// <summary>
/// Records a program running in VICE without capturing the screen. VICE cannot start a video from the command line, so the
/// program is run twice, identically: once undisturbed with the WAV writer as its sound output (nothing is heard), and once
/// stopped at every player interrupt through the binary monitor, which hands over the picture. Stopping the machine
/// damages the recorded sound, which is why the two cannot be one run.
/// </summary>
public static class ViceRecorder
{
    private const int SampleRate = 48000;
    private const int Channels = 2;

    public static async Task<double> RecordAsync(string vice, string ffmpeg, ViceRecordingRequest request,
        IProgress<string>? progress = null, CancellationToken cancel = default)
    {
        var output = Path.GetFullPath(request.OutputPath);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var work = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "cms-vice-" + Guid.NewGuid().ToString("N")));
        try
        {
            var sound = Path.Combine(work.FullName, "sound.wav");
            progress?.Report("Recording the sound (real time)...");
            await RecordSoundAsync(vice, request, sound, cancel);
            var onset = OnsetSeconds(sound);
            progress?.Report("Recording the picture...");
            await RecordPictureAsync(vice, ffmpeg, request, sound, onset, output, cancel);
            return await VideoSound.Require(ffmpeg, output, cancel);
        }
        finally
        {
            try { work.Delete(recursive: true); }
            catch (IOException) { }
        }
    }

    public static IReadOnlyList<string> Arguments(ViceRecordingRequest request, int monitorPort) =>
    [
        "-default", "-binarymonitor", "-binarymonitoraddress", "ip4://127.0.0.1:" + monitorPort.ToString(CultureInfo.InvariantCulture),
        "+autostart-delay-random", .. request.Options,
    ];

    private static Process Start(string vice, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(vice)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(vice))!,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        // No window: nothing on the desktop can cover, focus or close the machine while it records.
        start.Environment["SDL_VIDEODRIVER"] = "dummy";
        var process = Process.Start(start) ?? throw new InvalidOperationException("VICE did not start.");
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    private static void Stop(Process process)
    {
        if (!process.HasExited) process.Kill();
        process.WaitForExit();
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>The WAV writer records from the moment the autostart warp ends, at the machine's own speed.</summary>
    private static async Task RecordSoundAsync(string vice, ViceRecordingRequest request, string wav, CancellationToken cancel)
    {
        var port = FreePort();
        var process = Start(vice,
        [
            .. Arguments(request, port), "-sounddev", "wav", "-soundarg", wav,
            "-soundrate", SampleRate.ToString(CultureInfo.InvariantCulture), "-soundoutput", "2",
            "-autostart", Path.GetFullPath(request.ProgramPath),
        ]);
        try
        {
            var wanted = (long)((request.Seconds + 4) * SampleRate * Channels * 2);
            var limit = Stopwatch.StartNew();
            while (!File.Exists(wav) || new FileInfo(wav).Length < wanted)
            {
                if (process.HasExited) throw new InvalidOperationException("VICE stopped while recording the sound.");
                if (limit.Elapsed.TotalSeconds > request.Seconds * 3 + 120) throw new InvalidOperationException("VICE wrote too little sound.");
                await Task.Delay(500, cancel);
            }

            // Quitting through the monitor closes the file, which writes its length into the header.
            using var monitor = await ViceMonitor.ConnectAsync(port, cancel);
            await monitor.QuitAsync(cancel);
            await process.WaitForExitAsync(cancel);
        }
        finally
        {
            Stop(process);
            process.Dispose();
        }
    }

    /// <summary>Where the sound leaves its resting level: the song's first note.</summary>
    public static double OnsetSeconds(string wav)
    {
        using var reader = new BinaryReader(File.OpenRead(wav));
        reader.BaseStream.Position = 44;
        var channels = Channels;
        short? rest = null;
        for (long frame = 0; reader.BaseStream.Position + channels * 2 <= reader.BaseStream.Length; frame++)
        {
            var sample = reader.ReadInt16();
            reader.BaseStream.Position += (channels - 1) * 2;
            rest ??= sample;
            if (Math.Abs(sample - rest.Value) > 300) return Math.Max(0, frame / (double)SampleRate - 0.02);
        }

        throw new InvalidOperationException("The program made no sound.");
    }

    private static async Task RecordPictureAsync(string vice, string ffmpeg, ViceRecordingRequest request, string sound,
        double onset, string output, CancellationToken cancel)
    {
        var port = FreePort();
        // The cc65 programs are entered at the SYS of their BASIC line; the KERNAL's interrupt handler is entered once a tick.
        var entry = (ushort)(request.C128 ? 0x1C0D : 0x080D);
        var interrupt = (ushort)(request.C128 ? 0xFF17 : 0xFF48);
        var process = Start(vice, [.. Arguments(request, port), "-sounddev", "dummy", "-autostart", Path.GetFullPath(request.ProgramPath)]);
        Process? encoder = null;
        try
        {
            using var monitor = await ViceMonitor.ConnectAsync(port, cancel);
            await monitor.RunUntilAsync(entry, ViceMonitor.Execute, cancel);
            // The player's first write to the SID's volume register is the start of the song.
            await monitor.RunUntilAsync(0xD418, ViceMonitor.Store, cancel);
            var palette = await monitor.PaletteAsync(!request.Vdc, cancel);
            await monitor.SetCheckpointAsync(interrupt, ViceMonitor.Execute, temporary: false, cancel);

            var frames = (int)Math.Ceiling(request.Seconds * request.FrameRate);
            byte[]? rgb = null;
            for (var index = 0; index < frames; index++)
            {
                await monitor.ResumeAsync(cancel);
                var picture = await monitor.DisplayAsync(!request.Vdc, cancel);
                var (left, top, width, height) = picture.Crop();
                rgb ??= new byte[width * height * 3];
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var colour = palette[picture.Pixels[(top + y) * picture.Width + left + x]];
                        var at = (y * width + x) * 3;
                        rgb[at] = colour.R;
                        rgb[at + 1] = colour.G;
                        rgb[at + 2] = colour.B;
                    }
                }

                encoder ??= StartEncoder(ffmpeg, request, width, height, sound, onset, output);
                await encoder.StandardInput.BaseStream.WriteAsync(rgb, cancel);
            }

            await monitor.QuitAsync(cancel);
            encoder!.StandardInput.Close();
            await encoder.WaitForExitAsync(cancel);
            if (encoder.ExitCode != 0) throw new InvalidOperationException("FFmpeg failed to write " + output);
        }
        finally
        {
            Stop(process);
            process.Dispose();
            if (encoder is not null)
            {
                if (!encoder.HasExited) encoder.Kill();
                encoder.Dispose();
            }
        }
    }

    public static IReadOnlyList<string> FfmpegArguments(ViceRecordingRequest request, int width, int height, string sound,
        double onset, string output)
    {
        static string Number(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
        var outHeight = request.Height;
        var outWidth = outHeight * 4 / 3;
        var fade = Math.Min(request.FadeSeconds, request.Seconds / 2);
        var out_ = Number(request.Seconds - fade);
        return
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", $"{width}x{height}", "-r", Number(request.FrameRate), "-i", "pipe:0",
            "-ss", Number(onset), "-i", sound,
            "-vf", $"fps=60,scale=iw*3:ih*3:flags=neighbor,scale={outWidth}:{outHeight}:flags=bicubic,setsar=1,format=yuv420p,fade=t=out:st={out_}:d={Number(fade)}",
            "-af", $"afade=t=out:st={out_}:d={Number(fade)}",
            "-t", Number(request.Seconds),
            "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-c:a", "aac", "-b:a", "320k", "-movflags", "+faststart", output,
        ];
    }

    private static Process StartEncoder(string ffmpeg, ViceRecordingRequest request, int width, int height, string sound,
        double onset, string output)
    {
        var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
        foreach (var argument in FfmpegArguments(request, width, height, sound, onset, output)) start.ArgumentList.Add(argument);
        return Process.Start(start) ?? throw new InvalidOperationException("FFmpeg did not start.");
    }
}

/// <summary>One picture from VICE: palette indexes, and where the screen lies inside the whole drawn area.</summary>
public sealed record ViceDisplay(int Width, int Height, int InnerX, int InnerY, int InnerWidth, int InnerHeight, byte[] Pixels)
{
    /// <summary>The screen with a border around it, as a television shows it.</summary>
    public (int Left, int Top, int Width, int Height) Crop()
    {
        var x = Math.Min(Math.Min(InnerX, InnerWidth / 10), Width - InnerX - InnerWidth);
        var y = Math.Min(Math.Min(InnerY, InnerHeight * 9 / 50), Height - InnerY - InnerHeight);
        x = Math.Max(0, x);
        y = Math.Max(0, y);
        return (InnerX - x, InnerY - y, (InnerWidth + 2 * x) & ~1, (InnerHeight + 2 * y) & ~1);
    }
}

/// <summary>The part of VICE's binary monitor protocol (version 2) the recorder needs.</summary>
public sealed class ViceMonitor : IDisposable
{
    public const byte Store = 2;
    public const byte Execute = 4;

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private uint _request;
    private int _hits;
    private bool _hit;

    private ViceMonitor(TcpClient client)
    {
        _client = client;
        _stream = client.GetStream();
    }

    public static async Task<ViceMonitor> ConnectAsync(int port, CancellationToken cancel)
    {
        for (var attempt = 0; ; attempt++)
        {
            var client = new TcpClient { NoDelay = true };
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, cancel);
                return new ViceMonitor(client);
            }
            catch (SocketException) when (attempt < 100)
            {
                client.Dispose();
                await Task.Delay(100, cancel);
            }
        }
    }

    public static byte[] Request(uint id, byte command, ReadOnlySpan<byte> body)
    {
        var message = new byte[11 + body.Length];
        message[0] = 2;
        message[1] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(2), (uint)body.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(6), id);
        message[10] = command;
        body.CopyTo(message.AsSpan(11));
        return message;
    }

    private async Task<(byte Type, byte Error, uint Id, byte[] Body)> ReadAsync(CancellationToken cancel)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var header = new byte[12];
        await _stream.ReadExactlyAsync(header, timeout.Token);
        var body = new byte[BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(2))];
        await _stream.ReadExactlyAsync(body, timeout.Token);
        // A checkpoint that was hit is announced and then the machine stops. The monitor also reports "stopped" when a
        // command interrupts a running machine, which must not be taken for a hit.
        if (header[6] == 0x11 && body.Length > 4 && body[4] != 0 && BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) == uint.MaxValue) _hit = true;
        if (header[6] == 0x62 && _hit) { _hit = false; _hits++; }
        return (header[6], header[7], BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)), body);
    }

    private async Task<byte[]> SendAsync(byte command, byte[] body, CancellationToken cancel)
    {
        var id = ++_request;
        await _stream.WriteAsync(Request(id, command, body), cancel);
        while (true)
        {
            var response = await ReadAsync(cancel);
            if (response.Id != id) continue;
            return response.Error == 0 ? response.Body : throw new InvalidOperationException($"VICE monitor error {response.Error} for command {command}.");
        }
    }

    public Task SetCheckpointAsync(ushort address, byte operation, bool temporary, CancellationToken cancel)
    {
        var body = new byte[9];
        BinaryPrimitives.WriteUInt16LittleEndian(body, address);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(2), address);
        body[4] = 1; // stop
        body[5] = 1; // enabled
        body[6] = operation;
        body[7] = temporary ? (byte)1 : (byte)0;
        return SendAsync(0x12, body, cancel);
    }

    /// <summary>Lets the machine run until the next checkpoint stops it.</summary>
    public async Task ResumeAsync(CancellationToken cancel)
    {
        var hits = _hits;
        await SendAsync(0xAA, [], cancel);
        while (_hits == hits) await ReadAsync(cancel);
    }

    public async Task RunUntilAsync(ushort address, byte operation, CancellationToken cancel)
    {
        await SetCheckpointAsync(address, operation, temporary: true, cancel);
        await ResumeAsync(cancel);
    }

    public async Task<(byte R, byte G, byte B)[]> PaletteAsync(bool vic, CancellationToken cancel)
    {
        var body = await SendAsync(0x91, [vic ? (byte)1 : (byte)0], cancel);
        var colours = new (byte, byte, byte)[256];
        var at = 2;
        for (var index = 0; index < BinaryPrimitives.ReadUInt16LittleEndian(body); index++)
        {
            colours[index] = (body[at + 1], body[at + 2], body[at + 3]);
            at += 1 + body[at];
        }

        return colours;
    }

    public async Task<ViceDisplay> DisplayAsync(bool vic, CancellationToken cancel) =>
        Display(await SendAsync(0x84, [vic ? (byte)1 : (byte)0, 0], cancel));

    public static ViceDisplay Display(byte[] body)
    {
        var fields = (int)BinaryPrimitives.ReadUInt32LittleEndian(body);
        int Word(int at) => BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(at));
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(4 + fields));
        return new ViceDisplay(Word(4), Word(6), Word(8), Word(10), Word(12), Word(14), body.AsSpan(8 + fields, length).ToArray());
    }

    public Task QuitAsync(CancellationToken cancel) => SendAsync(0xBB, [], cancel);

    public void Dispose() => _client.Dispose();
}
