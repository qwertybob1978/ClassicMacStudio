using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ClassicMacIde.Core.Testing;

/// <summary>How a game can end. Used for the ending's kind in a script and in the engine tables.</summary>
public enum EndingKind
{
    Win,
    Lose,
    Draw,
    Timeout,
    Branch,
}

/// <summary>The ending a script drives the game to.</summary>
public sealed class GameEnding
{
    /// <summary>Stable id, the same string the game's engine table (test_endings) uses, for example "win".</summary>
    public string Id { get; set; } = "win";

    public string Name { get; set; } = "Win";

    public EndingKind Kind { get; set; }
}

public enum StepKind
{
    /// <summary>One frame per character of <see cref="GameTestStep.Keys"/>.</summary>
    Key,

    /// <summary>A stick direction and/or the fire button, for one frame each.</summary>
    Joystick,

    /// <summary>A pointer click or move at a screen position.</summary>
    Mouse,

    /// <summary>Idle frames.</summary>
    Wait,

    /// <summary>Plays <see cref="GameTestStep.Steps"/> <see cref="GameTestStep.Count"/> times.</summary>
    Repeat,
}

/// <summary>One input step. Which properties apply depends on <see cref="Kind"/>.</summary>
public sealed class GameTestStep
{
    public StepKind Kind { get; set; }

    /// <summary>Key: the keys to press, one frame each (the portable games use w a s d, space, p, q, r and so on).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Keys { get; set; }

    /// <summary>Joystick: left, right, up, down or none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Direction { get; set; }

    /// <summary>Joystick: press the fire button.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Fire { get; set; }

    /// <summary>Mouse: position and button (left, right or none).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? X { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Y { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Button { get; set; }

    /// <summary>Wait: frames to idle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Frames { get; set; }

    /// <summary>Repeat: how often the nested steps run.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Count { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<GameTestStep>? Steps { get; set; }

    /// <summary>Free text shown next to the step in the results.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }

    public static GameTestStep Press(string keys, string? note = null) => new() { Kind = StepKind.Key, Keys = keys, Note = note };

    public static GameTestStep Idle(int frames, string? note = null) => new() { Kind = StepKind.Wait, Frames = frames, Note = note };

    public static GameTestStep Loop(int count, params GameTestStep[] steps) => new() { Kind = StepKind.Repeat, Count = count, Steps = [.. steps] };

    public static GameTestStep Stick(string direction, bool fire = false) => new() { Kind = StepKind.Joystick, Direction = direction, Fire = fire };

    public static GameTestStep Click(int x, int y, string button = "left", string? note = null) =>
        new() { Kind = StepKind.Mouse, X = x, Y = y, Button = button, Note = note };

    /// <summary>
    /// A key script as the host harness writes it ('.' is an idle frame) as steps: runs of '.' become Wait steps,
    /// everything else Key steps, so a long script stays readable in JSON.
    /// </summary>
    public static List<GameTestStep> FromKeyScript(string script)
    {
        var steps = new List<GameTestStep>();
        var at = 0;
        while (at < script.Length)
        {
            var start = at;
            var idle = script[at] == '.';
            while (at < script.Length && (script[at] == '.') == idle) at++;
            steps.Add(idle ? Idle(at - start) : Press(script[start..at]));
        }

        return FoldRepeats(steps);
    }

    private static bool Same(GameTestStep a, GameTestStep b) =>
        a.Kind == b.Kind && a.Keys == b.Keys && a.Frames == b.Frames && a.Direction == b.Direction && a.Fire == b.Fire;

    /// <summary>Folds a block of 1 to 4 steps that repeats three or more times in a row into one Repeat step.</summary>
    private static List<GameTestStep> FoldRepeats(List<GameTestStep> steps)
    {
        var result = new List<GameTestStep>();
        for (var at = 0; at < steps.Count;)
        {
            var folded = false;
            for (var size = 1; size <= 4 && !folded; size++)
            {
                var count = 1;
                while (at + ((count + 1) * size) <= steps.Count && Enumerable.Range(0, size).All(i => Same(steps[at + i], steps[at + (count * size) + i]))) count++;
                if (count >= 3)
                {
                    result.Add(Loop(count, [.. steps.GetRange(at, size)]));
                    at += count * size;
                    folded = true;
                }
            }

            if (!folded) result.Add(steps[at++]);
        }

        return result;
    }
}

public enum AssertionKind
{
    /// <summary>A value the game prints from its state (test_dump), compared with <see cref="GameTestAssertion.Op"/>.</summary>
    State,

    /// <summary>The ending the game reached, by id; "none" means the game was still running.</summary>
    Ending,

    /// <summary>Text that is shown on the screen.</summary>
    Text,
}

public sealed class GameTestAssertion
{
    public AssertionKind Kind { get; set; }

    /// <summary>State: the name, for example score, lives, level, scene.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>State: ==, !=, &gt;, &gt;=, &lt; or &lt;=. Numbers compare as numbers, anything else as text.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Op { get; set; }

    /// <summary>The expected value, ending id or text.</summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>The assertion is checked after this many top-level steps; -1 checks at the end of the script.</summary>
    public int After { get; set; } = -1;

    public static GameTestAssertion Ends(string endingId, int after = -1) => new() { Kind = AssertionKind.Ending, Value = endingId, After = after };

    public static GameTestAssertion State(string name, string op, string value, int after = -1) =>
        new() { Kind = AssertionKind.State, Name = name, Op = op, Value = value, After = after };

    public static GameTestAssertion ShowsText(string text, int after = -1) => new() { Kind = AssertionKind.Text, Value = text, After = after };

    public override string ToString() => Kind switch
    {
        AssertionKind.Ending => $"ending is {Value}",
        AssertionKind.Text => $"screen shows \"{Value}\"",
        _ => $"{Name} {Op} {Value}",
    };
}

/// <summary>
/// A control script that drives a game to one ending and checks the game state, stored as versioned JSON
/// (<c>.cmtest</c>, in the project's <c>assets/tests</c> folder). The runner feeds the steps to a driver (the host
/// harness or an emulator) and evaluates the assertions.
/// </summary>
public sealed class GameTestScript
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmtest";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
    };

    public int Version { get; set; } = CurrentVersion;

    /// <summary>File-name-safe name, for example "depot-shift-win".</summary>
    public string Name { get; set; } = "test";

    /// <summary>The game: a portable engine id (depot-shift, cellar-chase ...) or a rules/scene source ("rules:sokoban", "scene:adventure1").</summary>
    public string Game { get; set; } = string.Empty;

    public GameEnding Ending { get; set; } = new();

    public string Description { get; set; } = string.Empty;

    /// <summary>How the generator got the steps: "engine table", "solver", "scene graph", "hand written".</summary>
    public string Source { get; set; } = "hand written";

    /// <summary>The runner stops the game after this many frames (0 = the number of frames the steps take).</summary>
    public int MaxFrames { get; set; }

    public List<GameTestStep> Steps { get; set; } = [];

    public List<GameTestAssertion> Assertions { get; set; } = [];

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static GameTestScript FromJson(string json)
    {
        try
        {
            var script = JsonSerializer.Deserialize<GameTestScript>(json, Options) ?? throw new InvalidDataException("Empty test script.");
            if (script.Version < 1 || script.Version > CurrentVersion)
            {
                throw new InvalidDataException($"Unsupported test script version {script.Version}.");
            }

            return script;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Not a valid test script: {error.Message}", error);
        }
    }

    public static GameTestScript Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Name) || Name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))) errors.Add("The name may contain letters, digits, '-', '_' and '.'.");
        if (string.IsNullOrWhiteSpace(Game)) errors.Add("The script needs a game.");
        if (string.IsNullOrWhiteSpace(Ending.Id)) errors.Add("The script needs an ending id.");
        if (Steps.Count == 0) errors.Add("The script has no steps.");
        CheckSteps(Steps, errors, 0);
        return errors;
    }

    private static void CheckSteps(IEnumerable<GameTestStep> steps, List<string> errors, int depth)
    {
        foreach (var step in steps)
        {
            switch (step.Kind)
            {
                case StepKind.Key when string.IsNullOrEmpty(step.Keys): errors.Add("A key step has no keys."); break;
                case StepKind.Wait when step.Frames < 1: errors.Add("A wait step needs at least one frame."); break;
                case StepKind.Mouse when step.X is null || step.Y is null: errors.Add("A mouse step needs x and y."); break;
                case StepKind.Joystick when step.Direction is not (null or "none" or "left" or "right" or "up" or "down"): errors.Add($"Unknown joystick direction '{step.Direction}'."); break;
                case StepKind.Repeat:
                    if (step.Count < 1 || step.Steps is not { Count: > 0 }) errors.Add("A repeat step needs a count and steps.");
                    else if (depth > 8) errors.Add("Repeat steps are nested too deeply.");
                    else CheckSteps(step.Steps, errors, depth + 1);
                    break;
            }
        }
    }

    /// <summary>
    /// The steps as a host key script ('.' idle frame): the top-level steps from 0 up to <paramref name="stepCount"/>.
    /// Returns null and a reason when a step needs an input the host backend does not have (the mouse).
    /// </summary>
    public string? ToHostKeys(int stepCount, out string? problem)
    {
        var keys = new StringBuilder();
        problem = null;
        foreach (var step in Steps.Take(stepCount))
        {
            if (!Append(step, keys, ref problem))
            {
                return null;
            }
        }

        return keys.ToString();
    }

    private static bool Append(GameTestStep step, StringBuilder keys, ref string? problem)
    {
        switch (step.Kind)
        {
            case StepKind.Key:
                foreach (var c in step.Keys ?? string.Empty)
                {
                    // '.' and '#' are the host script's own idle and screenshot characters.
                    if (c is '.' or '#')
                    {
                        problem = $"The key '{c}' cannot be sent through the host harness.";
                        return false;
                    }

                    keys.Append(c);
                }

                return true;
            case StepKind.Wait:
                keys.Append('.', Math.Max(step.Frames, 0));
                return true;
            case StepKind.Joystick:
                switch (step.Direction)
                {
                    case "left": keys.Append('a'); break;
                    case "right": keys.Append('d'); break;
                    case "up": keys.Append('w'); break;
                    case "down": keys.Append('s'); break;
                }

                if (step.Fire) keys.Append(' ');
                return true;
            case StepKind.Mouse:
                problem = "The host harness has no mouse; run mouse scripts through an emulator driver.";
                return false;
            default:
                for (var i = 0; i < step.Count; i++)
                {
                    foreach (var inner in step.Steps ?? [])
                    {
                        if (!Append(inner, keys, ref problem))
                        {
                            return false;
                        }
                    }
                }

                return true;
        }
    }
}
