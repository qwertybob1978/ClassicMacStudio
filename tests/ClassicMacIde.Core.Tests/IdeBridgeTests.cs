using System.Text.Json.Nodes;
using ClassicMacIde.Core;
using Xunit;

namespace ClassicMacIde.Core.Tests;

public sealed class IdeBridgeTests
{
    [Fact]
    public void ClientReceivesResultsAndErrorsFromTheServer()
    {
        var pipe = "cms-test-" + Guid.NewGuid().ToString("N");
        using var server = new IdeBridgeServer((op, args) => op switch
        {
            "echo" => Task.FromResult(new JsonObject { ["said"] = args["text"]?.GetValue<string>() }),
            "slow" => Task.Delay(100).ContinueWith(_ => new JsonObject { ["done"] = true }),
            _ => throw new IdeBridgeException("Unknown op '" + op + "'."),
        }, pipe);
        server.Start();

        var result = IdeBridge.Request("echo", new JsonObject { ["text"] = "héllo" }, pipe, 10_000);
        Assert.Equal("héllo", result["said"]!.GetValue<string>());
        Assert.True(IdeBridge.Request("slow", null, pipe, 10_000)["done"]!.GetValue<bool>());
        var error = Assert.Throws<IdeBridgeException>(() => IdeBridge.Request("nope", null, pipe, 10_000));
        Assert.Contains("Unknown op 'nope'", error.Message);
    }

    [Fact]
    public void ClientReportsAMissingIde()
    {
        var error = Assert.Throws<IdeBridgeException>(() => IdeBridge.Request("status", null, "cms-missing-" + Guid.NewGuid().ToString("N"), 1000));
        Assert.Contains("not running", error.Message);
    }

    [Fact]
    public void ServerHandlesSeveralRequestsInParallel()
    {
        var pipe = "cms-test-" + Guid.NewGuid().ToString("N");
        using var server = new IdeBridgeServer((op, args) => Task.FromResult(new JsonObject { ["n"] = args["n"]!.GetValue<int>() }), pipe);
        server.Start();
        var results = Enumerable.Range(0, 8).AsParallel()
            .Select(n => IdeBridge.Request("x", new JsonObject { ["n"] = n }, pipe, 10_000)["n"]!.GetValue<int>()).OrderBy(n => n).ToArray();
        Assert.Equal(Enumerable.Range(0, 8), results);
    }
}
