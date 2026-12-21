using System.Globalization;
using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>Fighting-game frame data vocabulary: ticks before, during and after the attack boxes of a state.</summary>
public sealed record FrameData(int Startup, int Active, int Recovery)
{
    public static FrameData Of(AnimState state)
    {
        int startup = 0, active = 0, recovery = 0;
        var seen = false;
        var done = false;
        foreach (var frame in state.Frames)
        {
            var attacking = frame.Boxes.Any(b => b.Kind == HitBoxKind.Attack);
            if (attacking && !done)
            {
                seen = true;
                active += frame.DurationTicks;
            }
            else if (!seen)
            {
                startup += frame.DurationTicks;
            }
            else
            {
                done = true;
                recovery += frame.DurationTicks;
            }
        }

        return seen ? new FrameData(startup, active, recovery) : new FrameData(0, 0, 0);
    }
}

/// <summary>
/// Importer and exporter for the documented M.U.G.E.N / Ikemen GO <c>.air</c> animation action list.
/// Clsn1 boxes are attack boxes, Clsn2 boxes are hurtable boxes. Box corners are relative to the sprite axis
/// with y pointing down (negative is up); here boxes are stored from the sprite's top left, so the axis position is a parameter.
/// Frame lines are <c>group, image, x, y, time</c>. Sprite frames are mapped by order of first appearance
/// of each (group, image) pair unless a map is given.
/// </summary>
public static class MugenAir
{
    public static AnimCharacter Import(string text, string name, string sprite, int axisX, int axisY, IReadOnlyDictionary<(int Group, int Image), int>? frameMap = null)
    {
        var character = new AnimCharacter { Name = name, Sprite = sprite };
        var order = new Dictionary<(int, int), int>();
        AnimState? state = null;
        List<HitBox> defaultHurt = [], defaultAttack = [], nextHurt = [], nextAttack = [];
        bool hasNextHurt = false, hasNextAttack = false;
        List<HitBox> current = [];

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Split(';')[0].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var inner = line[1..^1].Trim();
                if (inner.StartsWith("begin action", StringComparison.OrdinalIgnoreCase))
                {
                    var id = inner[12..].Trim();
                    if (!int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                    {
                        throw new InvalidDataException($"Bad action number '{id}'.");
                    }

                    state = new AnimState { Name = "action" + number };
                    character.States.Add(state);
                    defaultHurt = []; defaultAttack = []; nextHurt = []; nextAttack = [];
                    hasNextHurt = hasNextAttack = false;
                }

                continue;
            }

            if (state is null)
            {
                continue;
            }

            if (line.Equals("LoopStart", StringComparison.OrdinalIgnoreCase))
            {
                state.Loop = true;
                continue;
            }

            var lower = line.ToLowerInvariant();
            if (lower.StartsWith("clsn"))
            {
                var colon = line.IndexOf(':');
                var equals = line.IndexOf('=');
                var isDefault = lower.Contains("default");
                var attack = lower.StartsWith("clsn1");
                if (colon > 0 && (equals < 0 || colon < equals))
                {
                    // Header "Clsn2Default: 2" or "Clsn1: 1": starts a new list.
                    var list = new List<HitBox>();
                    current = list;
                    if (isDefault)
                    {
                        if (attack) { defaultAttack = list; } else { defaultHurt = list; }
                    }
                    else if (attack)
                    {
                        nextAttack = list;
                        hasNextAttack = true;
                    }
                    else
                    {
                        nextHurt = list;
                        hasNextHurt = true;
                    }

                    continue;
                }

                var numbers = line[(equals + 1)..].Split(',').Select(p => int.Parse(p.Trim(), CultureInfo.InvariantCulture)).ToArray();
                if (numbers.Length != 4)
                {
                    throw new InvalidDataException($"A box needs four numbers: '{line}'.");
                }

                var box = new HitBox
                {
                    Kind = attack ? HitBoxKind.Attack : HitBoxKind.Hurt,
                    X = Math.Min(numbers[0], numbers[2]) + axisX,
                    Y = Math.Min(numbers[1], numbers[3]) + axisY,
                    Width = Math.Max(1, Math.Abs(numbers[2] - numbers[0])),
                    Height = Math.Max(1, Math.Abs(numbers[3] - numbers[1])),
                };
                current.Add(box);
                continue;
            }

            var parts = line.Split(',').Select(p => p.Trim()).ToArray();
            if (parts.Length < 5 || !parts.Take(5).All(p => int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
            {
                continue; // unknown line (for example a parameter); the format allows extras
            }

            var group = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var image = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var time = int.Parse(parts[4], CultureInfo.InvariantCulture);
            if (!order.TryGetValue((group, image), out var index))
            {
                index = frameMap is not null && frameMap.TryGetValue((group, image), out var mapped) ? mapped : order.Count;
                order[(group, image)] = index;
            }

            var frame = new AnimFrame
            {
                SpriteFrame = index,
                DurationTicks = time < 1 ? 1 : time,
                OffsetX = int.Parse(parts[2], CultureInfo.InvariantCulture),
                OffsetY = int.Parse(parts[3], CultureInfo.InvariantCulture),
            };
            var hurt = hasNextHurt ? nextHurt : defaultHurt;
            var attackBoxes = hasNextAttack ? nextAttack : defaultAttack;
            frame.Boxes.AddRange(hurt.Select(b => b.Clone()));
            frame.Boxes.AddRange(attackBoxes.Select(b => b.Clone()));
            if (attackBoxes.Count > 0)
            {
                frame.Attack = new AttackData();
            }

            hasNextHurt = hasNextAttack = false;
            nextHurt = []; nextAttack = [];
            state.Frames.Add(frame);
        }

        if (character.States.Count == 0)
        {
            throw new InvalidDataException("No '[Begin Action n]' sections found.");
        }

        character.InitialState = character.States[0].Name;
        foreach (var s in character.States)
        {
            if (s.Frames.Count == 0)
            {
                throw new InvalidDataException($"Action '{s.Name}' has no frames.");
            }

            if (!s.Loop && s != character.States[0])
            {
                s.Transitions.Add(new AnimTransition { Trigger = "end", Target = character.InitialState });
            }
        }

        return character;
    }

    /// <summary>Writes states as numbered actions (state "action7" becomes action 7, others are numbered in order). Push and ground boxes have no .air equivalent and are skipped.</summary>
    public static string Export(AnimCharacter character, IReadOnlyList<(int Group, int Image)>? imageIds, int axisX, int axisY)
    {
        var text = new StringBuilder();
        var next = 0;
        foreach (var state in character.States)
        {
            var number = state.Name.StartsWith("action", StringComparison.Ordinal) && int.TryParse(state.Name[6..], out var parsed) ? parsed : next;
            next = number + 1;
            text.AppendLine($"[Begin Action {number}]");
            if (state.Loop)
            {
                text.AppendLine("LoopStart");
            }

            foreach (var frame in state.Frames)
            {
                foreach (var (kind, label) in new[] { (HitBoxKind.Hurt, "Clsn2"), (HitBoxKind.Attack, "Clsn1") })
                {
                    var boxes = frame.Boxes.Where(b => b.Kind == kind).ToList();
                    if (boxes.Count == 0)
                    {
                        continue;
                    }

                    text.AppendLine($"{label}: {boxes.Count}");
                    for (var i = 0; i < boxes.Count; i++)
                    {
                        var b = boxes[i];
                        text.AppendLine($" {label}[{i}] = {b.X - axisX}, {b.Y - axisY}, {b.X + b.Width - axisX}, {b.Y + b.Height - axisY}");
                    }
                }

                var id = imageIds is not null && frame.SpriteFrame < imageIds.Count ? imageIds[frame.SpriteFrame] : (0, frame.SpriteFrame);
                text.AppendLine($"{id.Item1},{id.Item2}, {frame.OffsetX},{frame.OffsetY}, {frame.DurationTicks}");
            }

            text.AppendLine();
        }

        return text.ToString();
    }
}
