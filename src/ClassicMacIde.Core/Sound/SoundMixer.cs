namespace ClassicMacIde.Core.Sound;

/// <summary>Channel mixer state of a song: mute, solo and a 0..15 fader per channel. The state lives in the <see cref="SoundProject"/>.</summary>
public static class SoundMixer
{
    public const int MaxVolume = 15;

    /// <summary>Whether the channel is heard: with any solo set only the soloed channels play, otherwise all but the muted ones.</summary>
    public static bool IsAudible(SoundProject project, int channel) =>
        project.SoloChannels.Count > 0 ? project.SoloChannels.Contains(channel) : !project.MutedChannels.Contains(channel);

    public static void SetMute(SoundProject project, int channel, bool on) => Set(project.MutedChannels, channel, on);

    public static void SetSolo(SoundProject project, int channel, bool on) => Set(project.SoloChannels, channel, on);

    /// <summary>The fader of a channel, 0..15.</summary>
    public static int Volume(SoundProject project, int channel) =>
        channel >= 0 && channel < project.ChannelVolumes.Count ? Math.Clamp(project.ChannelVolumes[channel], 0, MaxVolume) : MaxVolume;

    public static void SetVolume(SoundProject project, int channel, int volume)
    {
        if (channel < 0 || channel >= 64)
        {
            return;
        }

        while (project.ChannelVolumes.Count <= channel)
        {
            project.ChannelVolumes.Add(MaxVolume);
        }

        project.ChannelVolumes[channel] = Math.Clamp(volume, 0, MaxVolume);
        while (project.ChannelVolumes.Count > 0 && project.ChannelVolumes[^1] == MaxVolume)
        {
            project.ChannelVolumes.RemoveAt(project.ChannelVolumes.Count - 1);
        }
    }

    /// <summary>Multiplier applied to the note volume of the channel (0..1).</summary>
    public static double Gain(SoundProject project, int channel) => Volume(project, channel) / (double)MaxVolume;

    /// <summary>Clears mute, solo and faders.</summary>
    public static void Reset(SoundProject project)
    {
        project.MutedChannels.Clear();
        project.SoloChannels.Clear();
        project.ChannelVolumes.Clear();
    }

    private static void Set(List<int> list, int channel, bool on)
    {
        list.Remove(channel);
        if (on)
        {
            list.Add(channel);
        }
    }
}
