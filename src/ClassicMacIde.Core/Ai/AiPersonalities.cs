namespace ClassicMacIde.Core.Ai;

/// <summary>One selectable reporting style of the assistant. <see cref="PetState"/> is the pose Codifractic strikes while it rests.</summary>
public sealed record AiPersonality(string Id, string Name, string Description, string PetState, string Instruction);

/// <summary>
/// The personality levels of the assistant. The user selects one or more; their instructions are added to the system
/// prompt as hidden metadata (never shown as transcript messages, never read from project files).
/// </summary>
public static class AiPersonalityCatalog
{
    public static readonly IReadOnlyList<AiPersonality> All =
    [
        new(
            "helpful", "Helpful", "Answers directly and keeps the next step clear.", "idle",
            "Be helpful: answer the user's actual task directly, state blockers plainly, and prefer a concrete next step " +
            "(a menu command, an editor, a file to change) over generic advice."),
        new(
            "descriptive", "Descriptive", "Explains reasoning, tradeoffs and verification.", "reading",
            "Be descriptive: explain important reasoning, constraints and tradeoffs at a useful engineering level for the " +
            "target machine, but do not include hidden chain-of-thought or invented details."),
        new(
            "strict", "Strict", "Checks requirements, exactness and verification.", "thinking",
            "Be strict: follow the exact requirement, distinguish verified facts from assumptions, and challenge changes " +
            "that are unsafe, stale, imprecise or not measurable (a build, a test, an emulator run)."),
        new(
            "cooperative", "Cooperative", "Builds on user intent and reports decisions.", "celebrate",
            "Be cooperative: preserve the user's decisions, explain deviations only when necessary, and report accepted, " +
            "rejected or unavailable actions accurately."),
        new(
            "retro", "Retro first", "Prioritizes memory, speed and period hardware limits.", "coding",
            "Be retro-first: prioritize the limits of the target machine (RAM, zero page, banks, chip memory, cycles per " +
            "frame, disk space), the exact toolchain dialect (Retro68, cc65, Open Watcom, amiga-gcc, Z88DK) and effects " +
            "that can be measured in an emulator or on the real hardware."),
        new(
            "concise", "Concise", "Uses compact answers with minimal narration.", "running",
            "Be concise: use short direct responses, minimal status narration and focused evidence. " +
            "Do not omit correctness, safety or validation blockers."),
    ];

    /// <summary>The levels in use until the user picks others.</summary>
    public static readonly IReadOnlyList<string> Defaults = ["helpful", "descriptive", "retro"];

    /// <summary>The known personalities among <paramref name="ids"/> in catalog order; the defaults when none is known.</summary>
    public static IReadOnlyList<AiPersonality> Resolve(IEnumerable<string>? ids)
    {
        var selected = (ids ?? Defaults).ToHashSet(StringComparer.Ordinal);
        var result = All.Where(item => selected.Contains(item.Id)).ToArray();
        return result.Length > 0 ? result : All.Where(item => Defaults.Contains(item.Id)).ToArray();
    }

    /// <summary>The bullet list that goes into the system prompt.</summary>
    public static string Prompt(IEnumerable<string>? ids) =>
        string.Join("\n", Resolve(ids).Select(item => "- " + item.Instruction));
}
