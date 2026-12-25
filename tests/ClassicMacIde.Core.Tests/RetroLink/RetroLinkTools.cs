using System.Diagnostics;
using ClassicMacIde.Core.RetroLink;
using ClassicMacIde.Core.Tests.Basic;

namespace ClassicMacIde.Core.Tests.RetroLink;

internal static class RetroLinkTools
{
    private static readonly Lazy<string?> HostAgentPath = new(BuildHostAgent);

    public static string RetroLinkFolder => Path.Combine(BasicTestTools.RepositoryRoot, "platforms", "retrolink");

    /// <summary>The reference agent of the C core, compiled for the PC, or null without GCC.</summary>
    public static string? HostAgent => HostAgentPath.Value;

    public static string Run(string program, string workingDirectory, params string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (Path.IsPathRooted(program))
        {
            // MinGW's compiler needs its own bin folder on the path.
            start.Environment["PATH"] = Path.GetDirectoryName(program) + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"{program} failed: {output}{error.Result}");
        return output + error.Result;
    }

    /// <summary>Starts the host agent; the session talks to it over its standard input and output.</summary>
    public static RetroLinkSession StartHostAgent(string fileDirectory, out Process process)
    {
        var start = new ProcessStartInfo(HostAgent!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        start.ArgumentList.Add(fileDirectory);
        var agent = Process.Start(start)!;
        process = agent;
        var stream = new DuplexStream(agent.StandardOutput.BaseStream, agent.StandardInput.BaseStream);
        return new RetroLinkSession(new StreamRetroLinkTransport(stream, "host agent", () =>
        {
            if (!agent.HasExited) agent.Kill();
            agent.Dispose();
        }));
    }

    private static string? BuildHostAgent()
    {
        if (BasicTestTools.Gcc is not { } gcc) return null;
        var folder = Directory.CreateTempSubdirectory("retrolink-host-").FullName;
        var output = Path.Combine(folder, "host_agent.exe");
        Run(gcc, RetroLinkFolder, "-std=c99", "-Wall", "-Wextra", "-Werror", "-Iinclude", "-o", output,
            Path.Combine("host", "host_agent.c"), Path.Combine("src", "retrolink.c"));
        Run(gcc, RetroLinkFolder, "-std=c89", "-Wall", "-Wextra", "-Wpedantic", "-Werror", "-Iinclude", "-c",
            Path.Combine("src", "retrolink.c"), "-o", Path.Combine(folder, "retrolink.o"));
        return output;
    }
}
