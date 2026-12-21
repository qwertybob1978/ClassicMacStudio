using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public sealed class ClassicMacProjectEditorTests
{
    private readonly ClassicMacProjectEditor _editor = new();

    private static ClassicMacProject Empty() => new("P", "mac-se-68k", "T", []);

    [Fact]
    public void AddsControlsWithGeneratedUniqueIds()
    {
        var (first, id1) = _editor.AddControl(Empty(), "button", 10, 10);
        var (second, id2) = _editor.AddControl(first, "button", 10, 50);

        Assert.NotEqual(id1, id2);
        Assert.Equal(2, second.Controls.Count);
    }

    [Fact]
    public void ChangesTextGeometryPropertyAndEvent()
    {
        var (project, id) = _editor.AddControl(Empty(), "button", 10, 10, "Save");
        project = _editor.SetControlText(project, id, "Store");
        project = _editor.SetControlGeometry(project, id, x: 30, width: 120);
        project = _editor.SetControlEvent(project, id, "OnClick", "OnStore");

        var control = project.Controls.Single();
        Assert.Equal("Store", control.Text);
        Assert.Equal(30, control.X);
        Assert.Equal(120, control.Width);
        Assert.Equal("OnStore", control.Events["OnClick"]);
        Assert.Empty(_editor.SetControlEvent(project, id, "OnClick", null).Controls.Single().Events);
    }

    [Fact]
    public void InvalidEditsAreRejectedAndLeaveTheProjectUnchanged()
    {
        var (project, id) = _editor.AddControl(Empty(), "button", 10, 10);

        Assert.Throws<ArgumentException>(() => _editor.SetControlGeometry(project, id, x: 99999));
        Assert.Throws<ArgumentException>(() => _editor.SetControlProperty(project, id, "nope", "1"));
        Assert.Throws<ArgumentException>(() => _editor.SetControlEvent(project, id, "OnClick", "bad name"));
        Assert.Throws<ArgumentException>(() => _editor.SetControlEvent(project, id, "nonexistent", "Go"));
        Assert.Throws<KeyNotFoundException>(() => _editor.RemoveControl(project, "missing"));
        Assert.Throws<KeyNotFoundException>(() => _editor.AddControl(project, "no-such-widget", 0, 0));
        Assert.Single(project.Controls);
    }

    [Fact]
    public void ComponentsAreAddedEditedAndRemoved()
    {
        var (project, id) = _editor.AddComponent(Empty(), "timer");
        project = _editor.SetComponentProperty(project, id, "intervalMs", "500");
        project = _editor.SetComponentEvent(project, id, "OnTimer", "OnTick");

        Assert.Equal("OnTick", project.Components.Single().Events["OnTimer"]);
        Assert.Empty(_editor.RemoveComponent(project, id).Components);
        Assert.Throws<ArgumentException>(() => _editor.SetComponentProperty(project, id, "bogus", "1"));
    }

    [Fact]
    public void FormTitleChangesAndPlatformIsKept()
    {
        var project = new ClassicMacProject("P", "mac-se-68k", "T", [], platformId: "mac");

        var changed = _editor.SetFormTitle(project, "New title");

        Assert.Equal("New title", changed.FormTitle);
        Assert.Equal("mac", changed.PlatformId);
    }
}
