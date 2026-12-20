using System.Text;
using ClassicMacIde.Core;
using Xunit.Sdk;

namespace ClassicMacIde.Core.Tests;

/// <summary>
/// Debugs a built sample in MAME's Macintosh Plus through its gdb stub (see
/// docs/debug-architecture.md). Skipped unless MAME, gdb-multiarch and the
/// prepared ROM set and SCSI image are present.
/// </summary>
public static class MameDebugEnvironment
{
    private static readonly Lazy<string?> Reason = new(Probe);

    public static string? SkipReason => Reason.Value;

    private static string? Probe()
    {
        if (RetroToolchain.SkipReason is { } retro)
        {
            return retro;
        }

        var image = Path.Combine(GuestEmulator.RepoRoot(), "images", "scsi", "System7_0_1_scsi.hdv");
        if (!File.Exists(image))
        {
            return "Prepared SCSI image missing: run scripts/wsl/mame-prepare.py image ...";
        }

        var (code, _) = RetroToolchain.Bash(
            "command -v mame && command -v gdb-multiarch && test -f ~/mame/roms/macplus/342-0341-c.u6d", 60);
        return code == 0 || Environment.GetEnvironmentVariable("CMS_REQUIRE_EMULATOR") == "1"
            ? null
            : "MAME, gdb-multiarch or the macplus ROM set was not found in WSL.";
    }
}

public sealed class MameDebugFactAttribute : FactAttribute
{
    public MameDebugFactAttribute() => Skip = MameDebugEnvironment.SkipReason;
}

[Collection("Emulator")]
public class MameDebugTests
{
    [MameDebugFact]
    public void BreakpointInAHandlerHitsWithAnApplicationCallStack()
    {
        var root = GuestEmulator.RepoRoot();
        var projectPath = Path.Combine(root, "tutorial", "samples", "notepad", "Notepad.cmideproj");
        var widgets = ClassicMacWidgetCatalog.CreateRegistry();
        var project = ClassicMacProjectSerializer.Load(projectPath, widgets);
        var (built, buildOutput) = RetroCompileTests.Compile(
            project, Path.Combine(Path.GetDirectoryName(projectPath)!, "src"), "mame-debug");
        Assert.True(built, buildOutput);

        var work = Path.Combine(root, ".local-tools", "compile-tests", "mame-debug");
        var request = Path.Combine(work, "request.txt");
        File.WriteAllText(
            request,
            MacTestBridgeProtocol.SerializeRequest(MacGuestTestVerifier.CreateCommands(project.Controls, widgets)),
            Encoding.ASCII);

        var build = RetroToolchain.ToWslPath(Path.Combine(work, "build"));
        var (code, output) = RetroToolchain.Bash(
            "bash " + RetroToolchain.ToWslPath(Path.Combine(root, "scripts", "wsl", "mame-debug.sh")) + " " +
            RetroToolchain.ToWslPath(Path.Combine(root, "images", "scsi", "System7_0_1_scsi.hdv")) + " " +
            build + "/DesignerForm.dsk DesignerForm " + build + "/DesignerForm.code.bin.gdb NotepadSaveClick " +
            RetroToolchain.ToWslPath(request),
            timeoutSeconds: 400);

        Assert.Equal(0, code);
        Assert.Contains("Breakpoint 1, ", output, StringComparison.Ordinal);
        Assert.Contains("NotepadSaveClick", output, StringComparison.Ordinal);
        Assert.Contains("DispatchUserControlEvent", output, StringComparison.Ordinal);
        Assert.Contains("MacStudioRunForm", output, StringComparison.Ordinal);
    }
}
