namespace ClassicMacIde.Core.Sound;

/// <summary>
/// Turns a <see cref="SoundCard"/> choice into emulator settings. PCem keys were checked against its sound card table
/// (<c>sndcard</c> internal names, <c>gus</c>, <c>gameblaster</c>, <c>ssi2001</c> machine flags); DOSBox-X and VICE keys are
/// the documented [sblaster]/[gus]/[midi] options and the -sidengine/-sidmodel switches.
/// </summary>
public static class SoundCardConfig
{
    /// <summary>PCem machine-config lines for a card id of the catalogue, or empty when PCem has no such device.</summary>
    public static IReadOnlyList<string> PcemLines(string? cardId)
    {
        var card = Find(cardId, "pcem");
        if (card is null) { return []; }
        return card.Id switch
        {
            "none" => ["sndcard = none"],
            "gus" => ["sndcard = none", "gus = 1"],
            "cms" => ["sndcard = none", "gameblaster = 1"],
            "ssi2001" => ["sndcard = none", "ssi2001 = 1"],
            "ps1" or "pssj" or "mpu401" => [], // machine-bound or MIDI devices configured inside PCem
            "dss" => ["sndcard = none", "lpt1_device = dss"],
            "covox" => ["sndcard = none", "lpt1_device = lpt_dac"],
            "covox-stereo" => ["sndcard = none", "lpt1_device = lpt_dac_stereo"],
            _ => [$"sndcard = {card.Id}"],
        };
    }

    /// <summary>DOSBox-X sections for the same catalogue ids (cards DOSBox-X cannot present fall back to nothing).</summary>
    public static IReadOnlyList<string> DosboxLines(string? cardId)
    {
        var card = Find(cardId, "pcem");
        if (card is null) { return []; }
        var lines = new List<string>();
        void Blaster(string type, string opl) { lines.AddRange(["[sblaster]", $"sbtype = {type}", $"oplmode = {opl}", "sbbase = 220", "irq = 7", "dma = 1", "hdma = 5", ""]); }
        switch (card.Id)
        {
            case "none": lines.AddRange(["[sblaster]", "sbtype = none", "", "[speaker]", "pcspeaker = true", ""]); break;
            case "adlib" or "adlibgold" or "azt2316a" or "azt1605" or "pas16": Blaster("none", "opl2"); break;
            case "sb" or "sb1.5" or "sbmcv": Blaster("sb1", "opl2"); break;
            case "sb2.0": Blaster("sb2", "opl2"); break;
            case "sbprov1": Blaster("sbpro1", "dualopl2"); break;
            case "sbprov2" or "sbpromcv": Blaster("sbpro2", "opl3"); break;
            case "sb16" or "sbawe32" or "es1371" or "sbpci128": Blaster("sb16", "opl3"); break;
            case "gus": lines.AddRange(["[sblaster]", "sbtype = none", "", "[gus]", "gus = true", "gusbase = 240", "gusirq = 5", "gusdma = 3", ""]); break;
            case "cms": lines.AddRange(["[sblaster]", "sbtype = gb", "oplmode = cms", ""]); break;
            case "mpu401": lines.AddRange(["[midi]", "mpu401 = intelligent", "mididevice = default", ""]); break;
            case "dss": lines.AddRange(["[sblaster]", "sbtype = none", "", "[speaker]", "disney = true", ""]); break;
            case "pssj": lines.AddRange(["[sblaster]", "sbtype = none", "", "[speaker]", "tandy = on", ""]); break;
            case "ps1": lines.AddRange(["[sblaster]", "sbtype = none", "", "[speaker]", "ps1audio = true", ""]); break;
            case "ssi2001": lines.AddRange(["[sblaster]", "sbtype = none", "", "[innova]", "innova = true", "sidbase = 280", ""]); break;
        }

        if (card.Has(SoundCardCapability.Midi) && card.Id != "mpu401") { lines.AddRange(["[midi]", "mpu401 = intelligent", "mididevice = default", ""]); }
        return lines;
    }

    /// <summary>VICE switches that pick the SID chip model (reSID engine; FastSID for the low-CPU choice).</summary>
    public static IReadOnlyList<string> ViceArguments(string? cardId)
    {
        var card = Find(cardId, "vice");
        return card?.Id switch
        {
            "vice-6581" => ["-sidengine", "1", "-sidmodel", "0"],
            "vice-8580" => ["-sidengine", "1", "-sidmodel", "1"],
            "vice-fastsid" => ["-sidengine", "0", "-sidmodel", "0"],
            _ => [],
        };
    }

    /// <summary>Cards a platform can choose from (DOS: all PCem cards; C64: the VICE SID models; others: none).</summary>
    public static IReadOnlyList<SoundCard> CardsFor(string platformId) => Platforms.PlatformFamily.Base(platformId) switch
    {
        "dos-x86" => SoundCardCatalog.ForEmulator("pcem").Concat(SoundCardCatalog.ForEmulator("picomem")).ToList(),
        "c64" or "c128" => SoundCardCatalog.ForEmulator("vice").ToList(),
        "apple2" => SoundCardCatalog.ForEmulator("applewin").ToList(),
        "amiga" => SoundCardCatalog.ForEmulator("winuae").ToList(),
        "mac" => SoundCardCatalog.ForEmulator("basilisk").ToList(),
        _ => [],
    };

    /// <summary>The chip ids a card exposes and the exporters that apply to them.</summary>
    public static (IReadOnlyList<SoundChip> Chips, IReadOnlyList<SoundExportFormat> Exporters) Capabilities(string? cardId)
    {
        var card = SoundCardCatalog.All.FirstOrDefault(c => c.Id == cardId);
        if (card is null) { return ([], []); }
        var chips = card.ChipIds.Split(',').Select(SoundChips.ById).OfType<SoundChip>().ToList();
        return (chips, chips.Select(c => c.Export).OfType<SoundExportFormat>().Distinct().ToList());
    }

    public static string Describe(string? cardId)
    {
        var card = SoundCardCatalog.All.FirstOrDefault(c => c.Id == cardId);
        if (card is null) { return "No sound card selected."; }
        var (chips, exporters) = Capabilities(cardId);
        return $"{card.Name}: {string.Join(", ", chips.Select(c => c.Name))}. Exporters: {(exporters.Count == 0 ? "none (use WAV/MIDI)" : string.Join(", ", exporters))}.";
    }

    private static SoundCard? Find(string? id, string emulator) => string.IsNullOrEmpty(id) ? null : SoundCardCatalog.All.FirstOrDefault(c => c.Id == id && (c.Emulator == emulator));
}
