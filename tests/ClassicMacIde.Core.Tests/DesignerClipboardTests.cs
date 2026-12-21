using ClassicMacIde.Core;

namespace ClassicMacIde.Core.Tests;

public class DesignerClipboardTests
{
    private readonly DesignerWidgetRegistry _registry =
        ClassicMacWidgetCatalog.CreateRegistry();

    private DesignerControl Button(string id, double x, double y, string? handler = null)
    {
        var control = _registry.CreateControl(id, "button", x, y);
        return handler is null ? control : control.WithEvent("OnClick", handler);
    }

    [Fact]
    public void PasteCreatesNewIdsKeepsHandlersAndShiftsByTheOffset()
    {
        var original = Button("button-1", 10, 10, "SaveClick");
        var payload = DesignerClipboard.Serialize([original]);

        var pasted = DesignerClipboard.Paste(
            payload, ["button-1"], 8, 400, 300, _registry);

        var copy = Assert.Single(pasted);
        Assert.Equal("button-2", copy.Id);
        Assert.Equal(18, copy.X);
        Assert.Equal(18, copy.Y);
        Assert.Equal(original.Width, copy.Width);
        Assert.Equal("SaveClick", copy.Events["OnClick"]);
        Assert.Equal(original.Text, copy.Text);
    }

    [Fact]
    public void PastingTwiceNeverReusesAnId()
    {
        var payload = DesignerClipboard.Serialize([Button("button-1", 0, 0)]);
        var ids = new List<string> { "button-1" };
        for (var i = 0; i < 3; i++)
        {
            ids.Add(DesignerClipboard.Paste(payload, ids, 8, 400, 300, _registry)[0].Id);
        }

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void GroupKeepsItsRelativeLayoutAndIsPulledBackInsideTheForm()
    {
        var a = Button("a-1", 300, 200);
        var b = Button("b-1", 340, 220);
        var payload = DesignerClipboard.Serialize([a, b]);

        var pasted = DesignerClipboard.Paste(payload, ["a-1", "b-1"], 50, 400, 300, _registry);

        Assert.All(pasted, control => Assert.True(control.FitsWithin(400, 300)));
        Assert.Equal(b.X - a.X, pasted[1].X - pasted[0].X);
        Assert.Equal(b.Y - a.Y, pasted[1].Y - pasted[0].Y);
    }

    [Fact]
    public void GroupLargerThanTheFormIsRejected()
    {
        var payload = DesignerClipboard.Serialize([Button("a-1", 0, 0)]);

        Assert.Throws<InvalidDataException>(() =>
            DesignerClipboard.Paste(payload, [], 8, 20, 20, _registry));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"format":"Other","version":1,"controls":[]}""")]
    public void ForeignClipboardTextIsNotAPayload(string text)
    {
        Assert.False(DesignerClipboard.IsPayload(text));
        Assert.Throws<InvalidDataException>(() =>
            DesignerClipboard.Paste(text, [], 8, 400, 300, _registry));
    }

    [Fact]
    public void RealPayloadIsRecognized() =>
        Assert.True(DesignerClipboard.IsPayload(
            DesignerClipboard.Serialize([Button("button-1", 0, 0)])));

    [Fact]
    public void UnknownWidgetTypeIsRejectedOnPaste()
    {
        var payload = DesignerClipboard.Serialize([Button("button-1", 0, 0)])
            .Replace("\"button\"", "\"nope\"", StringComparison.Ordinal);

        Assert.ThrowsAny<Exception>(() =>
            DesignerClipboard.Paste(payload, [], 8, 400, 300, _registry));
    }

    [Theory]
    [InlineData("button-1", new[] { "button-1" }, "button-2")]
    [InlineData("button-1", new[] { "button-1", "button-2", "BUTTON-3" }, "button-4")]
    [InlineData("SendButton", new[] { "SendButton" }, "SendButton2")]
    [InlineData("x9", new[] { "x9" }, "x10")]
    public void NextIdSkipsUsedIdsIgnoringCase(string baseId, string[] used, string expected) =>
        Assert.Equal(expected, DesignerClipboard.NextId(baseId, used));

    private static string[] Order(IEnumerable<DesignerControl> controls) =>
        controls.Select(c => c.Id).ToArray();

    private DesignerControl[] Five() =>
        new[] { "a", "b", "c", "d", "e" }.Select(id => Button(id, 0, 0)).ToArray();

    [Fact]
    public void ZOrderMovesKeepRelativeOrderOfTheSelection()
    {
        var five = Five();

        Assert.Equal(
            new[] { "b", "d", "e", "a", "c" },
            Order(DesignerZOrder.Move(five, ["a", "c"], ZOrderMove.BringToFront)));
        Assert.Equal(
            new[] { "a", "c", "b", "d", "e" },
            Order(DesignerZOrder.Move(five, ["a", "c"], ZOrderMove.SendToBack)));
        Assert.Equal(
            new[] { "b", "a", "d", "c", "e" },
            Order(DesignerZOrder.Move(five, ["a", "c"], ZOrderMove.Forward)));
        Assert.Equal(
            new[] { "a", "c", "b", "d", "e" },
            Order(DesignerZOrder.Move(five, ["a", "c"], ZOrderMove.Backward)));
    }

    [Fact]
    public void ForwardAtTheTopAndBackwardAtTheBottomChangeNothing()
    {
        var five = Five();

        Assert.Equal(
            Order(five), Order(DesignerZOrder.Move(five, ["e"], ZOrderMove.Forward)));
        Assert.Equal(
            Order(five), Order(DesignerZOrder.Move(five, ["a"], ZOrderMove.Backward)));
    }
}
