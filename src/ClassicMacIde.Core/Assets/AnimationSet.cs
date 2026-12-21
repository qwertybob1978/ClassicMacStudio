using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Assets;

/// <summary>Kinds of collision rectangle attached to an animation frame (sprite pixel coordinates).</summary>
public enum HitBoxKind
{
    Hurt,
    Attack,
    Push,
    Ground,
}

/// <summary>A rectangle in sprite coordinates (origin top left of the sprite frame, before the frame offset).</summary>
public sealed class HitBox
{
    public HitBoxKind Kind { get; set; }

    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; } = 8;

    public int Height { get; set; } = 8;

    public HitBox Clone() => (HitBox)MemberwiseClone();
}

/// <summary>Damage data of a frame with an attack box.</summary>
public sealed class AttackData
{
    public int Damage { get; set; } = 1;

    public int KnockbackX { get; set; }

    public int KnockbackY { get; set; }

    public int HitStunTicks { get; set; } = 10;

    public AttackData Clone() => (AttackData)MemberwiseClone();
}

/// <summary>One step of a state: a frame of the referenced sprite, how long it shows, its offset and its boxes.</summary>
public sealed class AnimFrame
{
    /// <summary>Index into the frames of the character's sprite in the .cmsprites dataset.</summary>
    public int SpriteFrame { get; set; }

    public int DurationTicks { get; set; } = 4;

    public int OffsetX { get; set; }

    public int OffsetY { get; set; }

    public List<HitBox> Boxes { get; set; } = [];

    public AttackData? Attack { get; set; }

    public AnimFrame Clone() => new()
    {
        SpriteFrame = SpriteFrame,
        DurationTicks = DurationTicks,
        OffsetX = OffsetX,
        OffsetY = OffsetY,
        Boxes = Boxes.Select(b => b.Clone()).ToList(),
        Attack = Attack?.Clone(),
    };
}

/// <summary>
/// Leaves a state when its trigger fires inside the window. Trigger text is <c>end</c> (state finished),
/// <c>input:name</c> or <c>cond:name</c>. WindowEnd -1 means until the state ends.
/// </summary>
public sealed class AnimTransition
{
    public string Trigger { get; set; } = "end";

    public string Target { get; set; } = "idle";

    public int WindowStart { get; set; }

    public int WindowEnd { get; set; } = -1;
}

/// <summary>A named state (idle, walk, attack1, ...) with its frame sequence and exits.</summary>
public sealed class AnimState
{
    public string Name { get; set; } = "";

    public bool Loop { get; set; }

    public List<AnimFrame> Frames { get; set; } = [];

    public List<AnimTransition> Transitions { get; set; } = [];

    public int LengthTicks => Frames.Sum(f => f.DurationTicks);
}

/// <summary>A move-list entry: an input sequence (for example down, forward, punch) that starts a state.</summary>
public sealed class AnimMove
{
    public string Name { get; set; } = "";

    public List<string> Inputs { get; set; } = [];

    public string State { get; set; } = "";
}

public sealed record AnimationIssue(bool IsError, string State, string Message)
{
    public override string ToString() => (IsError ? "Error" : "Warning") + (State.Length > 0 ? $" [{State}]" : "") + ": " + Message;
}

/// <summary>One character: its sprite (by name in the dataset), states and move list.</summary>
public sealed class AnimCharacter
{
    public string Name { get; set; } = "fighter";

    /// <summary>Name of a sprite in the .cmsprites dataset; frames are referenced by index.</summary>
    public string Sprite { get; set; } = "";

    public string InitialState { get; set; } = "idle";

    public List<AnimState> States { get; set; } = [];

    public List<AnimMove> Moves { get; set; } = [];

    public AnimState? Find(string name) => States.FirstOrDefault(s => s.Name == name);

    /// <summary>Static checks that do not make the file invalid: unreachable states, no way back to idle, overlaps.</summary>
    public List<AnimationIssue> Analyze()
    {
        var issues = new List<AnimationIssue>();
        var initial = Find(InitialState);
        if (initial is null)
        {
            issues.Add(new(true, "", $"Initial state '{InitialState}' does not exist."));
            return issues;
        }

        var reachable = new HashSet<string> { initial.Name };
        var queue = new Queue<string>([initial.Name]);
        foreach (var move in Moves.Where(m => Find(m.State) is not null))
        {
            if (reachable.Add(move.State))
            {
                queue.Enqueue(move.State);
            }
        }

        while (queue.Count > 0)
        {
            foreach (var transition in Find(queue.Dequeue())?.Transitions ?? [])
            {
                if (Find(transition.Target) is not null && reachable.Add(transition.Target))
                {
                    queue.Enqueue(transition.Target);
                }
            }
        }

        // States that can reach the initial state (reverse search).
        var canReturn = new HashSet<string> { initial.Name };
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var state in States)
            {
                if (!canReturn.Contains(state.Name) && state.Transitions.Any(t => canReturn.Contains(t.Target)))
                {
                    canReturn.Add(state.Name);
                    changed = true;
                }
            }
        }

        foreach (var state in States)
        {
            if (!reachable.Contains(state.Name))
            {
                issues.Add(new(false, state.Name, "State is unreachable (no transition or move leads to it)."));
            }

            if (!canReturn.Contains(state.Name))
            {
                issues.Add(new(false, state.Name, $"No path back to '{initial.Name}'; the character would get stuck."));
            }

            if (!state.Loop && state.Name != initial.Name && !state.Transitions.Any(t => t.Trigger == "end"))
            {
                issues.Add(new(false, state.Name, "Non-looping state has no 'end' transition and freezes on its last frame."));
            }

            var length = state.LengthTicks;
            foreach (var transition in state.Transitions)
            {
                if (transition.Trigger != "end" && (transition.WindowStart >= length || transition.WindowEnd > length))
                {
                    issues.Add(new(false, state.Name, $"Window {transition.WindowStart}..{transition.WindowEnd} of '{transition.Trigger}' exceeds the state length of {length} ticks."));
                }
            }

            for (var i = 0; i < state.Transitions.Count; i++)
            {
                for (var j = i + 1; j < state.Transitions.Count; j++)
                {
                    var a = state.Transitions[i];
                    var b = state.Transitions[j];
                    if (a.Trigger == b.Trigger && Overlaps(a, b, length))
                    {
                        issues.Add(new(true, state.Name, $"Transitions on '{a.Trigger}' to '{a.Target}' and '{b.Target}' have overlapping windows."));
                    }
                }
            }

            for (var f = 0; f < state.Frames.Count; f++)
            {
                var frame = state.Frames[f];
                var hasAttackBox = frame.Boxes.Any(b => b.Kind == HitBoxKind.Attack);
                if (hasAttackBox && frame.Attack is null)
                {
                    issues.Add(new(false, state.Name, $"Frame {f} has an attack box but no damage data."));
                }

                if (!hasAttackBox && frame.Attack is not null)
                {
                    issues.Add(new(false, state.Name, $"Frame {f} has damage data but no attack box."));
                }
            }
        }

        return issues;
    }

    private static bool Overlaps(AnimTransition a, AnimTransition b, int length)
    {
        int End(AnimTransition t) => t.WindowEnd < 0 ? Math.Max(length, 1) : t.WindowEnd;
        return a.WindowStart < End(b) && b.WindowStart < End(a);
    }
}

/// <summary>
/// A versioned, platform-neutral animation state and hit box file (<c>.cmanim</c>, JSON). It references the
/// frames of a <c>.cmsprites</c> dataset by sprite name and frame index and never stores pixels.
/// </summary>
public sealed class AnimationSet
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmanim";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public int Version { get; set; } = CurrentVersion;

    /// <summary>File name of the sprite dataset the frame indices refer to, for example <c>fighter.cmsprites</c>.</summary>
    public string SpriteDataset { get; set; } = "";

    /// <summary>Tick rate (Hz) the durations were authored in; exports rescale to the target rate.</summary>
    public int AuthoringHz { get; set; } = 60;

    public List<AnimCharacter> Characters { get; set; } = [];

    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, Options);
    }

    public static AnimationSet FromJson(string json)
    {
        AnimationSet set;
        try
        {
            set = JsonSerializer.Deserialize<AnimationSet>(json, Options) ?? throw new InvalidDataException("Empty animation file.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Not an animation file: " + error.Message, error);
        }

        if (set.Version < 1 || set.Version > CurrentVersion)
        {
            throw new InvalidDataException($"Unsupported animation file version {set.Version} (this IDE reads up to {CurrentVersion}).");
        }

        set.Validate();
        return set;
    }

    public static bool TryParseTrigger(string trigger, out string kind, out string name)
    {
        kind = name = "";
        if (trigger == "end")
        {
            kind = "end";
            return true;
        }

        var split = (trigger ?? "").Split(':', 2);
        if (split.Length == 2 && (split[0] == "input" || split[0] == "cond") && split[1].Length > 0 && split[1].All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            kind = split[0];
            name = split[1];
            return true;
        }

        return false;
    }

    /// <summary>Throws <see cref="InvalidDataException"/> for structural errors; pass the dataset to also check frame references.</summary>
    public void Validate(SpriteDataset? sprites = null)
    {
        if (AuthoringHz < 1 || AuthoringHz > 240)
        {
            throw new InvalidDataException("AuthoringHz must be between 1 and 240.");
        }

        var characters = new HashSet<string>(StringComparer.Ordinal);
        foreach (var character in Characters)
        {
            if (string.IsNullOrWhiteSpace(character.Name) || !characters.Add(character.Name))
            {
                throw new InvalidDataException("A character has no name or a duplicate name.");
            }

            var who = $"Character '{character.Name}'";
            var sprite = sprites?.Sprites.FirstOrDefault(s => s.Name == character.Sprite);
            if (sprites is not null && sprite is null)
            {
                throw new InvalidDataException($"{who} uses sprite '{character.Sprite}' which is not in the dataset.");
            }

            var states = new HashSet<string>(StringComparer.Ordinal);
            foreach (var state in character.States)
            {
                if (string.IsNullOrWhiteSpace(state.Name) || !states.Add(state.Name))
                {
                    throw new InvalidDataException($"{who} has an unnamed or duplicate state.");
                }
            }

            if (character.States.Count > 0 && !states.Contains(character.InitialState))
            {
                throw new InvalidDataException($"{who} has no initial state '{character.InitialState}'.");
            }

            foreach (var state in character.States)
            {
                var where = $"{who}, state '{state.Name}'";
                if (state.Frames.Count == 0)
                {
                    throw new InvalidDataException($"{where} has no frames.");
                }

                foreach (var frame in state.Frames)
                {
                    if (frame.SpriteFrame < 0 || (sprite is not null && frame.SpriteFrame >= sprite.Frames.Count))
                    {
                        throw new InvalidDataException($"{where} uses missing sprite frame {frame.SpriteFrame}.");
                    }

                    if (frame.DurationTicks < 1)
                    {
                        throw new InvalidDataException($"{where} has a frame with a non-positive duration.");
                    }

                    if (frame.Boxes.Any(b => b.Width < 1 || b.Height < 1))
                    {
                        throw new InvalidDataException($"{where} has a box with a non-positive size.");
                    }

                    if (frame.Attack is { Damage: < 0 } or { HitStunTicks: < 0 })
                    {
                        throw new InvalidDataException($"{where} has negative attack data.");
                    }
                }

                foreach (var transition in state.Transitions)
                {
                    if (!TryParseTrigger(transition.Trigger, out _, out _))
                    {
                        throw new InvalidDataException($"{where} has a bad trigger '{transition.Trigger}' (use end, input:name or cond:name).");
                    }

                    if (!states.Contains(transition.Target))
                    {
                        throw new InvalidDataException($"{where} has a transition to missing state '{transition.Target}'.");
                    }

                    if (transition.WindowStart < 0 || (transition.WindowEnd >= 0 && transition.WindowEnd < transition.WindowStart))
                    {
                        throw new InvalidDataException($"{where} has an invalid cancel window.");
                    }
                }
            }

            var moves = new HashSet<string>(StringComparer.Ordinal);
            foreach (var move in character.Moves)
            {
                if (string.IsNullOrWhiteSpace(move.Name) || !moves.Add(move.Name))
                {
                    throw new InvalidDataException($"{who} has an unnamed or duplicate move.");
                }

                if (move.Inputs.Count == 0 || move.Inputs.Any(i => i.Length == 0 || !i.All(c => char.IsLetterOrDigit(c) || c == '_')) || !states.Contains(move.State))
                {
                    throw new InvalidDataException($"Move '{move.Name}' of {who} has no inputs, a bad input name or a missing state.");
                }
            }
        }
    }
}
