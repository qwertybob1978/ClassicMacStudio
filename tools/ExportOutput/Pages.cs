using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Platforms;

namespace ExportOutput;

internal static class Pages
{
    private const string NoPicture = "<!-- no capture -->";

    public static void WriteExample(string repository, string folder, Job job, MacTargetProfile profile, List<string> files)
    {
        var picture = FindPicture(repository, job.Platform.Id, job.Template.Id, job.Slug);
        var title = job.Template.DisplayName;
        WriteThumbnail(Path.Combine(folder, "thumbnail.png"), picture, title, job.Platform.DisplayName);
        var text = new StringBuilder()
            .AppendLine($"# {title} ({job.Platform.DisplayName})").AppendLine()
            .AppendLine($"![{title}](thumbnail.png)").AppendLine()
            .AppendLine(job.Template.Description).AppendLine();
        if (picture is null) text.AppendLine(NoPicture).AppendLine("No screenshot of this edition yet.").AppendLine();
        text.AppendLine("## Download").AppendLine();
        foreach (var file in files) text.AppendLine($"- [{file}]({file}?raw=true)");
        text.AppendLine().AppendLine("## Run").AppendLine()
            .AppendLine($"Built for: {profile.DisplayName}.").AppendLine()
            .AppendLine(HowToRun(job.Platform.Id, files)).AppendLine()
            .AppendLine("## Source").AppendLine()
            .AppendLine($"In ClassicStudio choose **New Project > {job.Platform.DisplayName} > {title}**. " +
                        "The images hold only what that project builds: no ROMs and no system software of the machine's maker.");
        File.WriteAllText(Path.Combine(folder, "README.md"), text.ToString().ReplaceLineEndings("\n"));
    }

    private static string HowToRun(string platform, List<string> files) => platform switch
    {
        "mac" => "Insert the disk in a Macintosh or emulator that has started from your own System disk, and open the application.",
        "dos-x86" => "The `.img` is a data floppy. Write it to a disk, or in DOSBox: `imgmount a <file>.img -t floppy`, `a:`, then run the `.EXE`.",
        "amiga" => "A bootable disk: insert the `.adf` as DF0: and reset.",
        "c64" or "c64u" or "vic20" or "pet" or "plus4" => files.Any(f => f.EndsWith(".crt"))
            ? "Attach the `.crt` cartridge, or `LOAD\"*\",8,1` from the `.d64` and `RUN`."
            : "`LOAD\"*\",8,1` from the `.d64` and `RUN`, or start the `.prg` in an emulator.",
        "apple2" => "The `.po` is a ProDOS data disk without ProDOS (Apple's system is not redistributed). Boot your own ProDOS with BASIC.SYSTEM, " +
                    "copy these files to it (or use it from drive 2) and start the program with `-NAME`, or `BRUN` it.",
        "cpm-z80" => "Boot your own C128 CP/M system disk, put the `.d81` in the second drive (or the same drive after boot) and type the program's name.",
        "osborne1" => "The disk has no CP/M system tracks. Boot your own CP/M disk in drive A, put this disk in drive B and type `B:` and the program's name.",
        "msx" => "Load the `.rom` as a cartridge in an MSX emulator or flash cartridge.",
        "cpc" => "Insert the `.dsk` and type `run\"game`.",
        "oric" => "Load the `.tap` tape with `CLOAD\"\"`.",
        "sorcerer" => "In MAME, start the `-quick.bin` with `-quik`; or load the `.srr` cassette file and type `LOG` at the monitor's prompt.",
        "bbc" => "Insert the `.ssd` in drive 0 and press Shift+Break.",
        "atari8" => "Boot the computer with the `.atr` in drive 1 and BASIC disabled, or load the `.xex` in an emulator.",
        "atari-st" => "Insert the `.st` disk and start the computer; a GEM application is opened from the desktop.",
        "zx-spectrum" => "Use the `.dsk` in a Spectrum +3, or load the `.tap` tape with `LOAD \"\"`.",
        "archimedes" or "riscpc" => "Insert the `.adf` disc and press Shift+Break, or open it and double-click the application.",
        "trs80" => "Insert the `.jv3` disk in drive 0 and reset.",
        "nes" or "gameboy" or "sms" or "gamegear" or "lynx" or "megadrive" => "A cartridge image: load it in an emulator or a flash cartridge.",
        _ => "Load the image in the machine or its emulator.",
    };

    private static string? FindPicture(string repository, string platform, string template, string slug)
    {
        var images = Path.Combine(repository, "docs", "images");
        if (TemplatePreviews.Find(platform, template, [images]) is { } preview) return preview;
        var prefix = platform switch { "atari-st" => "atari-st", "atari8" => "atari", "zx-spectrum" => "zx", _ => platform };
        string[] names =
        [
            $"platforms/{prefix}-{slug}.png", $"platforms/{prefix}-{slug}-play.png",
            $"platforms/{(platform == "msx" ? "msx1" : platform == "plus4" ? "c16" : prefix)}-{slug}.png",
            $"apps/{slug}-{platform}.png", $"apps/{slug}-{prefix}.png",
            (platform, slug) switch
            {
                ("c64" or "c64u", "sound-tracker") => "sid-tracker-c64.png",
                ("amiga", "mod-tracker") => "mod-tracker-amiga.png",
                ("dos-x86", "dos-tracker") => "dos-tracker-vga.png",
                ("megadrive", "sgdk-program") => "platforms/megadrive-sgdk.png",
                ("c64" or "c64u", "gfxwin-form") => "gfxwin-c64-form.png",
                ("trs80", "text-screen") => "platforms/trs80-text-program.png",
                ("vic20", "text-screen") => "platforms/vic20-unexpanded.png",
                _ => "none",
            },
        ];
        return names.Select(name => Path.Combine(images, name)).FirstOrDefault(File.Exists);
    }

    private static void WriteThumbnail(string path, string? picture, string title, string platform)
    {
        const int width = 320;
        const int height = 240;
        var visual = new DrawingVisual();
        using (var drawing = visual.RenderOpen())
        {
            drawing.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
            if (picture is not null)
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.UriSource = new Uri(picture);
                image.EndInit();
                var scale = Math.Min((double)width / image.PixelWidth, (double)height / image.PixelHeight);
                var (w, h) = (image.PixelWidth * scale, image.PixelHeight * scale);
                drawing.DrawImage(image, new Rect((width - w) / 2, (height - h) / 2, w, h));
            }
            else
            {
                Centre(drawing, title, 22, 90, width);
                Centre(drawing, platform, 14, 135, width);
            }
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        png.Save(file);
    }

    private static void Centre(DrawingContext drawing, string text, double size, double y, int width)
    {
        var formatted = new FormattedText(text, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Consolas"), size, Brushes.LimeGreen, 1.0) { MaxTextWidth = width - 20, TextAlignment = TextAlignment.Center };
        drawing.DrawText(formatted, new Point(10, y));
    }

    /// <summary>output/README.md lists the platforms; output/&lt;platform&gt;/README.md shows its examples.</summary>
    public static void WriteIndexes(string repository)
    {
        var output = Path.Combine(repository, "output");
        var catalog = RetroPlatformCatalog.CreateDefault();
        var top = new StringBuilder()
            .AppendLine("# Downloads").AppendLine()
            .AppendLine("Ready-to-run disk, cartridge and tape images of the examples that come with ClassicStudio, built from the projects the " +
                        "New Project wizard creates. Pick a machine, then an example. They contain no ROMs and no system software; where a " +
                        "machine needs its own system disk, the example's page says so.").AppendLine()
            .AppendLine("| Machine | Examples |").AppendLine("|---|---|");
        foreach (var platform in catalog.All.OrderBy(item => item.DisplayName))
        {
            var folder = Path.Combine(output, platform.Id);
            if (!Directory.Exists(folder)) continue;
            var examples = Directory.GetDirectories(folder).Where(d => File.Exists(Path.Combine(d, "README.md"))).Order().ToList();
            if (examples.Count == 0) continue;
            top.AppendLine($"| [{platform.DisplayName}]({platform.Id}/README.md) | {examples.Count} |");
            var page = new StringBuilder().AppendLine($"# {platform.DisplayName} downloads").AppendLine()
                .AppendLine("[All machines](../README.md)").AppendLine().AppendLine("<table>");
            for (var i = 0; i < examples.Count; i += 3)
            {
                page.AppendLine("<tr>");
                foreach (var example in examples.Skip(i).Take(3))
                {
                    var slug = Path.GetFileName(example);
                    var title = File.ReadLines(Path.Combine(example, "README.md")).First()[2..];
                    var bracket = title.LastIndexOf(" (", StringComparison.Ordinal);
                    if (title.EndsWith(')') && bracket > 0) title = title[..title.IndexOf($" ({platform.DisplayName})", StringComparison.Ordinal)];
                    page.AppendLine($"<td align=\"center\"><a href=\"{slug}/README.md\"><img src=\"{slug}/thumbnail.png\" width=\"240\" alt=\"{title}\"><br>{title}</a></td>");
                }

                page.AppendLine("</tr>");
            }

            page.AppendLine("</table>");
            File.WriteAllText(Path.Combine(folder, "README.md"), page.ToString().ReplaceLineEndings("\n"));
        }

        File.WriteAllText(Path.Combine(output, "README.md"), top.ToString().ReplaceLineEndings("\n"));
    }
}
