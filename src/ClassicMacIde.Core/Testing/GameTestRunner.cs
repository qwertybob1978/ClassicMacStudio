using System.Globalization;

namespace ClassicMacIde.Core.Testing;

public enum GameTestStatus
{
    Passed,
    Failed,

    /// <summary>The driver cannot play the script (no gcc, a mouse script on the host driver, a scene game without an engine).</summary>
    Skipped,

    /// <summary>The game did not build or crashed.</summary>
    Error,
}

public sealed record AssertionResult(GameTestAssertion Assertion, bool Passed, string Actual);

/// <param name="FailingStep">The index of the top-level step after which the first failed assertion was checked (the last step for end-of-script assertions); null when nothing failed.</param>
public sealed record GameTestResult(
    GameTestScript Script,
    GameTestStatus Status,
    string Message,
    IReadOnlyList<AssertionResult> Assertions,
    int? FailingStep,
    TimeSpan Duration)
{
    public string FailingStepText => FailingStep is { } index && index >= 0 && index < Script.Steps.Count ? Describe(Script.Steps[index], index) : string.Empty;

    public static string Describe(GameTestStep step, int index) => $"step {index + 1}: " + step.Kind switch
    {
        StepKind.Key => $"keys \"{Shorten(step.Keys)}\"",
        StepKind.Wait => $"wait {step.Frames} frames",
        StepKind.Joystick => $"joystick {step.Direction}{(step.Fire ? " + fire" : string.Empty)}",
        StepKind.Mouse => $"mouse {step.Button} at {step.X},{step.Y}",
        _ => $"repeat {step.Count} times",
    };

    private static string Shorten(string? text) => text is null ? string.Empty : text.Length > 24 ? text[..24] + "..." : text;
}

/// <summary>Plays scripts through a driver and evaluates their assertions.</summary>
public static class GameTestRunner
{
    public static GameTestResult Run(GameTestScript script, IGameTestDriver driver)
    {
        var started = DateTime.UtcNow;
        TimeSpan Elapsed() => DateTime.UtcNow - started;
        var problems = script.Validate();
        if (problems.Count > 0)
        {
            return new GameTestResult(script, GameTestStatus.Error, problems[0], [], null, Elapsed());
        }

        if (!driver.CanRun(script, out var reason))
        {
            return new GameTestResult(script, GameTestStatus.Skipped, reason, [], null, Elapsed());
        }

        try
        {
            var results = new List<AssertionResult>();
            int? failing = null;
            var assertions = script.Assertions.Count > 0 ? script.Assertions : [GameTestAssertion.Ends(script.Ending.Id)];
            foreach (var group in assertions.GroupBy(assertion => assertion.After < 0 || assertion.After >= script.Steps.Count ? script.Steps.Count - 1 : assertion.After).OrderBy(group => group.Key))
            {
                var snapshot = driver.Play(script, group.Key + 1);
                foreach (var assertion in group)
                {
                    var result = Evaluate(assertion, snapshot);
                    results.Add(result);
                    if (!result.Passed) failing ??= group.Key;
                }
            }

            var failed = results.Count(result => !result.Passed);
            var message = failed == 0
                ? $"Reached \"{script.Ending.Id}\""
                : string.Join("; ", results.Where(result => !result.Passed).Select(result => $"{result.Assertion} (was {result.Actual})"));
            return new GameTestResult(script, failed == 0 ? GameTestStatus.Passed : GameTestStatus.Failed, message, results, failing, Elapsed());
        }
        catch (Exception error) when (error is InvalidOperationException or TimeoutException or IOException)
        {
            return new GameTestResult(script, GameTestStatus.Error, error.Message, [], null, Elapsed());
        }
    }

    public static IReadOnlyList<GameTestResult> RunAll(IReadOnlyList<GameTestScript> scripts, IGameTestDriver driver, IProgress<GameTestResult>? progress = null, CancellationToken cancel = default)
    {
        var results = new GameTestResult?[scripts.Count];
        Parallel.For(0, scripts.Count, new ParallelOptions { CancellationToken = cancel, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
        {
            results[i] = Run(scripts[i], driver);
            progress?.Report(results[i]!);
        });
        return results.Select(result => result!).ToArray();
    }

    internal static AssertionResult Evaluate(GameTestAssertion assertion, GameTestSnapshot snapshot)
    {
        switch (assertion.Kind)
        {
            case AssertionKind.Ending:
                return new AssertionResult(assertion, snapshot.Ending == assertion.Value, snapshot.Ending);
            case AssertionKind.Text:
                var hit = snapshot.ScreenText.Any(row => row.Contains(assertion.Value, StringComparison.OrdinalIgnoreCase));
                return new AssertionResult(assertion, hit, hit ? assertion.Value : "not on screen");
            default:
                if (assertion.Name is null || !snapshot.State.TryGetValue(assertion.Name, out var actual))
                {
                    return new AssertionResult(assertion, false, "no such state value");
                }

                return new AssertionResult(assertion, Compare(actual, assertion.Op ?? "==", assertion.Value), actual);
        }
    }

    private static bool Compare(string actual, string op, string expected)
    {
        var order = double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                    double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out var b)
            ? a.CompareTo(b)
            : string.CompareOrdinal(actual, expected);
        return op switch
        {
            "==" or "=" => order == 0,
            "!=" => order != 0,
            ">" => order > 0,
            ">=" => order >= 0,
            "<" => order < 0,
            "<=" => order <= 0,
            _ => false,
        };
    }
}
