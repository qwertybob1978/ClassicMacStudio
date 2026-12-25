using System.Diagnostics;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Basic;

/// <summary>Runs the steps of a build plan without the IDE (command line and tests).</summary>
public static class BasicBuildRunner
{
    /// <summary>True when every step and post step succeeded. Each output line goes to <paramref name="output"/>.</summary>
    public static bool Execute(SourceBuildPlan plan, Action<string> output, TimeSpan? timeout = null)
    {
        foreach (var copy in plan.Copies) File.Copy(copy.Source, copy.Destination, overwrite: true);
        foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
        foreach (var step in plan.Steps)
        {
            var (exitCode, text) = Run(step, timeout ?? TimeSpan.FromMinutes(5));
            foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')).Where(line => line.Length > 0)) output(line);
            if (exitCode != 0)
            {
                if (BasicBuild.Explain(text) is { } explanation) output(explanation);
                output($"{Path.GetFileName(step.FileName)} failed with exit code {exitCode}.");
                return false;
            }
        }

        foreach (var action in plan.PostSteps ?? []) action();
        return true;
    }

    /// <summary>Runs one command and returns its exit code and combined output; exit code -1 when it hangs.</summary>
    public static (int ExitCode, string Output) Run(ToolCommand step, TimeSpan timeout)
    {
        var start = new ProcessStartInfo(step.FileName)
        {
            WorkingDirectory = step.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
        using var process = Process.Start(start)!;
        var standard = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        if (step.StdinFile is not null)
        {
            using var input = File.OpenRead(step.StdinFile);
            input.CopyTo(process.StandardInput.BaseStream);
        }

        process.StandardInput.Close();
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            return (-1, "The command did not finish in time.");
        }

        return (process.ExitCode, standard.Result + error.Result);
    }
}
