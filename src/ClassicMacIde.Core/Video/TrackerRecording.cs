using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Video;

/// <summary>
/// How Run &gt; Record Video records a sound project on the machines without DOSBox: the C64, C64 Ultimate and C128 trackers
/// in VICE, the Amiga tracker in the PUAE libretro core.
/// </summary>
public static class TrackerRecording
{
    /// <summary>Whether this machine's tracker is recorded in VICE.</summary>
    public static bool UsesVice(string platformId) => PlatformFamily.Base(platformId) is "c64" or "c128";

    /// <summary>The VICE program for the profile: <c>x128.exe</c> for the native C128, else <c>x64sc.exe</c>.</summary>
    public static string ViceProgram(string profileId) => IsC128(profileId) ? "x128.exe" : "x64sc.exe";

    private static bool IsC128(string profileId) => profileId.StartsWith("c128", StringComparison.Ordinal);

    /// <summary>The VICE recording of the built tracker <paramref name="programPath"/> playing <paramref name="song"/>.</summary>
    public static ViceRecordingRequest Vice(string platformId, string profileId, SoundProject song, string programPath,
        string outputPath, double seconds, int height = 1080)
    {
        var c128 = IsC128(profileId);
        var ultimate = platformId == PlatformFamily.UltimateId;
        var sids = ultimate ? SidLayout.Addresses(8) : [0xD400];
        var options = new List<string>();
        if (sids.Count > 1)
        {
            options.AddRange(["-sidextra", (sids.Count - 1).ToString()]);
            for (var i = 1; i < sids.Count; i++) options.AddRange([$"-sid{i + 1}address", "0x" + sids[i].ToString("X4")]);
        }

        if (ultimate) options.AddRange(["-reu", "-reusize", "16384"]);
        if (c128) options.AddRange(Platforms.Source.Petwin.C128Native.OptionsForProfile(profileId));
        return new ViceRecordingRequest
        {
            ProgramPath = programPath,
            OutputPath = outputPath,
            Seconds = seconds,
            // The player runs from the CIA timer on the C64 and from the PAL raster interrupt on the C128.
            FrameRate = c128 ? 985248.0 / (63 * 312) : 985248.0 / (uint)(985248 / song.FrameHz + 1),
            C128 = c128,
            Vdc = c128 && profileId.EndsWith("-80", StringComparison.Ordinal),
            Options = options,
            Height = height,
        };
    }

    /// <summary>The Kickstart the core looks for, and the Amiga Forever file that holds it.</summary>
    public static (string CoreName, string AmigaForeverName) Kickstart(string profileId) =>
        profileId.StartsWith("amiga-1200", StringComparison.Ordinal)
            ? ("kick40068.A1200", "amiga-os-310-a1200.rom")
            : ("kick34005.A500", "amiga-os-130.rom");

    /// <summary>
    /// Copies the owner's Kickstart from the Amiga Forever folder into <paramref name="systemDirectory"/> under the name the
    /// core expects. The ROM is only read; the caller removes the copy afterwards.
    /// </summary>
    public static void PrepareKickstart(string profileId, string systemDirectory, string? amigaFilesFolder = null)
    {
        var (name, source) = Kickstart(profileId);
        var files = amigaFilesFolder ?? WinUaeRunner.LocateFilesFolder()
            ?? throw new InvalidOperationException("The Amiga Forever files were not found: the recording needs your own Kickstart ROM.");
        var rom = Path.Combine(files, "Shared", "rom", source);
        if (!File.Exists(rom)) throw new InvalidOperationException($"Kickstart ROM not found: {rom}");
        Directory.CreateDirectory(systemDirectory);
        File.Copy(rom, Path.Combine(systemDirectory, name), overwrite: true);
    }

    /// <summary>The PUAE recording of the tracker's disk image.</summary>
    public static LibretroRecordingRequest Amiga(string profileId, string corePath, string diskPath, string systemDirectory,
        string outputPath, double seconds, int height = 1080) => new()
    {
        CorePath = corePath,
        ContentPath = diskPath,
        SystemDirectory = systemDirectory,
        OutputPath = outputPath,
        Seconds = seconds,
        Height = height,
        Options = new Dictionary<string, string>
        {
            ["puae_model"] = profileId.StartsWith("amiga-1200", StringComparison.Ordinal) ? "A1200" : "A500",
            ["puae_kickstart"] = "auto", ["puae_video_standard"] = "PAL", ["puae_video_resolution"] = "hires",
            ["puae_video_vresolution"] = "double", ["puae_video_allow_hz_change"] = "disabled", ["puae_floppy_sound"] = "100",
            ["puae_floppy_speed"] = "800", ["puae_sound_stereo_separation"] = "70%", ["puae_statusbar_startup"] = "disabled",
        },
    };
}
