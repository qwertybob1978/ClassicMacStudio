namespace ClassicMacIde.Core;

/// <summary>Parsed IDE command line: <c>[--smoke-test] [project.cmideproj]</c>.</summary>
public sealed record ClassicMacCommandLine
{
    public bool SmokeTest { get; init; }

    public string? ProjectPath { get; init; }

    /// <summary>Set when the arguments were invalid; the IDE reports it and starts normally.</summary>
    public string? Error { get; init; }

    public static ClassicMacCommandLine Parse(IEnumerable<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var smoke = false;
        string? project = null;
        foreach (var argument in arguments)
        {
            if (string.Equals(argument, "--smoke-test", StringComparison.OrdinalIgnoreCase))
            {
                smoke = true;
            }
            else if (argument.StartsWith("--", StringComparison.Ordinal))
            {
                return new ClassicMacCommandLine
                {
                    SmokeTest = smoke,
                    ProjectPath = project,
                    Error = $"Unknown option '{argument}'.",
                };
            }
            else if (project is null)
            {
                project = argument;
            }
            else
            {
                return new ClassicMacCommandLine
                {
                    SmokeTest = smoke,
                    ProjectPath = project,
                    Error = "Only one project path can be given.",
                };
            }
        }

        return new ClassicMacCommandLine { SmokeTest = smoke, ProjectPath = project };
    }
}
