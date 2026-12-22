using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Sound;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class MusicDesignerTests
{
    private static SoundProject TwoChannelSong()
    {
        var p = SoundProject.CreateDefault();
        p.ChannelCount = 2;
        p.Patterns[0] = SoundPattern.Create("p", 8, 2);
        return p;
    }

    [Fact]
    public void MixerMuteAndSoloDecideWhatIsHeard()
    {
        var p = TwoChannelSong();
        Assert.True(SoundMixer.IsAudible(p, 0) && SoundMixer.IsAudible(p, 1));
        SoundMixer.SetMute(p, 0, true);
        Assert.False(SoundMixer.IsAudible(p, 0));
        Assert.True(SoundMixer.IsAudible(p, 1));
        SoundMixer.SetSolo(p, 0, true);
        Assert.True(SoundMixer.IsAudible(p, 0)); // a solo overrides the other channels
        Assert.False(SoundMixer.IsAudible(p, 1));
        SoundMixer.SetMute(p, 0, false);
        SoundMixer.SetSolo(p, 0, false);
        Assert.True(SoundMixer.IsAudible(p, 1));
        SoundMixer.SetMute(p, 1, true);
        SoundMixer.Reset(p);
        Assert.True(SoundMixer.IsAudible(p, 1));
    }

    [Fact]
    public void MixerFadersScaleTheChannelVolumeAndSurviveSaving()
    {
        var p = TwoChannelSong();
        Assert.Equal(15, SoundMixer.Volume(p, 1));
        SoundMixer.SetVolume(p, 1, 5);
        Assert.Equal(5, SoundMixer.Volume(p, 1));
        Assert.Equal(15, SoundMixer.Volume(p, 0));
        Assert.Equal(5 / 15.0, SoundMixer.Gain(p, 1), 6);
        Assert.Equal(5, SoundProject.FromJson(p.ToJson()).ChannelVolumes[1]);
        SoundMixer.SetVolume(p, 1, 99);
        Assert.Empty(p.ChannelVolumes); // back to full: nothing is stored

        p.Patterns[0].Channels[0][0] = new SoundNote { Pitch = 60, Volume = 15 };
        p.Patterns[0].Channels[1][0] = new SoundNote { Pitch = 64, Volume = 15 };
        SoundMixer.SetVolume(p, 1, 0);
        var frame = SoundSequencer.Run(p)[0];
        Assert.Equal(15, frame.Channels[0].Volume, 3);
        Assert.Equal(0, frame.Channels[1].Volume, 3);
    }

    [Fact]
    public void PatternOpsTransposeInterpolateInsertAndDelete()
    {
        var p = SoundPattern.Create("p", 8, 2);
        p.Channels[0][0] = new SoundNote { Pitch = 60, Volume = 15 };
        p.Channels[0][2] = new SoundNote { Pitch = 62, Volume = 9 };
        p.Channels[0][4] = new SoundNote { Pitch = 64, Volume = 3 };
        Assert.Equal(3, SoundPatternOps.Transpose(p, 0, 7, 0, 1, 12));
        Assert.Equal(72, p.Channels[0][0].Pitch);
        SoundPatternOps.Transpose(p, 0, 7, 0, 0, 200);
        Assert.Equal(127, p.Channels[0][4].Pitch);

        Assert.Equal(1, SoundPatternOps.InterpolateVolume(p, 0, 4, 0, 0));
        Assert.Equal(9, p.Channels[0][2].Volume);

        SoundPatternOps.InsertRow(p, 1);
        Assert.Equal(SoundNote.Empty, p.Channels[0][1].Pitch);
        Assert.Equal(8, p.Channels[0].Count);
        Assert.True(p.Channels[0][3].Pitch >= 0);
        SoundPatternOps.DeleteRow(p, 1);
        Assert.True(p.Channels[0][2].Pitch >= 0);
        Assert.Equal(8, p.Channels[1].Count);

        Assert.Equal(4, SoundPatternOps.Clear(p, 0, 1, 0, 1));
        Assert.True(SoundPatternOps.Resize(p, 32));
        Assert.Equal(32, p.Channels[1].Count);
        Assert.False(SoundPatternOps.Resize(p, 65));
    }

    [Fact]
    public void MusicPanesAreToolPanesThatStartHiddenAndFollowTheDocument()
    {
        Assert.Equal([DockIds.MusicInspector, DockIds.Instruments, DockIds.Mixer], DockIds.MusicPanes);
        Assert.All(DockIds.MusicPanes, id => Assert.Contains(id, DockIds.ToolPanes));
        Assert.Equal(DockIds.ToolPanes.Count, DockIds.ToolPanes.Distinct().Count());
        foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80" })
        {
            foreach (var kind in Enum.GetValues<ProjectKind>())
            {
                var plan = DockLayouts.DefaultPlan(kind, EditorLayouts.Defaults(platform, kind, kind == ProjectKind.Game ? GameProfile.RealTime : null));
                foreach (var id in DockIds.MusicPanes)
                {
                    Assert.False(plan.Tool(id).Visible, $"{platform}/{kind}/{id}");
                }

                Assert.Equal(DockSide.Right, plan.Tool(DockIds.MusicInspector).Side);
                Assert.Equal(DockSide.Left, plan.Tool(DockIds.Instruments).Side);
                Assert.Equal(DockSide.Bottom, plan.Tool(DockIds.Mixer).Side);
            }
        }

        Assert.Equal(PanelGroup.Behaviour, EditorPanels.GroupOf(EditorIds.Sound));
    }

    [Fact]
    public void SoundEditorFollowsThePlatformCapability()
    {
        foreach (var platform in new[] { "mac", "dos-x86", "amiga", "c64", "apple2", "cpm-z80" })
        {
            var capable = EditorLayouts.Capabilities(platform).Sound;
            Assert.Equal(SoundEditorAvailability.IsVisible(platform), capable);
            var game = EditorLayouts.Defaults(platform, ProjectKind.Game, GameProfile.RealTime);
            Assert.True(!game.Sound || capable, platform);
        }
    }
}
