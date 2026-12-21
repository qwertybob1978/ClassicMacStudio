using System.Globalization;

namespace ClassicMacIde.Core.Platforms.Dos;

/// <summary>How PCem classifies a card's basic type.</summary>
public enum PcemCardType
{
    Mda,
    Cga,
    Special,
}

/// <summary>The bus a card plugs into (<see cref="Bus"/> covers VLB and PCI cards, which need a 486 or Pentium board).</summary>
public enum PcemBus
{
    Isa,
    Bus,
}

/// <summary>What a card family can display.</summary>
public enum PcemCardFamily
{
    Mda,
    Hercules,
    Cga,
    Ega,
    Vga,
    Svga,
    Accelerated,
    ThreeD,
    Special,
}

/// <summary>One display mode a card offers to programs.</summary>
public sealed record PcemVideoMode(int Width, int Height, int BitsPerPixel, string Label);

/// <summary>A graphics adapter emulated by PCem: its configuration id, name, bus and the modes it can display.</summary>
public sealed record PcemVideoCard(string Id, string Name, PcemCardType Type, PcemBus Bus)
{
    public PcemCardFamily Family => PcemVideoCards.FamilyOf(Id);

    public IReadOnlyList<PcemVideoMode> Modes => PcemVideoCards.ModesOf(this);

    /// <summary>Cards whose modes are approximations of unusual hardware; check them in PCem.</summary>
    public bool IsApproximate => Family == PcemCardFamily.Special;
}

/// <summary>
/// The authoritative list of graphics adapters for the x86 platform: every card PCem can emulate.
/// The table is generated from PCem's own video card list; modes follow the capabilities of each family.
/// </summary>
public static partial class PcemVideoCards
{
    private static IReadOnlyList<PcemVideoCard>? _all;

    public static IReadOnlyList<PcemVideoCard> All => _all ??= Array.AsReadOnly(CreateTable());

    public static PcemVideoCard? Find(string id) => All.FirstOrDefault(card => card.Id == id);

    public static PcemCardFamily FamilyOf(string id) => id switch
    {
        "mda" => PcemCardFamily.Mda,
        "hercules" or "incolor" => PcemCardFamily.Hercules,
        "cga" or "compaq_cga" or "plantronics" => PcemCardFamily.Cga,
        "sigma400" or "im1024" or "wy700" or "pgc" or "genius" => PcemCardFamily.Special,
        "ega" or "egawonder800" => PcemCardFamily.Ega,
        "vga" => PcemCardFamily.Vga,
        "banshee" or "v3_2000" or "v3_3000" or "cl_banshee" => PcemCardFamily.ThreeD,
        "mach64gx" or "mach64vt2" or "cl_gd5428" or "cl_gd5429" or "cl_gd5430" or "cl_gd5434" or "ibm1mbsvga"
            or "stealth32" or "bahamas64" or "n9_9fx" or "px_trio32" or "px_trio64" or "stealth3d_2000"
            or "virge375" or "mystique" or "tgui9400cxi" or "tgui9440" => PcemCardFamily.Accelerated,
        _ => PcemCardFamily.Svga,
    };

    public static IReadOnlyList<PcemVideoMode> ModesOf(PcemVideoCard card)
    {
        var modes = new List<PcemVideoMode>();
        void Add(int width, int height, int bits, string label) => modes.Add(new(width, height, bits, label));

        void Vga()
        {
            Add(320, 200, 8, "VGA mode 13h");
            Add(640, 350, 4, "VGA 16 colors");
            Add(640, 480, 4, "VGA 16 colors");
        }

        void Svga()
        {
            Vga();
            Add(640, 480, 8, "SVGA 256 colors");
            Add(800, 600, 8, "SVGA 256 colors");
            Add(1024, 768, 4, "SVGA 16 colors");
        }

        void Accelerated()
        {
            Svga();
            Add(1024, 768, 8, "SVGA 256 colors");
            Add(640, 480, 16, "High color");
            Add(800, 600, 16, "High color");
            Add(1024, 768, 16, "High color");
            Add(640, 480, 32, "True color");
        }

        switch (card.Family)
        {
            case PcemCardFamily.Mda:
                Add(720, 350, 1, "Text 80x25");
                break;
            case PcemCardFamily.Hercules:
                Add(720, 348, 1, "Hercules graphics");
                if (card.Id == "incolor")
                {
                    Add(720, 348, 4, "InColor 16 colors");
                }

                break;
            case PcemCardFamily.Cga:
                Add(320, 200, 2, "CGA 4 colors");
                Add(640, 200, 1, "CGA 2 colors");
                if (card.Id == "plantronics")
                {
                    Add(320, 200, 4, "ColorPlus 16 colors");
                    Add(640, 200, 2, "ColorPlus 4 colors");
                }

                break;
            case PcemCardFamily.Ega:
                Add(320, 200, 4, "EGA 16 colors");
                Add(640, 200, 4, "EGA 16 colors");
                Add(640, 350, 4, "EGA 16 colors");
                break;
            case PcemCardFamily.Vga:
                Vga();
                break;
            case PcemCardFamily.Svga:
                Svga();
                break;
            case PcemCardFamily.Accelerated:
                Accelerated();
                break;
            case PcemCardFamily.ThreeD:
                Accelerated();
                Add(1280, 1024, 16, "High color");
                Add(1600, 1200, 16, "High color");
                break;
            default:
                // Unusual professional cards: the native mode only (approximate).
                switch (card.Id)
                {
                    case "pgc": Add(640, 480, 8, "PGC native"); break;
                    case "wy700": Add(1280, 800, 1, "Wyse 700 native"); break;
                    case "im1024": Add(1024, 768, 1, "Image Manager 1024 native"); break;
                    case "genius": Add(728, 1008, 1, "Genius native"); break;
                    case "sigma400": Add(640, 400, 4, "Sigma Color 400 native"); break;
                }

                break;
        }

        return modes;
    }

    /// <summary>The PCem machine that suits a card: an XT for 8-bit cards, an AT for ISA VGA, a Pentium PCI board for VLB/PCI cards.</summary>
    public static string MachineModelFor(PcemVideoCard card) => card.Bus == PcemBus.Bus
        ? "430vx"
        : card.Family is PcemCardFamily.Mda or PcemCardFamily.Hercules or PcemCardFamily.Cga or PcemCardFamily.Ega or PcemCardFamily.Special
            ? "ibmxt"
            : "ibmat";

    /// <summary>A <c>pcem.cfg</c> that starts PCem with this card (other options at PCem's defaults).</summary>
    public static string CreateConfig(PcemVideoCard card, int memoryKilobytes = 4096)
    {
        ArgumentNullException.ThrowIfNull(card);
        var model = MachineModelFor(card);
        var memory = card.Bus == PcemBus.Bus ? Math.Max(memoryKilobytes, 8192) : model == "ibmxt" ? Math.Min(memoryKilobytes, 640) : memoryKilobytes;
        return string.Create(CultureInfo.InvariantCulture, $"model = {model}\ngfxcard = {card.Id}\nmem_size = {memory}\n");
    }

    /// <summary>Target profiles for every card and mode that the hand-made FreeRTOS profiles do not already cover.</summary>
    public static IReadOnlyList<MacTargetProfile> CreateTargetProfiles(IEnumerable<MacTargetProfile> existing)
    {
        var known = existing.Select(profile => (profile.GraphicsBackendId, profile.ScreenWidth, profile.ScreenHeight, profile.ColorDepthBits)).ToHashSet();
        var profiles = new List<MacTargetProfile>();
        foreach (var card in All)
        {
            var palettes = card.Id is "compaq_cga" or "plantronics" ? 2 : 1;
            foreach (var mode in card.Modes)
            {
                var variants = mode is { Width: 320, Height: 200, BitsPerPixel: 2 } ? palettes : 1;
                if (variants == 1 && known.Contains((card.Id, mode.Width, mode.Height, mode.BitsPerPixel)))
                {
                    continue;
                }

                for (var variant = 0; variant < variants; variant++)
                {
                    var suffix = mode is { Width: 320, Height: 200, BitsPerPixel: 2 } ? $"-palette{variant}" : string.Empty;
                    var architecture = card.Bus == PcemBus.Isa && card.Family is not (PcemCardFamily.Vga or PcemCardFamily.Svga)
                        ? MacArchitecture.Intel8088
                        : MacArchitecture.Intel80386;
                    var colors = mode.BitsPerPixel == 1 ? "1-bit" : $"{mode.BitsPerPixel}-bit";
                    profiles.Add(new MacTargetProfile(
                        $"dos-pcem-{card.Id}-{mode.Width}x{mode.Height}x{mode.BitsPerPixel}{suffix}",
                        $"DOS — {card.Name} ({(card.Bus == PcemBus.Isa ? "ISA" : "VLB/PCI")}) {mode.Width} × {mode.Height}, {colors} ({mode.Label})",
                        architecture,
                        mode.Width,
                        mode.Height,
                        mode.BitsPerPixel == 1 ? DisplayColorMode.Monochrome : DisplayColorMode.Color,
                        mode.BitsPerPixel,
                        TargetVerificationState.Candidate,
                        graphicsBackendId: card.Id,
                        isFullScreen: true,
                        buildSupported: false)
                    { PlatformId = DosRetroPlatform.PlatformId });
                }
            }
        }

        return profiles;
    }
}
