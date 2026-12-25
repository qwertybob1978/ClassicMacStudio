using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>Where the animation editor is offered and which tick rate each platform exports by default.</summary>
public static class AnimationEditorAvailability
{
    private static readonly string[] Platforms = ["mac", "dos-x86", "amiga", "c64", "apple2", "atari8", "zx-spectrum", "atari-st", "msx", "archimedes", "nes", "sms", "gamegear", "lynx", "megadrive"];

    public static bool IsAvailable(string platformId) => Platforms.Contains(Core.Platforms.PlatformFamily.Base(platformId));

    /// <summary>50 Hz PAL for the Amiga and C64, 60 Hz for the others; both rates are selectable.</summary>
    public static int DefaultHz(string platformId) => Core.Platforms.PlatformFamily.Base(platformId) is "amiga" or "c64" or "atari-st" or "msx" or "archimedes" ? 50 : 60;
}

/// <summary>
/// Compact C89 tables for an animation character: boxes, attacks, frames, states, transitions and a move list.
/// 8-bit targets (c64, apple2) use signed/unsigned char for coordinates and durations and reject values that do not fit.
/// </summary>
public static class AnimationExporters
{
    public static string ToC(AnimationSet set, AnimCharacter character, string platformId, int targetHz)
    {
        if (!AnimationEditorAvailability.IsAvailable(platformId))
        {
            throw new ArgumentException($"The animation editor has no exporter for '{platformId}'.");
        }

        if (targetHz is not (50 or 60))
        {
            throw new ArgumentException("Tick rate must be 50 (PAL) or 60 (NTSC) Hz.");
        }

        set.Validate();
        var eight = Core.Platforms.PlatformFamily.Base(platformId) is "c64" or "apple2" or "msx" or "atari8" or "zx-spectrum" or "nes" or "sms" or "gamegear" or "lynx";
        var coord = eight ? "signed char" : "short";
        var ticks = eight ? "unsigned char" : "unsigned short";
        var prefix = Ident(character.Name).ToLowerInvariant();
        var upper = prefix.ToUpperInvariant();

        int Rescale(int duration) => Math.Max(1, (int)Math.Round(duration * (double)targetHz / set.AuthoringHz, MidpointRounding.AwayFromZero));

        void CheckCoord(int value, string what)
        {
            if (eight && (value < -128 || value > 127))
            {
                throw new ArgumentException($"{what} ({value}) does not fit a signed 8-bit value on {platformId}.");
            }
        }

        void CheckTicks(int value, string what)
        {
            if (eight && value > 255)
            {
                throw new ArgumentException($"{what} ({value} ticks) does not fit 8 bits on {platformId}.");
            }
        }

        var states = character.States;
        var inputs = new List<string>();
        var conds = new List<string>();
        foreach (var transition in states.SelectMany(s => s.Transitions))
        {
            AnimationSet.TryParseTrigger(transition.Trigger, out var kind, out var name);
            if (kind == "input" && !inputs.Contains(name))
            {
                inputs.Add(name);
            }
            else if (kind == "cond" && !conds.Contains(name))
            {
                conds.Add(name);
            }
        }

        foreach (var input in character.Moves.SelectMany(m => m.Inputs))
        {
            if (!inputs.Contains(input))
            {
                inputs.Add(input);
            }
        }

        var text = new StringBuilder();
        text.AppendLine($"/* Animation tables for '{character.Name}' ({platformId}), generated - do not edit. */");
        text.AppendLine("/* Durations are ticks of the rate below; sprite frame numbers index the sprite dataset frames. */");
        text.AppendLine($"#define {upper}_TICK_HZ {targetHz}");
        text.AppendLine($"#define {upper}_STATE_COUNT {states.Count}");
        text.AppendLine($"#define {upper}_INITIAL_STATE {Math.Max(0, states.FindIndex(s => s.Name == character.InitialState))}");
        text.AppendLine();
        text.AppendLine("enum {");
        for (var i = 0; i < states.Count; i++)
        {
            text.AppendLine($"    {upper}_STATE_{Ident(states[i].Name).ToUpperInvariant()} = {i},");
        }

        text.AppendLine($"    {upper}_STATE_END_MARKER = {states.Count}");
        text.AppendLine("};");
        text.AppendLine();
        text.AppendLine("/* Trigger kinds: 0 = end of state, 1 = input, 2 = condition. Ids index the enums below. */");
        text.AppendLine("enum {");
        text.AppendLine($"    {upper}_TRIG_END = 0, {upper}_TRIG_INPUT = 1, {upper}_TRIG_COND = 2,");
        foreach (var (name, index) in inputs.Select((n, i) => (n, i)))
        {
            text.AppendLine($"    {upper}_INPUT_{Ident(name).ToUpperInvariant()} = {index},");
        }

        foreach (var (name, index) in conds.Select((n, i) => (n, i)))
        {
            text.AppendLine($"    {upper}_COND_{Ident(name).ToUpperInvariant()} = {index},");
        }

        text.AppendLine($"    {upper}_TRIG_END_MARKER = 0");
        text.AppendLine("};");
        text.AppendLine();
        text.AppendLine($"/* kind: 0 hurt, 1 attack, 2 push, 3 ground */");
        text.AppendLine($"typedef struct {{ {coord} x, y, w, h; unsigned char kind; }} {upper}_Box;");
        text.AppendLine($"typedef struct {{ {coord} damage; {coord} knock_x, knock_y; {ticks} hit_stun; }} {upper}_Attack;");
        text.AppendLine($"typedef struct {{ unsigned short sprite_frame; {ticks} duration; {coord} off_x, off_y; unsigned short first_box; unsigned char box_count; unsigned char attack; }} {upper}_Frame;");
        text.AppendLine($"typedef struct {{ unsigned char kind, id, target; {ticks} win_start, win_end; }} {upper}_Transition;");
        text.AppendLine($"typedef struct {{ unsigned short first_frame; unsigned char frame_count, loop; unsigned short first_transition; unsigned char transition_count; }} {upper}_State;");

        var boxes = new List<string>();
        var attacks = new List<string>();
        var frames = new List<string>();
        var stateRows = new List<string>();
        var transitions = new List<string>();
        foreach (var state in states)
        {
            var firstFrame = frames.Count;
            foreach (var frame in state.Frames)
            {
                var firstBox = boxes.Count;
                foreach (var box in frame.Boxes)
                {
                    CheckCoord(box.X, "Box x");
                    CheckCoord(box.Y, "Box y");
                    CheckCoord(box.Width, "Box width");
                    CheckCoord(box.Height, "Box height");
                    boxes.Add($"{{ {box.X}, {box.Y}, {box.Width}, {box.Height}, {(int)box.Kind} }}");
                }

                var attack = 255;
                if (frame.Attack is { } data)
                {
                    CheckCoord(data.Damage, "Damage");
                    CheckCoord(data.KnockbackX, "Knockback");
                    CheckCoord(data.KnockbackY, "Knockback");
                    var stun = Rescale(data.HitStunTicks);
                    CheckTicks(stun, "Hit stun");
                    attack = attacks.Count;
                    attacks.Add($"{{ {data.Damage}, {data.KnockbackX}, {data.KnockbackY}, {stun} }}");
                }

                CheckCoord(frame.OffsetX, "Frame offset");
                CheckCoord(frame.OffsetY, "Frame offset");
                var duration = Rescale(frame.DurationTicks);
                CheckTicks(duration, $"Frame duration in '{state.Name}'");
                frames.Add($"{{ {frame.SpriteFrame}, {duration}, {frame.OffsetX}, {frame.OffsetY}, {firstBox}, {frame.Boxes.Count}, {attack} }}");
            }

            var firstTransition = transitions.Count;
            foreach (var transition in state.Transitions)
            {
                AnimationSet.TryParseTrigger(transition.Trigger, out var kind, out var name);
                var kindId = kind == "end" ? 0 : kind == "input" ? 1 : 2;
                var id = kind == "input" ? inputs.IndexOf(name) : kind == "cond" ? conds.IndexOf(name) : 0;
                var start = (int)Math.Round(transition.WindowStart * (double)targetHz / set.AuthoringHz, MidpointRounding.AwayFromZero);
                var end = transition.WindowEnd < 0 ? (eight ? 255 : 65535) : Rescale(transition.WindowEnd);
                CheckTicks(start, "Window start");
                CheckTicks(end, "Window end");
                transitions.Add($"{{ {kindId}, {id}, {states.FindIndex(s => s.Name == transition.Target)}, {start}, {end} }}");
            }

            stateRows.Add($"{{ {firstFrame}, {state.Frames.Count}, {(state.Loop ? 1 : 0)}, {firstTransition}, {state.Transitions.Count} }} /* {state.Name} */");
        }

        text.AppendLine();
        text.AppendLine($"#define {upper}_BOX_COUNT {boxes.Count}");
        text.AppendLine($"#define {upper}_FRAME_COUNT {frames.Count}");
        Table(text, $"{upper}_Box", $"{prefix}_boxes", boxes);
        Table(text, $"{upper}_Attack", $"{prefix}_attacks", attacks);
        Table(text, $"{upper}_Frame", $"{prefix}_frames", frames);
        Table(text, $"{upper}_Transition", $"{prefix}_transitions", transitions);
        Table(text, $"{upper}_State", $"{prefix}_states", stateRows);

        var maxSequence = Math.Max(1, character.Moves.Select(m => m.Inputs.Count).DefaultIfEmpty(1).Max());
        text.AppendLine($"#define {upper}_MOVE_MAX_INPUTS {maxSequence}");
        text.AppendLine($"#define {upper}_MOVE_COUNT {character.Moves.Count}");
        text.AppendLine($"typedef struct {{ unsigned char length; unsigned char inputs[{upper}_MOVE_MAX_INPUTS]; unsigned char state; }} {upper}_Move;");
        var moves = character.Moves
            .Select(m => $"{{ {m.Inputs.Count}, {{ {string.Join(", ", m.Inputs.Select(i => inputs.IndexOf(i)).Concat(Enumerable.Repeat(0, maxSequence - m.Inputs.Count)))} }}, {states.FindIndex(s => s.Name == m.State)} }} /* {m.Name} */")
            .ToList();
        Table(text, $"{upper}_Move", $"{prefix}_moves", moves);
        return text.ToString();
    }

    private static void Table(StringBuilder text, string type, string name, List<string> rows)
    {
        text.AppendLine();
        if (rows.Count == 0)
        {
            // C89 forbids empty initialisers; keep a one-element placeholder so the symbol always exists.
            text.AppendLine($"static const {type} {name}[1] = {{ {{ 0 }} }}; /* empty */");
            return;
        }

        text.AppendLine($"static const {type} {name}[{rows.Count}] = {{");
        for (var i = 0; i < rows.Count; i++)
        {
            text.AppendLine("    " + rows[i] + (i + 1 < rows.Count ? "," : string.Empty));
        }

        text.AppendLine("};");
    }

    private static string Ident(string name)
    {
        var text = new string(name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        return text.Length == 0 || char.IsDigit(text[0]) ? "_" + text : text;
    }
}
