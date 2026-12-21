using System.Diagnostics;
using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

[Collection("Emulator")]
public class MacGuestScenarioTests
{
    [Fact]
    public void ScenarioRoundTripsThroughJson()
    {
        var scenario = new MacGuestScenario("Counter", new MacScenarioStep[]
        {
            new() { Click = "CounterButton" },
            new() { Wait = 30 },
            new() { Menu = [129, 1] },
            new() { ExpectText = new("CounterLabel", "Clicked 1 time") },
        });

        var parsed = MacGuestScenario.Parse(scenario.ToJson());

        Assert.Equal("Counter", parsed.Name);
        Assert.Equal(4, parsed.Steps.Count);
        Assert.Equal("Clicked 1 time", parsed.Steps[3].ExpectText!.Value);
    }

    [Fact]
    public void StepsBecomeBridgeCommandsAndExpectedTexts()
    {
        var (commands, texts) = MacGuestScenario.Parse(
            """
            { "name": "x", "steps": [
              { "click": "Go" },
              { "expectText": { "control": "Out", "equals": "done" } },
              { "wait": 12 },
              { "menu": [130, 4] } ] }
            """).ToCommands();

        Assert.Equal(
            [MacTestCommandKind.QueryForm, MacTestCommandKind.ClickControl, MacTestCommandKind.GetText,
             MacTestCommandKind.Wait, MacTestCommandKind.Menu, MacTestCommandKind.Quit],
            commands.Select(c => c.Kind));
        Assert.Equal(["done"], texts);
        var request = MacTestBridgeProtocol.SerializeRequest(commands);
        Assert.Contains("GET_TEXT|Out", request, StringComparison.Ordinal);
        Assert.Contains("WAIT|12", request, StringComparison.Ordinal);
        Assert.Contains("MENU|130|4", request, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "name": "", "steps": [ { "click": "A" } ] }""")]
    [InlineData("""{ "name": "x", "steps": [] }""")]
    [InlineData("""{ "name": "x", "steps": [ { "click": "A", "wait": 3 } ] }""")]
    [InlineData("""{ "name": "x", "steps": [ { } ] }""")]
    [InlineData("""{ "name": "x", "steps": [ { "click": "1bad" } ] }""")]
    [InlineData("""{ "name": "x", "steps": [ { "wait": 0 } ] }""")]
    [InlineData("""{ "name": "x", "steps": [ { "menu": [1] } ] }""")]
    public void InvalidScenariosAreRejected(string json) =>
        Assert.Throws<FormatException>(() => MacGuestScenario.Parse(json));

    [Fact]
    public void DefaultScenarioClicksEveryInteractiveControl()
    {
        var widgets = ClassicMacWidgetCatalog.CreateRegistry();
        var controls = new[]
        {
            widgets.CreateControl("Label", "static-text", 1, 1),
            widgets.CreateControl("Go", "button", 1, 20),
        };

        var scenario = MacGuestScenario.CreateDefault("Default", controls, widgets);

        Assert.Equal(["Go"], scenario.Steps.Select(step => step.Click));
    }

    [Fact]
    public void JUnitReportMarksFailuresAndEscapesText()
    {
        var results = new[]
        {
            new MacGuestTestResult("ok", [], TimeSpan.FromSeconds(2), string.Empty, null),
            new MacGuestTestResult("bad <one>", ["expected 'a' & got \"b\""], TimeSpan.FromSeconds(1), string.Empty, null),
        };

        var xml = MacGuestTestRunner.ToJUnitXml("Suite", results);

        Assert.Contains("tests=\"2\" failures=\"1\"", xml, StringComparison.Ordinal);
        Assert.Contains("bad &lt;one&gt;", xml, StringComparison.Ordinal);
        Assert.Contains("&amp;", xml, StringComparison.Ordinal);
        System.Xml.Linq.XDocument.Parse(xml);
    }

    [EmulatorFact]
    public void CliRunsScenarioFilesAndReportsPassAndFail()
    {
        var root = GuestEmulator.RepoRoot();
        var projectDirectory = Path.Combine(root, ".local-tools", "cli-tests", "counter");
        if (Directory.Exists(projectDirectory))
        {
            Directory.Delete(projectDirectory, recursive: true);
        }

        var profile = MacTargetProfiles.All.Single(p => p.Id == GuestEmulator.ProfileId);
        var project = MacProjectTemplates.WriteProject(
            MacProjectTemplates.Get("counter").Create("Counter", profile),
            Path.Combine(projectDirectory, "Counter.cmideproj"));
        var scenarios = Path.Combine(projectDirectory, "scenarios");
        Directory.CreateDirectory(scenarios);
        File.WriteAllText(Path.Combine(scenarios, "ok.scenario.json"),
            """
            { "name": "counts clicks", "steps": [
              { "click": "CounterButton" }, { "click": "CounterButton" },
              { "expectText": { "control": "CounterLabel", "equals": "Clicked 2 times" } } ] }
            """);
        File.WriteAllText(Path.Combine(scenarios, "wrong.scenario.json"),
            """
            { "name": "wrong expectation", "steps": [
              { "click": "CounterButton" },
              { "expectText": { "control": "CounterLabel", "equals": "Clicked 5 times" } } ] }
            """);
        var junit = Path.Combine(projectDirectory, "report.xml");

        var cli = Path.Combine(AppContext.BaseDirectory, "cms-test.dll");
        var info = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[] { cli, "run", project, "--junit", junit, "--workspace", root })
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();

        Assert.True(process.ExitCode == 1, output);
        Assert.Contains("PASS", output, StringComparison.Ordinal);
        Assert.Contains("FAIL", output, StringComparison.Ordinal);
        var xml = File.ReadAllText(junit);
        Assert.Contains("tests=\"2\" failures=\"1\"", xml, StringComparison.Ordinal);
        Assert.Contains("Clicked 5 times", xml, StringComparison.Ordinal);
    }
}
