using System.Runtime.InteropServices;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>
/// The Sound tab's single audio player: plays 16-bit mono PCM through a chosen Windows waveOut device, can start at an offset
/// (for pause/resume and rewind) and reports the playback position from the device.
/// </summary>
internal sealed class WaveOutPlayer : IDisposable
{
    private const uint WaveMapper = 0xFFFFFFFF;
    private const int WhdrDone = 1;
    private const uint TimeSamples = 2;

    private IntPtr _handle;
    private IntPtr _header;
    private IntPtr _data;
    private int _rate;
    private int _totalSamples;
    private int _startSample;
    private DateTime _startedAt;

    /// <summary>True while a buffer is queued on the device and not yet finished.</summary>
    public bool IsPlaying => _handle != IntPtr.Zero && !IsDone;

    /// <summary>True when the queued buffer has been played to its end.</summary>
    public bool IsDone => _handle != IntPtr.Zero && (Marshal.ReadInt32(_header, HeaderFlagsOffset) & WhdrDone) != 0;

    private static int HeaderFlagsOffset => IntPtr.Size == 8 ? 24 : 16;

    /// <summary>The audio outputs of this machine (the default mapper is added by the caller).</summary>
    public static IReadOnlyList<AudioOutputDevice> EnumerateDevices()
    {
        var list = new List<AudioOutputDevice>();
        try
        {
            var count = waveOutGetNumDevs();
            for (uint i = 0; i < count; i++)
            {
                var caps = new WaveOutCaps();
                if (waveOutGetDevCapsW((UIntPtr)i, ref caps, (uint)Marshal.SizeOf<WaveOutCaps>()) == 0)
                {
                    list.Add(new AudioOutputDevice((int)i, caps.Name));
                }
            }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            // no waveOut (non-Windows or stripped system): only the default is offered
        }

        return list;
    }

    /// <summary>Plays <paramref name="pcm"/> from <paramref name="startSeconds"/> on the device; returns an error text or null.</summary>
    public string? Play(short[] pcm, int rate, int deviceIndex, double startSeconds)
    {
        Stop();
        _rate = rate;
        _totalSamples = pcm.Length;
        _startSample = Math.Clamp((int)(startSeconds * rate), 0, Math.Max(0, pcm.Length - 1));
        var count = pcm.Length - _startSample;
        if (count <= 0) { return null; }

        var format = new WaveFormatEx { FormatTag = 1, Channels = 1, SamplesPerSec = (uint)rate, BitsPerSample = 16, BlockAlign = 2, AvgBytesPerSec = (uint)rate * 2 };
        var device = deviceIndex < 0 ? WaveMapper : (uint)deviceIndex;
        if (waveOutOpen(out _handle, device, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
        {
            _handle = IntPtr.Zero;
            return "The audio output device could not be opened.";
        }

        _data = Marshal.AllocHGlobal(count * 2);
        Marshal.Copy(pcm, _startSample, _data, count);
        var header = new WaveHdr { Data = _data, BufferLength = (uint)(count * 2) };
        _header = Marshal.AllocHGlobal(Marshal.SizeOf<WaveHdr>());
        Marshal.StructureToPtr(header, _header, false);
        var size = (uint)Marshal.SizeOf<WaveHdr>();
        if (waveOutPrepareHeader(_handle, _header, size) != 0 || waveOutWrite(_handle, _header, size) != 0)
        {
            Release();
            return "The audio output device refused the preview.";
        }

        _startedAt = DateTime.UtcNow;
        return null;
    }

    /// <summary>Seconds played so far in the whole song (offset + device position).</summary>
    public double Position
    {
        get
        {
            if (_handle == IntPtr.Zero) { return _startSample / (double)Math.Max(1, _rate); }
            var time = new MmTime { Type = TimeSamples };
            double played;
            if (waveOutGetPosition(_handle, ref time, (uint)Marshal.SizeOf<MmTime>()) == 0 && time.Type == TimeSamples)
            {
                played = time.Value / (double)_rate;
            }
            else
            {
                played = (DateTime.UtcNow - _startedAt).TotalSeconds;
            }

            return Math.Min(_totalSamples / (double)Math.Max(1, _rate), _startSample / (double)_rate + played);
        }
    }

    /// <summary>Stops playback and keeps the last position in <see cref="Position"/>.</summary>
    public void Stop()
    {
        if (_handle == IntPtr.Zero) { return; }
        var position = Position;
        _startSample = (int)(position * _rate);
        Release();
    }

    private void Release()
    {
        if (_handle != IntPtr.Zero)
        {
            waveOutReset(_handle);
            if (_header != IntPtr.Zero) { waveOutUnprepareHeader(_handle, _header, (uint)Marshal.SizeOf<WaveHdr>()); }
            waveOutClose(_handle);
            _handle = IntPtr.Zero;
        }

        if (_header != IntPtr.Zero) { Marshal.FreeHGlobal(_header); _header = IntPtr.Zero; }
        if (_data != IntPtr.Zero) { Marshal.FreeHGlobal(_data); _data = IntPtr.Zero; }
    }

    public void Dispose() => Release();

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        public ushort FormatTag;
        public ushort Channels;
        public uint SamplesPerSec;
        public uint AvgBytesPerSec;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr Data;
        public uint BufferLength;
        public uint BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct MmTime
    {
        public uint Type;
        public uint Value;
        public uint Pad;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WaveOutCaps
    {
        public ushort Mid;
        public ushort Pid;
        public uint DriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        public uint Formats;
        public ushort Channels;
        public ushort Reserved;
        public uint Support;
    }

    [DllImport("winmm.dll")]
    private static extern uint waveOutGetNumDevs();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern uint waveOutGetDevCapsW(UIntPtr device, ref WaveOutCaps caps, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutOpen(out IntPtr handle, uint device, ref WaveFormatEx format, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll")]
    private static extern uint waveOutPrepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutUnprepareHeader(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutWrite(IntPtr handle, IntPtr header, uint size);

    [DllImport("winmm.dll")]
    private static extern uint waveOutReset(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern uint waveOutClose(IntPtr handle);

    [DllImport("winmm.dll")]
    private static extern uint waveOutGetPosition(IntPtr handle, ref MmTime time, uint size);
}
