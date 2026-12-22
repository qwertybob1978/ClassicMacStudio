using System.Diagnostics;
using ClassicMacIde.Core.Platforms;
using ClassicMacIde.Core.Platforms.Emulators;
using ClassicMacIde.Core.Platforms.Source;
using ClassicMacIde.Core.Platforms.Toolchains;

namespace ClassicMacIde.Core.Tests.Games;

/// <summary>
/// Not a unit test: with CMS_LIVE_GAMES=&lt;platform&gt;:&lt;template&gt;[,...] and CMS_REPO_ROOT (the folder with .local-tools)
/// it creates each example workspace exactly as the New Project wizard does, runs the build steps of
/// <see cref="SourceBuildPlan.Create"/> and writes the emulator launch command (from the runner the IDE would use)
/// to launch.txt in the workspace, so the result can be started and photographed by hand.
/// CMS_LIVE_OUT is the folder for the workspaces.
/// </summary>
public sealed class LiveGameBuildTests
{
    [Fact]
    public void BuildsTheRequestedExampleGames()
    {
        if (Environment.GetEnvironmentVariable("CMS_LIVE_GAMES") is not { Length: > 0 } list ||
            Environment.GetEnvironmentVariable("CMS_REPO_ROOT") is not { Length: > 0 } repository ||
            Environment.GetEnvironmentVariable("CMS_LIVE_OUT") is not { Length: > 0 } output)
        {
            return;
        }

        foreach (var item in list.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split(':');
            var (platformId, templateId) = (parts[0], parts[1]);
            var platform = DesignerPlatforms.For(platformId);
            var profile = (parts.Length > 2 ? platform.TargetProfiles.First(candidate => candidate.Id == parts[2]) : null)
                ?? platform.TargetProfiles.First(candidate => PortableGameTemplate.GraphicsAvailable(platformId, candidate.Id));
            var directory = Path.Combine(output, platformId + "-" + templateId.Replace("+gfx", ""));
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
            var project = ExampleGames.Create(platformId, templateId, directory, profile.Id);
            var name = Path.GetFileNameWithoutExtension(project);
            var plan = SourceBuildPlan.Create(platformId, profile.Id, name, directory, repository);
            Assert.True(plan.CanBuild, string.Join("; ", plan.Missing));
            Directory.CreateDirectory(Path.Combine(directory, "build"));
            foreach (var copy in plan.Copies) File.Copy(copy.Source, copy.Destination, true);
            foreach (var file in plan.Files) File.WriteAllText(file.Path, file.Content);
            foreach (var step in plan.Steps)
            {
                var start = new ProcessStartInfo(step.FileName) { WorkingDirectory = step.WorkingDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = step.StdinFile is not null };
                foreach (var argument in step.Arguments) start.ArgumentList.Add(argument);
                foreach (var (key, value) in step.Environment ?? new Dictionary<string, string>()) start.Environment[key] = value;
                using var process = Process.Start(start)!;
                if (step.StdinFile is not null) { using (var input = File.OpenRead(step.StdinFile)) input.CopyTo(process.StandardInput.BaseStream); process.StandardInput.Close(); }
                var text = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.True(process.ExitCode == 0, Path.GetFileName(step.FileName) + " failed:\n" + text);
            }

            foreach (var action in plan.PostSteps ?? []) action();
            var runner = EmulatorRunners.All.First(candidate => candidate.PlatformId == plan.RunnerPlatformId && candidate.Supports(profile));
            var launch = runner.CreateLaunch(runner.Locate(repository)!, new EmulatorRunRequest(directory, plan.EmulatorPath, profile, plan.SystemDiskPath));
            File.WriteAllLines(Path.Combine(directory, "launch.txt"), [launch.FileName, launch.WorkingDirectory ?? "", .. launch.Arguments]);
        }
    }
}
