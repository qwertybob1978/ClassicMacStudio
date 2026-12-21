using ClassicMacIde.Core.Debug;

namespace ClassicMacIde.Core.Tests.Debug;

/// <summary>Transcript-driven fake gdb: a handler maps each command to output lines.</summary>
internal sealed class FakeGdbTransport(Func<string, string[]> handler) : IGdbMiTransport
{
    public List<string> Commands { get; } = new();
    public event Action<string>? LineReceived;

    public void WriteLine(string line)
    {
        var i = 0;
        while (i < line.Length && char.IsAsciiDigit(line[i])) i++;
        var token = line[..i];
        var cmd = line[i..];
        Commands.Add(cmd);
        foreach (var o in handler(cmd))
        {
            LineReceived?.Invoke(o.StartsWith('^') ? token + o : o);
        }
        LineReceived?.Invoke("(gdb)");
    }

    public void Emit(string line) => LineReceived?.Invoke(line);
    public void Dispose() { }
}

public class GdbMiTests
{
    [Fact]
    public void ParsesResultWithNestedTuplesAndLists()
    {
        var r = GdbMiParser.ParseLine(
            "12^done,bkpt={number=\"1\",type=\"breakpoint\",file=\"a.c\",line=\"7\"},list=[\"a\",\"b\"]");
        Assert.Equal(GdbMiRecordKind.Result, r.Kind);
        Assert.Equal(12, r.Token);
        Assert.Equal("done", r.Class);
        Assert.Equal("7", r["bkpt"]!.GetString("line"));
        Assert.Equal(new[] { "a", "b" }, r["list"]!.Items.Select(i => i.AsString));
    }

    [Fact]
    public void ParsesKeyValueListsAndEscapes()
    {
        var r = GdbMiParser.ParseLine(
            "*stopped,reason=\"end-stepping-range\",frame={func=\"main\",args=[{name=\"a\",value=\"\\\"x\\\"\"}]}");
        Assert.Equal(GdbMiRecordKind.ExecAsync, r.Kind);
        var arg = r["frame"]!["args"]!.Items[0];
        Assert.Equal("\"x\"", arg.GetString("value"));
        var l = GdbMiParser.ParseValue("[frame={level=\"0\"},frame={level=\"1\"}]");
        Assert.Equal("1", l.Items[1]["frame"]!.GetString("level"));
    }

    [Fact]
    public void ParsesStreamsPromptAndOctalEscapes()
    {
        var s = GdbMiParser.ParseLine("~\"hi\\n\\101\"");
        Assert.Equal(GdbMiRecordKind.ConsoleStream, s.Kind);
        Assert.Equal("hi\nA", s.Text);
        Assert.Equal(GdbMiRecordKind.Prompt, GdbMiParser.ParseLine("(gdb) ").Kind);
        Assert.Equal("error", GdbMiParser.ParseLine("3^error,msg=\"no\"").Class);
        Assert.Equal("running", GdbMiParser.ParseLine("*running,thread-id=\"all\"").Class);
    }

    private static GdbMiSession Make(out FakeGdbTransport t, Func<string, string[]> h)
    {
        t = new FakeGdbTransport(h);
        return new GdbMiSession(t);
    }

    [Fact]
    public async Task InsertsBreakpointAndReportsStop()
    {
        using var s = Make(out var t, c => c.StartsWith("-break-insert")
            ? new[] { "^done,bkpt={number=\"2\",enabled=\"y\",func=\"main\",fullname=\"/p/a.c\",line=\"9\",cond=\"i>1\",times=\"0\"}" }
            : c == "-exec-continue"
                ? new[] { "^running", "*running,thread-id=\"all\"",
                    "*stopped,reason=\"breakpoint-hit\",bkptno=\"2\",frame={level=\"0\",addr=\"0x10\",func=\"main\",fullname=\"/p/a.c\",line=\"9\"}" }
                : new[] { "^done" });
        GdbStopEvent? stop = null;
        s.Stopped += e => stop = e;

        var bp = await s.InsertBreakpointAsync("a.c:9", "i>1");
        await s.ContinueAsync();

        Assert.Equal(2, bp.Number);
        Assert.Equal("i>1", bp.Condition);
        Assert.Contains("-break-insert -c \"i>1\" a.c:9", t.Commands);
        Assert.Equal("breakpoint-hit", stop!.Reason);
        Assert.Equal(2, stop.BreakpointNumber);
        Assert.Equal(9, stop.Frame!.Line);
        Assert.False(s.IsRunning);
    }

    [Fact]
    public async Task ErrorResultThrows()
    {
        using var s = Make(out _, _ => new[] { "^error,msg=\"No symbol \\\"zz\\\"\"" });
        var ex = await Assert.ThrowsAsync<GdbMiException>(() => s.EvaluateAsync("zz"));
        Assert.Contains("No symbol \"zz\"", ex.Message);
    }

    [Fact]
    public async Task ReadsStackLocalsRegistersMemory()
    {
        using var s = Make(out _, c => c switch
        {
            "-stack-list-frames" => new[] { "^done,stack=[frame={level=\"0\",func=\"f\",line=\"3\"},frame={level=\"1\",func=\"main\",line=\"8\"}]" },
            "-stack-list-variables --simple-values" => new[] { "^done,variables=[{name=\"x\",type=\"int\",value=\"5\"}]" },
            "-data-list-register-names" => new[] { "^done,register-names=[\"d0\",\"d1\"]" },
            "-data-list-register-values x" => new[] { "^done,register-values=[{number=\"0\",value=\"0x1\"},{number=\"1\",value=\"0xff\"}]" },
            _ when c.StartsWith("-data-read-memory-bytes") => new[] { "^done,memory=[{begin=\"0x0\",offset=\"0x0\",end=\"0x4\",contents=\"deadbeef\"}]" },
            _ when c.StartsWith("-data-evaluate-expression") => new[] { "^done,value=\"42\"" },
            _ => new[] { "^done" },
        });

        var frames = await s.ListFramesAsync();
        Assert.Equal(new[] { "f", "main" }, frames.Select(f => f.Function));
        Assert.Equal("5", (await s.ListLocalsAsync())[0].Value);
        var regs = await s.ReadRegistersAsync();
        Assert.Equal(("d1", "0xff"), (regs[1].Name, regs[1].Value));
        Assert.Equal(new byte[] { 0xde, 0xad, 0xbe, 0xef }, await s.ReadMemoryAsync("0", 4));
        Assert.Equal("42", await s.EvaluateAsync("a+b"));
    }

    [Fact]
    public async Task StreamsAndAsyncRecordsSurface()
    {
        using var s = Make(out var t, _ => new[] { "^done" });
        var streams = new List<string?>();
        var asyncs = new List<string>();
        s.StreamRecord += r => streams.Add(r.Text);
        s.AsyncRecord += r => asyncs.Add(r.Class);
        t.Emit("~\"Reading symbols\\n\"");
        t.Emit("=thread-created,id=\"1\"");
        t.Emit("*stopped,reason=\"exited\",exit-code=\"01\"");
        await s.InterruptAsync();
        Assert.Equal("Reading symbols\n", streams[0]);
        Assert.Equal(new[] { "thread-created", "stopped" }, asyncs);
    }
}
