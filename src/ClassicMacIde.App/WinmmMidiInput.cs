using System.Diagnostics;
using System.Runtime.InteropServices;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.App;

/// <summary>MIDI input through the Windows multimedia API (winmm midiIn*); no extra packages. Messages arrive on a system thread.</summary>
internal sealed class WinmmMidiInput : IMidiInput
{
    private const int CallbackFunction = 0x00030000;
    private const int MimData = 0x3C3;
    private const int MimMoreData = 0x3CC;

    private delegate void MidiInProc(IntPtr handle, int message, IntPtr instance, IntPtr param1, IntPtr param2);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MidiInCaps
    {
        public ushort Mid;
        public ushort Pid;
        public uint DriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        public uint Support;
    }

    [DllImport("winmm.dll")] private static extern int midiInGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] private static extern int midiInGetDevCaps(IntPtr deviceId, ref MidiInCaps caps, int size);
    [DllImport("winmm.dll")] private static extern int midiInOpen(out IntPtr handle, int deviceId, MidiInProc callback, IntPtr instance, int flags);
    [DllImport("winmm.dll")] private static extern int midiInStart(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInStop(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInReset(IntPtr handle);
    [DllImport("winmm.dll")] private static extern int midiInClose(IntPtr handle);

    private readonly MidiInProc _callback;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private IntPtr _handle;

    public WinmmMidiInput() => _callback = OnMessage;

    public bool IsOpen => _handle != IntPtr.Zero;
    public string? OpenDeviceName { get; private set; }
    public event Action<MidiMessage>? MessageReceived;

    /// <summary>Milliseconds on the clock that stamps the messages; the recorder uses the same clock.</summary>
    public double NowMs => _clock.Elapsed.TotalMilliseconds;

    public IReadOnlyList<MidiDeviceInfo> GetDevices()
    {
        var list = new List<MidiDeviceInfo>();
        try
        {
            var count = midiInGetNumDevs();
            for (var i = 0; i < count; i++)
            {
                var caps = new MidiInCaps();
                if (midiInGetDevCaps((IntPtr)i, ref caps, Marshal.SizeOf<MidiInCaps>()) == 0)
                {
                    list.Add(new MidiDeviceInfo(i, caps.Name));
                }
            }
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            // no multimedia API: no devices
        }

        return list;
    }

    public bool Open(int deviceIndex, out string? error)
    {
        Close();
        var name = GetDevices().FirstOrDefault(d => d.Index == deviceIndex)?.Name;
        if (name is null)
        {
            error = "The MIDI device is not connected.";
            return false;
        }

        var result = midiInOpen(out var handle, deviceIndex, _callback, IntPtr.Zero, CallbackFunction);
        if (result != 0)
        {
            error = result == 4 ? "The MIDI device is in use by another program." : $"The MIDI device could not be opened (error {result}).";
            return false;
        }

        _handle = handle;
        midiInStart(_handle);
        OpenDeviceName = name;
        error = null;
        return true;
    }

    public void Close()
    {
        if (_handle != IntPtr.Zero)
        {
            midiInStop(_handle);
            midiInReset(_handle);
            midiInClose(_handle);
            _handle = IntPtr.Zero;
        }

        OpenDeviceName = null;
    }

    private void OnMessage(IntPtr handle, int message, IntPtr instance, IntPtr param1, IntPtr param2)
    {
        if (message is MimData or MimMoreData)
        {
            MessageReceived?.Invoke(MidiMessage.FromPacked(NowMs, (int)(param1.ToInt64() & 0xFFFFFF)));
        }
    }

    public void Dispose() => Close();
}
