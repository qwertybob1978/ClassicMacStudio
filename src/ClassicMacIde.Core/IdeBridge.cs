using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ClassicMacIde.Core;

/// <summary>
/// A local named-pipe bridge between the running IDE and tools such as the MCP server (plan item A0).
/// One JSON request per line (<c>{"op":"status","args":{}}</c>), one JSON response per line
/// (<c>{"ok":true,"result":{...}}</c> or <c>{"ok":false,"error":"..."}</c>).
/// </summary>
public static class IdeBridge
{
    public const string DefaultPipeName = "ClassicMacStudio.Bridge";

    /// <summary>Sends one request and returns the result object; throws <see cref="IdeBridgeException"/> on any failure.</summary>
    public static JsonObject Request(string op, JsonObject? args = null, string pipeName = DefaultPipeName, int timeoutMilliseconds = 600_000)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut);
            client.Connect(10_000);
            var encoding = new UTF8Encoding(false);
            using var writer = new StreamWriter(client, encoding, leaveOpen: true) { AutoFlush = true };
            using var reader = new StreamReader(client, encoding, leaveOpen: true);
            writer.WriteLine(new JsonObject { ["op"] = op, ["args"] = args?.DeepClone() ?? new JsonObject() }.ToJsonString());
            var task = reader.ReadLineAsync();
            if (!task.Wait(timeoutMilliseconds) || task.Result is not { } line)
            {
                throw new IdeBridgeException("The IDE did not answer in time.");
            }

            var response = JsonNode.Parse(line)?.AsObject() ?? throw new IdeBridgeException("The IDE sent an empty answer.");
            return response["ok"]?.GetValue<bool>() == true
                ? response["result"]?.AsObject() ?? new JsonObject()
                : throw new IdeBridgeException(response["error"]?.GetValue<string>() ?? "The IDE refused the request.");
        }
        catch (Exception error) when (error is TimeoutException or IOException or JsonException or InvalidOperationException)
        {
            throw new IdeBridgeException("The IDE is not running or does not accept bridge connections: " + error.Message);
        }
    }
}

public sealed class IdeBridgeException(string message) : Exception(message);

/// <summary>Serves bridge requests on a named pipe until disposed; <paramref name="handler"/> runs once per request.</summary>
public sealed class IdeBridgeServer : IDisposable
{
    private readonly string _pipeName;
    private readonly Func<string, JsonObject, Task<JsonObject>> _handler;
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;

    public IdeBridgeServer(Func<string, JsonObject, Task<JsonObject>> handler, string pipeName = IdeBridge.DefaultPipeName)
    {
        _handler = handler;
        _pipeName = pipeName;
    }

    public void Start()
    {
        if (_loop is not null)
        {
            return;
        }

        // Create the first pipe instance synchronously so clients can connect as soon as Start returns,
        // even when the thread pool is busy.
        var first = CreateInstance();
        _loop = Task.Run(() => AcceptLoopAsync(first));
    }

    private NamedPipeServerStream CreateInstance() =>
        new(_pipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private async Task AcceptLoopAsync(NamedPipeServerStream? pipe)
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                pipe ??= CreateInstance();
                await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                var connected = pipe;
                // Listen again before serving, so a burst of clients never finds no free instance.
                pipe = CreateInstance();
                _ = Task.Run(() => ServeAsync(connected));
            }
            catch (OperationCanceledException)
            {
                pipe?.Dispose();
                return;
            }
            catch (IOException)
            {
                pipe?.Dispose();
                pipe = null;
                await Task.Delay(200).ConfigureAwait(false);
            }
        }

        pipe?.Dispose();
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        using (pipe)
        {
            try
            {
                var encoding = new UTF8Encoding(false);
                using var reader = new StreamReader(pipe, encoding, leaveOpen: true);
                using var writer = new StreamWriter(pipe, encoding, leaveOpen: true) { AutoFlush = true };
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                {
                    return;
                }

                JsonObject response;
                try
                {
                    var request = JsonNode.Parse(line)?.AsObject() ?? throw new JsonException("Empty request.");
                    var op = request["op"]?.GetValue<string>() ?? throw new JsonException("Missing op.");
                    var result = await _handler(op, request["args"]?.AsObject() ?? new JsonObject()).ConfigureAwait(false);
                    response = new JsonObject { ["ok"] = true, ["result"] = result };
                }
                catch (Exception error) when (error is JsonException or InvalidOperationException or IdeBridgeException or InvalidCastException)
                {
                    response = new JsonObject { ["ok"] = false, ["error"] = error.Message };
                }

                await writer.WriteLineAsync(response.ToJsonString()).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // The client went away.
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }
}
