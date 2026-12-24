using ClassicMacIde.Core.Sound;

namespace ClassicMacIde.Core.Tests;

public sealed class SoundPlaybackTests
{
    [Theory]
    [InlineData("c64", "vice-6581", "sid6581", "SID")]
    [InlineData("amiga", "winuae-paula", "paula", "Paula")]
    [InlineData("apple2", "applewin-speaker", "applespk", "speaker")]
    [InlineData("dos-x86", "adlib", "opl2", "AdLib")]
    [InlineData("mac", "basilisk-sound", "macsnd", "Sound Manager")]
    public void ChipModelOnTheTargetCardIsTheIntendedDevice(string platform, string card, string chip, string name)
    {
        var assessment = SoundPlaybackAdvisor.Assess(platform, card, chip, SoundPreviewEngine.ChipModel);
        Assert.Contains(name, assessment.IntendedDevice);
        if (SoundChipRenderer.HasChipSynth(chip))
        {
            Assert.True(assessment.IsIntendedDevice, assessment.Banner);
            Assert.Equal(string.Empty, assessment.Banner);
        }
    }

    [Fact]
    public void GenericSynthWarnsAndNamesTheIntendedDevice()
    {
        var assessment = SoundPlaybackAdvisor.Assess("amiga", "winuae-paula", "paula", SoundPreviewEngine.GenericSynth);
        Assert.False(assessment.IsIntendedDevice);
        Assert.Contains("Paula", assessment.Banner);
        Assert.Contains("generic synth", assessment.PreviewDevice);
    }

    [Fact]
    public void ChipNotProvidedByTheSelectedCardWarns()
    {
        var assessment = SoundPlaybackAdvisor.Assess("dos-x86", "adlib", "opl3", SoundPreviewEngine.ChipModel);
        Assert.Contains(assessment.Warnings, w => w.Contains("does not provide"));
    }

    [Fact]
    public void PlatformWithoutSoundHardwareAlwaysWarns()
    {
        var assessment = SoundPlaybackAdvisor.Assess("cpm-z80", null, null, SoundPreviewEngine.ChipModel);
        Assert.False(assessment.IsIntendedDevice);
        Assert.Contains("no sound hardware", assessment.IntendedDevice);
    }

    [Fact]
    public void MissingOutputDeviceWarnsAndFallsBackToDefault()
    {
        var devices = new[] { new AudioOutputDevice(0, "Speakers") };
        Assert.Equal((devices[0], true), SoundOutputSelection.Resolve(devices, "speakers"));
        var (device, available) = SoundOutputSelection.Resolve(devices, "USB DAC");
        Assert.Equal(AudioOutputDevice.Default, device);
        Assert.False(available);
        Assert.True(SoundOutputSelection.Resolve(devices, "").Available);
        var assessment = SoundPlaybackAdvisor.Assess("c64", "vice-6581", "sid6581", SoundPreviewEngine.ChipModel, new AudioOutputDevice(3, "USB DAC"), false);
        Assert.Contains(assessment.Warnings, w => w.Contains("USB DAC"));
    }

    [Fact]
    public void OutputDeviceIsPersistedInSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), "cms-test-" + Guid.NewGuid().ToString("N"), "settings.json");
        try
        {
            var store = new ClassicMacIdeSettingsStore(path);
            store.Save(new ClassicMacIdeSettings { SoundOutputDevice = "Speakers (Realtek)" });
            Assert.Equal("Speakers (Realtek)", store.Load().SoundOutputDevice);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, true);
        }
    }

    [Fact]
    public void TransportPlaysPausesRewindsAndLoops()
    {
        var t = new SoundTransport();
        Assert.False(t.Play());
        t.Load(10);
        Assert.True(t.Play());
        Assert.Equal(SoundTransportState.Playing, t.State);
        t.Update(4);
        t.Pause();
        Assert.Equal(SoundTransportState.Paused, t.State);
        Assert.Equal(4, t.Position);
        t.Update(6); // ignored while paused
        Assert.Equal(4, t.Position);
        t.TogglePlayPause();
        Assert.Equal(SoundTransportState.Playing, t.State);
        t.Rewind();
        Assert.Equal(0, t.Position);
        Assert.Equal(SoundTransportState.Playing, t.State);
        t.Loop = true;
        Assert.Equal(SoundTransportEvent.Looped, t.Update(10));
        Assert.Equal(SoundTransportState.Playing, t.State);
        t.Loop = false;
        Assert.Equal(SoundTransportEvent.Finished, t.Update(10.5));
        Assert.Equal(SoundTransportState.Stopped, t.State);
        Assert.Equal(0, t.Position);
        Assert.Equal("0:00.0 / 0:10.0", t.Display);
        Assert.Equal("1:05.5", SoundTransport.FormatTime(65.5));
    }

    // ---- bundled examples -----------------------------------------------------------------------------------

    public static IEnumerable<object[]> ExampleIds => SoundExamples.All.Select(e => new object[] { e.Id });

    [Theory]
    [MemberData(nameof(ExampleIds))]
    public void EveryBundledExampleImportsOnEveryPlatformChip(string id)
    {
        var example = SoundExamples.All.Single(e => e.Id == id);
        Assert.False(string.IsNullOrWhiteSpace(example.Licence));
        Assert.StartsWith("https://", example.SourceUrl);
        foreach (var chip in new[] { "sid6581", "paula", "opl2", "pcspeaker", "applespk", "macsnd" })
        {
            var result = SoundExamples.Import(example, chip);
            Assert.Empty(result.Project.Validate());
            Assert.Contains(result.Project.Patterns, p => p.Channels.SelectMany(c => c).Any(n => n.Pitch >= 0));
        }
    }

    [Fact]
    public void ExampleCatalogueCoversModAndMidiAndIsDocumented()
    {
        Assert.Contains(SoundExamples.All, e => e.Kind == SoundExampleKind.Mod);
        Assert.Contains(SoundExamples.All, e => e.Kind == SoundExampleKind.Midi);
        var root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "MUSIC-EXAMPLES-LICENSES.md"))) { root = Path.GetDirectoryName(root); }
        Assert.NotNull(root);
        var licences = File.ReadAllText(Path.Combine(root!, "MUSIC-EXAMPLES-LICENSES.md"));
        foreach (var example in SoundExamples.All)
        {
            // An original song is composed in code, not shipped as a file: it is listed by its title.
            Assert.Contains(example.Kind == SoundExampleKind.Song ? example.Title : example.FileName, licences);
            Assert.Contains(example.SourceUrl, licences);
        }
    }
}
