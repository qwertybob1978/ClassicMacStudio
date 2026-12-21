using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class DesignerHistoryTests
{
    private static DesignerSnapshot Snapshot(
        string title = "Form",
        params DesignerControl[] controls) =>
        new(title, "MainForm", new MacFormProperties(), controls, []);

    private static DesignerControl Button(string id, double x = 10) =>
        new(id, "button", "OK", x, 10, 80, 24);

    [Fact]
    public void UndoAndRedoWalkThroughRecordedStates()
    {
        var history = new DesignerHistory(Snapshot());
        history.Record(Snapshot(controls: Button("a")));
        history.Record(Snapshot(controls: [Button("a"), Button("b")]));

        Assert.True(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Single(history.Undo().Controls);
        Assert.Empty(history.Undo().Controls);
        Assert.False(history.CanUndo);
        Assert.True(history.CanRedo);
        Assert.Equal(2, history.Redo().Controls.Count + 1);
        Assert.Equal(2, history.Redo().Controls.Count);
        Assert.False(history.CanRedo);
    }

    [Fact]
    public void RecordingAnEquivalentStateIsIgnored()
    {
        var history = new DesignerHistory(Snapshot(controls: Button("a")));

        var recorded = history.Record(Snapshot(controls: Button("a")));

        Assert.False(recorded);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void RecordingAfterUndoDropsTheRedoBranch()
    {
        var history = new DesignerHistory(Snapshot());
        history.Record(Snapshot(controls: Button("a")));
        history.Undo();
        history.Record(Snapshot(controls: Button("z")));

        Assert.False(history.CanRedo);
        Assert.Equal("z", history.Current.Controls[0].Id);
    }

    [Fact]
    public void EditsWithTheSameKeyInsideTheWindowCoalesce()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var history = new DesignerHistory(
            Snapshot(controls: Button("a", 0)),
            coalesceWindow: TimeSpan.FromSeconds(1),
            clock: () => now);

        history.Record(Snapshot(controls: Button("a", 1)), "move:a");
        now = now.AddMilliseconds(200);
        history.Record(Snapshot(controls: Button("a", 2)), "move:a");
        now = now.AddMilliseconds(200);
        history.Record(Snapshot(controls: Button("a", 3)), "move:a");

        Assert.Equal(3, history.Current.Controls[0].X);
        Assert.Equal(0, history.Undo().Controls[0].X);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void EditsOutsideTheWindowOrWithAnotherKeyDoNotCoalesce()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var history = new DesignerHistory(
            Snapshot(controls: Button("a", 0)),
            coalesceWindow: TimeSpan.FromSeconds(1),
            clock: () => now);

        history.Record(Snapshot(controls: Button("a", 1)), "move:a");
        now = now.AddSeconds(5);
        history.Record(Snapshot(controls: Button("a", 2)), "move:a");
        history.Record(Snapshot(controls: Button("a", 3)), "resize:a");

        Assert.Equal(2, history.Undo().Controls[0].X + 0);
        Assert.Equal(1, history.Undo().Controls[0].X);
    }

    [Fact]
    public void CapacityDropsTheOldestState()
    {
        var history = new DesignerHistory(Snapshot(controls: Button("a", 0)), capacity: 3);
        for (var i = 1; i <= 5; i++)
        {
            history.Record(Snapshot(controls: Button("a", i)));
        }

        Assert.Equal(4, history.Undo().Controls[0].X);
        Assert.Equal(3, history.Undo().Controls[0].X);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void ComponentAndFormChangesAreTracked()
    {
        var history = new DesignerHistory(Snapshot());
        var component = new DesignerNonVisualComponent("SerialPort1", "serial-port");
        history.Record(new DesignerSnapshot(
            "Form", "MainForm", new MacFormProperties(), [], [component]));
        history.Record(new DesignerSnapshot(
            "Renamed", "MainForm", new MacFormProperties(), [], [component]));

        Assert.Equal("Form", history.Undo().FormTitle);
        Assert.Empty(history.Undo().Components);
    }

    [Fact]
    public void ResetStartsFreshHistory()
    {
        var history = new DesignerHistory(Snapshot());
        history.Record(Snapshot(controls: Button("a")));

        history.Reset(Snapshot("Other"));

        Assert.False(history.CanUndo);
        Assert.False(history.CanRedo);
        Assert.Equal("Other", history.Current.FormTitle);
    }
}
