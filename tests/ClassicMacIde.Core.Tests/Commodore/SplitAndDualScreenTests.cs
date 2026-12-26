using System.Diagnostics;
using ClassicMacIde.Core.Assets;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Commodore;

/// <summary>
/// The raster split screen (asset, header, template) and the C128D / DCR dual screen editions (manual, cartridge, templates),
/// with builds through cc65 when it is installed.
/// </summary>
public sealed class SplitAndDualScreenTests
{
    [Fact]
    public void SampleSplitScreenIsValidAndRoundTrips()
    {
        var sample = SplitScreenProject.Sample();
        Assert.Empty(sample.Validate());
        var copy = SplitScreenDocument.FromJson(sample.ToJson());
        Assert.Equal(sample.ToHeader(), copy.ToHeader());
        Assert.Contains("#define SPLIT_ROW 17", copy.ToHeader());
        Assert.Contains("split_bitmap_top", copy.ToHeader());
        Assert.DoesNotContain("split_bitmap_bottom", copy.ToHeader());
    }

    [Fact]
    public void PaintingKeepsEveryCellToWhatTheVicCanShow()
    {
        var document = new SplitScreenDocument();
        document.Paint(0, 0, 2);
        document.Paint(1, 0, 3);
        document.Paint(2, 0, 4);
        var colors = Enumerable.Range(0, 64).Select(i => document.Pixel(i % 8, i / 8)).Distinct().Count();
        Assert.True(colors <= 2);
        document.Top.Mode = SplitMode.Multicolor;
        foreach (var color in new[] { 2, 3, 4, 5, 6 }) document.Paint(2 * color, 1, color);
        Assert.True(Enumerable.Range(0, 64).Select(i => document.Pixel(i % 8, i / 8)).Distinct().Count() <= 4);
        // A multicolour pixel is two wide.
        Assert.Equal(document.Pixel(4, 1), document.Pixel(5, 1));
    }

    [Fact]
    public void HiresCellEncodesInkAndPaper()
    {
        var document = new SplitScreenDocument();
        document.Paint(0, 0, 1);
        var (matrix, _, bitmap) = document.Encode();
        Assert.Equal(0x10, matrix[0]);
        Assert.Equal(0x80, bitmap[0]);
    }

    [Fact]
    public void ManualWrapsPagesAndExportsForBothWidths()
    {
        var manual = ManualDocument.Parse("footer: F5 F7\n---\nOne\n" + string.Join(" ", Enumerable.Repeat("word", 400)) + "\n---\nTwo\nshort\n");
        Assert.Equal(2, manual.Pages.Count);
        foreach (var columns in new[] { 40, 80 })
        {
            var pages = manual.Layout(columns);
            Assert.All(pages, page => Assert.All(page.Lines, line => Assert.True(line.Length <= columns)));
            var data = manual.Export(columns);
            Assert.Equal(256 + pages.Count * columns * 25, data.Length);
            Assert.Equal((byte)pages.Count, data[6]);
        }

        Assert.True(manual.Layout(40).Count > manual.Layout(80).Count);
        Assert.Equal(manual.ToText(), ManualDocument.Parse(manual.ToText()).ToText());
    }

    [Theory]
    [InlineData(DualScreenEditions.ProfileD)]
    [InlineData(DualScreenEditions.ProfileDcr)]
    public void DualProfilesOfferTheDualEditionsAndTheirManualsFit(string profileId)
    {
        var platform = DesignerPlatforms.For("c64");
        var profile = platform.TargetProfiles.First(item => item.Id == profileId);
        foreach (var template in DualScreenEditions.Templates)
        {
            var output = platform.CreateProject(template, "Dual", profile);
            var columns = DualScreenEditions.ManualColumnsOfConfig(output.SourceFiles[DualScreenEditions.ConfigName]);
            var manual = ManualDocument.Parse(output.SourceFiles[DualScreenEditions.ManualName]);
            Assert.Empty(manual.Validate(columns));
        }
    }

    [Fact]
    public void OnlyTheDcrGamesGetBitmapManualPagesWithPictures()
    {
        var platform = DesignerPlatforms.For("c64");
        foreach (var profileId in new[] { DualScreenEditions.ProfileD, DualScreenEditions.ProfileDcr })
        {
            var profile = platform.TargetProfiles.First(item => item.Id == profileId);
            foreach (var template in DualScreenEditions.Templates)
            {
                var files = platform.CreateProject(template, "Dual", profile).SourceFiles;
                var bitmap = profileId == DualScreenEditions.ProfileDcr && DualScreenEditions.ManualColumns(template) == 80;
                Assert.Equal(bitmap, DualScreenEditions.HasBitmapManual(files[DualScreenEditions.ConfigName]));
                var manual = ManualDocument.Parse(files[DualScreenEditions.ManualName]);
                if (!bitmap) continue;
                var art = files.TryGetValue(ManualBitmap.PictureFileName, out var json) ? SpriteDataset.FromJson(json) : null;
                Assert.Empty(ManualBitmap.Validate(manual, art));
                var data = ManualBitmap.Export(manual, art);
                Assert.Equal(256 + data[4] * ManualBitmap.PageBytes, data.Length);
            }
        }
    }

    [Fact]
    public void BitmapPagesDrawTheHeadingAndThePictureAndCharacterPagesLeaveItOut()
    {
        var manual = ManualDocument.Parse("---\nTitle\nText\n@picture box\n");
        var art = new SpriteDataset();
        art.Palette.Add(new ClassicMacRgbColor(0, 0, 0));
        art.Palette.Add(new ClassicMacRgbColor(255, 85, 85));
        var sprite = new DatasetSprite("box", 16, 16, "indexed-16", 2);
        var frame = sprite.AddFrame();
        for (var y = 0; y < 16; y++)
        for (var x = 0; x < 16; x++) frame.Set(x, y, 1);
        art.Sprites.Add(sprite);

        var page = Assert.Single(ManualBitmap.Render(manual, art));
        // Row 0 and 1: the heading in yellow. Rows 3 and 4: the picture, centred, in light red (RGBI 9).
        Assert.Contains(Enumerable.Range(0, 640), x => page.Color(x, 4) == 13);
        Assert.Equal(9, page.Color(320, (3 * 8) + 2));
        Assert.Equal(9, page.Color(312, (4 * 8) + 7));
        Assert.DoesNotContain(manual.Layout(80).SelectMany(item => item.Lines), line => line.Contains("picture", StringComparison.Ordinal));
        Assert.Contains("no picture", string.Join(" ", ManualBitmap.Validate(manual, null)), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheLoaderPutsTheBitmapPagesAtTheirOwnReuAddress()
    {
        var source = ReuCartridge.C128Loader("p.prg", new byte[20000], new byte[20000], ReuCartridge.BitmapManualAddress);
        Assert.Contains("reuhigh:\n    .byte 1,1,4,4", source.Replace("\r", "").Replace("            ", "    "));
    }

    [Fact]
    public void CartridgeHeaderIsAC128MagicDesk()
    {
        var crt = ReuCartridge.C128Crt("TEST", new byte[20000]);
        var image = CrtWriter.Read(crt);
        Assert.Equal((ushort)4, (ushort)image.HardwareType);
        Assert.Equal(2, image.Chips.Count);
        Assert.StartsWith("C128 CARTRIDGE", System.Text.Encoding.ASCII.GetString(crt, 0, 16));
    }

    [Theory]
    [InlineData("c64", "c64-pal")]
    [InlineData("c64", "c128-native-40")]
    public void SplitScreenWorkspaceBuilds(string platformId, string profileId) =>
        Build(platformId, profileId, SplitScreenProject.TemplateId, "split-" + profileId);

    [Theory]
    [InlineData(DualScreenEditions.ProfileDcr, "spreadsheet")]
    [InlineData(DualScreenEditions.ProfileD, "word-processor")]
    [InlineData(DualScreenEditions.ProfileDcr, "flip-fields+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "twentyone-table+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "depot-shift+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "harbor-management+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "touchline-football+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "vector-arena+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "pong-duel+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "kiln-circuit+gfx")]
    [InlineData(DualScreenEditions.ProfileDcr, "lucky-reels+gfx")]
    public void DualScreenWorkspaceBuildsACartridge(string profileId, string templateId)
    {
        if (Build("c64", profileId, templateId, "dual-" + templateId) is { } plan)
        {
            Assert.True(File.Exists(plan.CartridgePath), "no cartridge");
            if (templateId.EndsWith("+gfx", StringComparison.Ordinal)) AssertBelowTheStack(plan);
            Assert.NotEmpty(CrtWriter.Read(File.ReadAllBytes(plan.CartridgePath!)).Chips);
        }
    }

    /// <summary>A game's variables end below $8500: its C stack is under the screen and bitmap at $8800.</summary>
    private static void AssertBelowTheStack(SourceBuildPlan plan)
    {
        var step = plan.Steps[0];
        var map = Path.ChangeExtension(plan.ProgramPath, ".map");
        var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory };
        foreach (var argument in new[] { "-m", map }.Concat(step.Arguments)) start.ArgumentList.Add(argument);
        foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
        using var process = Process.Start(start)!;
        process.WaitForExit();
        var bss = File.ReadLines(map).First(line => line.StartsWith("BSS ", StringComparison.Ordinal)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var end = Convert.ToInt32(bss[2], 16);
        Assert.True(end < 0x8500, $"BSS ends at ${end:X4}");
    }

    [Theory]
    [InlineData(PlatformFamily.UltimateU64)]
    [InlineData(PlatformFamily.UltimateElite2)]
    public void LargeTileMarsBuildsWithAReuCartridge(string profileId)
    {
        if (Build("c64u", profileId, MarsProjectAssets.LargeTemplateId, "mars-large-" + profileId) is { } plan)
        {
            var source = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(plan.ProgramPath))!, "src");
            Assert.Contains("#define MARS_LARGE 1", File.ReadAllText(Path.Combine(source, "mars_edition.h")));
            Assert.Contains("77,76,84,49", File.ReadAllText(Path.Combine(source, "mars_large_art.inc")));
            Assert.Contains("#define MARS_ART_ROCK_COUNT 4", File.ReadAllText(Path.Combine(source, "mars_art.h")));
            Assert.Equal(plan.CartridgePath, plan.RunPath);

            // Editing the large tiles and saving re-exports the data the cartridge carries.
            var project = Path.GetDirectoryName(source)!;
            var art = GameWorkspace.FindData(project, "src", "mars_large.cmsprites")!;
            var sprites = SpriteDataset.FromJson(File.ReadAllText(art));
            sprites.Sprites.First(item => item.Name == "sand").Frames[0].Set(0, 0, 1);
            File.WriteAllText(art, sprites.ToJson());
            Assert.Contains("mars_large_art.inc", MarsProjectAssets.Refresh(project, "src"));
            Assert.True(File.Exists(plan.CartridgePath), "no cartridge");
        }
    }

    /// <summary>Creates the workspace and runs its build; null when cc65 is not installed.</summary>
    internal static SourceBuildPlan? Build(string platformId, string profileId, string templateId, string folder)
    {
        var root = RepositoryRoot();
        var directory = Path.Combine(root, ".local-tools", "compile-tests", folder);
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
        var platform = DesignerPlatforms.For(platformId);
        var project = GameWorkspace.CreateProject(platform, templateId, platform.TargetProfiles.First(item => item.Id == profileId),
            Path.Combine(directory, "Split.cmideproj"));
        var plan = SourceBuildPlan.Create(platformId, profileId, Path.GetFileNameWithoutExtension(project), directory, root);
        if (!plan.CanBuild) return null;
        Directory.CreateDirectory(Path.Combine(directory, "build"));
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
            foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
            using var process = Process.Start(start)!;
            var errors = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, output + errors.Result);
        }

        foreach (var action in plan.PostSteps ?? []) action();
        Assert.True(File.Exists(plan.ProgramPath));
        return plan;
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ClassicMacIde.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
