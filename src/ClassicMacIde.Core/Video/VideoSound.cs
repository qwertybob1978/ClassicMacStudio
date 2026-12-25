using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ClassicMacIde.Core.Video;

/// <summary>Every recording is checked for sound: a video without an audio stream, or with only silence, has failed.</summary>
public static partial class VideoSound
{
    /// <summary>Peaks quieter than this are silence (digital silence reads about -91 dB).</summary>
    public const double SilenceDb = -50;

    [GeneratedRegex(@"max_volume:\s*(-?\d+(\.\d+)?) dB")]
    private static partial Regex MaxVolume();

    /// <summary>The loudest peak FFmpeg's <c>volumedetect</c> reported, or null when there was no audio to measure.</summary>
    public static double? PeakOf(string ffmpegLog) =>
        MaxVolume().Match(ffmpegLog) is { Success: true } match ? double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;

    /// <summary>The peak volume of <paramref name="video"/>; throws when it has no audio stream or only silence.</summary>
    public static async Task<double> Require(string ffmpeg, string video, CancellationToken cancel = default)
    {
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
        foreach (var argument in new[] { "-hide_banner", "-nostdin", "-i", video, "-map", "0:a:0", "-af", "volumedetect", "-f", "null", "-" })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info) ?? throw new InvalidOperationException("FFmpeg did not start.");
        var log = await process.StandardError.ReadToEndAsync(cancel);
        await process.WaitForExitAsync(cancel);
        if (process.ExitCode != 0 || PeakOf(log) is not { } peak)
        {
            throw new InvalidOperationException("The video has no audio stream: " + video);
        }

        if (peak < SilenceDb)
        {
            throw new InvalidOperationException($"The video's sound is silent (peak {peak:0.#} dB): {video}");
        }

        return peak;
    }
}
