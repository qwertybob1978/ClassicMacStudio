using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace ClassicMacIde.Core.Debug;

/// <summary>Line transport to a gdb running with --interpreter=mi3.</summary>
public interface IGdbMiTransport : IDisposable
{
    event Action<string>? LineReceived;
    void WriteLine(string line);
}

/// <summary>Launches a real gdb process and exposes its stdin/stdout as lines.</summary>
public sealed class GdbProcessTransport : IGdbMiTransport
{
    private readonly Process _process;

    public event Action<string>? LineReceived;

    public GdbProcessTransport(string gdbPath, string? workingDirectory = null,
        IEnumerable<string>? extraArguments = null)
    {
        var psi = new ProcessStartInfo(gdbPath)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
        };
        psi.ArgumentList.Add("--interpreter=mi3");
        psi.ArgumentList.Add("--quiet");
        foreach (var a in extraArguments ?? Array.Empty<string>()) psi.ArgumentList.Add(a);
        _process = new Process { StartInfo = psi };
        _process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null) LineReceived?.Invoke(e.Data);
        };
        _process.Start();
        _process.BeginOutputReadLine();
    }

    public void WriteLine(string line)
    {
        _process.StandardInput.WriteLine(line);
        _process.StandardInput.Flush();
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited) _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
        }
        _process.Dispose();
    }
}

public sealed class GdbMiException(string message, string command) : Exception(message)
{
    public string Command { get; } = command;
}

public sealed record GdbBreakpoint(int Number, string? File, int? Line, string? Function,
    string? Address, bool Enabled, int Hits, string? Condition);

public sealed record GdbFrame(int Level, string? Address, string? Function,
    string? File, int? Line);

public sealed record GdbVariable(string Name, string? Value, string? Type);

public sealed record GdbRegister(int Number, string Name, string? Value);

public sealed record GdbStopEvent(string Reason, int? BreakpointNumber, GdbFrame? Frame,
    string? ThreadId, bool Exited, string? ExitCode);

/// <summary>Drives gdb over GDB/MI: commands are tokenized and awaited, async and
/// stream records are surfaced as events.</summary>
public sealed class GdbMiSession : IDisposable
{
    private readonly IGdbMiTransport _transport;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<GdbMiRecord>> _pending = new();
    private long _nextToken;

    public event Action<GdbMiRecord>? AsyncRecord;
    public event Action<GdbMiRecord>? StreamRecord;
    public event Action<GdbStopEvent>? Stopped;
    public event Action<GdbMiRecord>? Running;

    public bool IsRunning { get; private set; }

    public GdbMiSession(IGdbMiTransport transport)
    {
        _transport = transport;
        _transport.LineReceived += OnLine;
    }

    public void Dispose()
    {
        _transport.LineReceived -= OnLine;
        foreach (var p in _pending.Values) p.TrySetCanceled();
        _transport.Dispose();
    }

    private void OnLine(string line)
    {
        GdbMiRecord rec;
        try
        {
            rec = GdbMiParser.ParseLine(line);
        }
        catch (FormatException)
        {
            return;
        }

        switch (rec.Kind)
        {
            case GdbMiRecordKind.Result:
                if (rec.Token is { } t && _pending.TryRemove(t, out var tcs))
                {
                    tcs.TrySetResult(rec);
                }
                break;
            case GdbMiRecordKind.ConsoleStream:
            case GdbMiRecordKind.TargetStream:
            case GdbMiRecordKind.LogStream:
                StreamRecord?.Invoke(rec);
                break;
            case GdbMiRecordKind.ExecAsync:
                if (rec.Class == "running")
                {
                    IsRunning = true;
                    Running?.Invoke(rec);
                }
                else if (rec.Class == "stopped")
                {
                    IsRunning = false;
                    Stopped?.Invoke(ToStopEvent(rec));
                }
                AsyncRecord?.Invoke(rec);
                break;
            case GdbMiRecordKind.StatusAsync:
            case GdbMiRecordKind.NotifyAsync:
                AsyncRecord?.Invoke(rec);
                break;
        }
    }

    /// <summary>Sends a raw MI command and returns its result record. Throws on ^error.</summary>
    public async Task<GdbMiRecord> ExecuteAsync(string command,
        CancellationToken cancellationToken = default)
    {
        var token = Interlocked.Increment(ref _nextToken);
        var tcs = new TaskCompletionSource<GdbMiRecord>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[token] = tcs;
        using var reg = cancellationToken.Register(() =>
        {
            _pending.TryRemove(token, out _);
            tcs.TrySetCanceled(cancellationToken);
        });
        _transport.WriteLine(token.ToString(CultureInfo.InvariantCulture) + command);
        var rec = await tcs.Task.ConfigureAwait(false);
        if (rec.Class == "error")
        {
            throw new GdbMiException(rec.Results.GetString("msg") ?? "gdb error", command);
        }
        return rec;
    }

    public static string Quote(string text) =>
        "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    public Task FileExecAndSymbolsAsync(string path) =>
        ExecuteAsync("-file-exec-and-symbols " + Quote(path));

    public Task TargetRemoteAsync(string hostPort) =>
        ExecuteAsync("-target-select remote " + hostPort);

    public Task AddSymbolFileAsync(string path, ulong textAddress) =>
        ExecuteAsync($"-interpreter-exec console {Quote($"add-symbol-file {path} 0x{textAddress:x}")}");

    public async Task<GdbBreakpoint> InsertBreakpointAsync(string location,
        string? condition = null, bool temporary = false)
    {
        var cmd = "-break-insert" + (temporary ? " -t" : "")
            + (condition is null ? "" : " -c " + Quote(condition))
            + " " + location;
        var rec = await ExecuteAsync(cmd).ConfigureAwait(false);
        return ToBreakpoint(rec["bkpt"] ?? throw new GdbMiException("No bkpt in reply", cmd));
    }

    public Task DeleteBreakpointAsync(int number) =>
        ExecuteAsync("-break-delete " + number.ToString(CultureInfo.InvariantCulture));

    public Task SetBreakpointEnabledAsync(int number, bool enabled) =>
        ExecuteAsync((enabled ? "-break-enable " : "-break-disable ")
            + number.ToString(CultureInfo.InvariantCulture));

    public Task ContinueAsync() => ExecuteAsync("-exec-continue");
    public Task NextAsync() => ExecuteAsync("-exec-next");
    public Task StepAsync() => ExecuteAsync("-exec-step");
    public Task FinishAsync() => ExecuteAsync("-exec-finish");
    public Task InterruptAsync() => ExecuteAsync("-exec-interrupt");

    public async Task<IReadOnlyList<GdbFrame>> ListFramesAsync()
    {
        var rec = await ExecuteAsync("-stack-list-frames").ConfigureAwait(false);
        return (rec["stack"]?.Items ?? Array.Empty<GdbMiValue>())
            .Select(f => ToFrame(f["frame"] ?? f)!).ToList();
    }

    public async Task<IReadOnlyList<GdbVariable>> ListLocalsAsync()
    {
        var rec = await ExecuteAsync("-stack-list-variables --simple-values")
            .ConfigureAwait(false);
        return (rec["variables"]?.Items ?? Array.Empty<GdbMiValue>())
            .Select(v => new GdbVariable(v.GetString("name") ?? "", v.GetString("value"),
                v.GetString("type"))).ToList();
    }

    public async Task<IReadOnlyList<GdbRegister>> ReadRegistersAsync()
    {
        var names = (await ExecuteAsync("-data-list-register-names").ConfigureAwait(false))
            ["register-names"]?.Items.Select(i => i.AsString ?? "").ToList() ?? new();
        var rec = await ExecuteAsync("-data-list-register-values x").ConfigureAwait(false);
        var result = new List<GdbRegister>();
        foreach (var r in rec["register-values"]?.Items ?? Array.Empty<GdbMiValue>())
        {
            if (!int.TryParse(r.GetString("number"), CultureInfo.InvariantCulture, out var n))
            {
                continue;
            }
            result.Add(new GdbRegister(n, n < names.Count ? names[n] : "r" + n,
                r.GetString("value")));
        }
        return result;
    }

    public async Task<byte[]> ReadMemoryAsync(string address, int count)
    {
        var rec = await ExecuteAsync(
            $"-data-read-memory-bytes {address} {count.ToString(CultureInfo.InvariantCulture)}")
            .ConfigureAwait(false);
        var hex = rec["memory"]?.Items.FirstOrDefault()?.GetString("contents") ?? "";
        return Convert.FromHexString(hex);
    }

    public async Task<string?> EvaluateAsync(string expression)
    {
        var rec = await ExecuteAsync("-data-evaluate-expression " + Quote(expression))
            .ConfigureAwait(false);
        return rec.Results.GetString("value");
    }

    public static GdbBreakpoint ToBreakpoint(GdbMiValue b) => new(
        int.Parse(b.GetString("number") ?? "0", CultureInfo.InvariantCulture),
        b.GetString("fullname") ?? b.GetString("file"),
        int.TryParse(b.GetString("line"), CultureInfo.InvariantCulture, out var l) ? l : null,
        b.GetString("func"),
        b.GetString("addr"),
        b.GetString("enabled") != "n",
        int.TryParse(b.GetString("times"), CultureInfo.InvariantCulture, out var h) ? h : 0,
        b.GetString("cond"));

    public static GdbFrame? ToFrame(GdbMiValue? f) => f is null ? null : new(
        int.TryParse(f.GetString("level"), CultureInfo.InvariantCulture, out var lv) ? lv : 0,
        f.GetString("addr"),
        f.GetString("func"),
        f.GetString("fullname") ?? f.GetString("file"),
        int.TryParse(f.GetString("line"), CultureInfo.InvariantCulture, out var ln) ? ln : null);

    public static GdbStopEvent ToStopEvent(GdbMiRecord rec)
    {
        var reason = rec.Results.GetString("reason") ?? "";
        return new GdbStopEvent(
            reason,
            int.TryParse(rec.Results.GetString("bkptno"), CultureInfo.InvariantCulture,
                out var bn) ? bn : null,
            ToFrame(rec["frame"]),
            rec.Results.GetString("thread-id"),
            reason.StartsWith("exited", StringComparison.Ordinal),
            rec.Results.GetString("exit-code"));
    }
}
