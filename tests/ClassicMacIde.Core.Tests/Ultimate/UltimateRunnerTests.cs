using System.Net;
using System.Text;
using ClassicMacIde.Core.Platforms.Ultimate;
using Xunit;

namespace ClassicMacIde.Core.Tests.Ultimate;

/// <summary>A small local HTTP server that plays the Ultimate's REST API and records what it was sent.</summary>
internal sealed class FakeUltimate : IDisposable
{
    public sealed record Call(string Method, string Path, string Query, string? Password, byte[] Body, string? ContentType);

    private readonly HttpListener _listener = new();
    private readonly Task _loop;

    public FakeUltimate(Func<Call, (int Status, string Body, int DelayMs)> handler)
    {
        for (var attempt = 0; ; attempt++)
        {
            Port = Random.Shared.Next(20000, 60000);
            try
            {
                _listener.Prefixes.Clear();
                _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
                _listener.Start();
                break;
            }
            catch (HttpListenerException) when (attempt < 20)
            {
            }
        }

        _loop = Task.Run(async () =>
        {
            while (_listener.IsListening)
            {
                HttpListenerContext context;
                try
                {
                    context = await _listener.GetContextAsync();
                }
                catch (Exception)
                {
                    return;
                }

                var request = context.Request;
                using var memory = new MemoryStream();
                await request.InputStream.CopyToAsync(memory);
                var call = new Call(request.HttpMethod, request.Url!.AbsolutePath, request.Url.Query, request.Headers["X-Password"], memory.ToArray(), request.ContentType);
                lock (Calls)
                {
                    Calls.Add(call);
                }

                var (status, body, delay) = handler(call);
                if (delay > 0)
                {
                    await Task.Delay(delay);
                }

                try
                {
                    context.Response.StatusCode = status;
                    var bytes = Encoding.UTF8.GetBytes(body);
                    context.Response.ContentType = "application/json";
                    await context.Response.OutputStream.WriteAsync(bytes);
                    context.Response.Close();
                }
                catch (Exception)
                {
                }
            }
        });
    }

    public int Port { get; }

    public List<Call> Calls { get; } = [];

    public string Address => $"127.0.0.1:{Port}";

    public void Dispose()
    {
        _listener.Close();
        try
        {
            _loop.Wait(2000);
        }
        catch (AggregateException)
        {
        }
    }
}

public sealed class UltimateRunnerTests
{
    private static (int, string, int) Ok(FakeUltimate.Call call) =>
        call.Path == "/v1/info"
            ? (200, "{\"product\":\"Ultimate 64\",\"firmware_version\":\"3.12\",\"fpga_version\":\"11F\",\"hostname\":\"u64\",\"unique_id\":\"ABC\",\"errors\":[]}", 0)
            : (200, "{\"errors\":[]}", 0);

    [Fact]
    public async Task TestConnectionReadsTheInfoWithGetAndThePasswordHeader()
    {
        using var server = new FakeUltimate(Ok);
        using var runner = new UltimateRunner(server.Address, "s3cret");
        var info = await runner.GetInfoAsync();
        Assert.Equal("Ultimate 64", info.Product);
        Assert.Equal("3.12", info.FirmwareVersion);
        Assert.Null(info.FirmwareWarning);
        var call = Assert.Single(server.Calls);
        Assert.Equal(("GET", "/v1/info", "s3cret"), (call.Method, call.Path, call.Password));
    }

    [Fact]
    public async Task OldFirmwareGetsAWarning()
    {
        using var server = new FakeUltimate(call => (200, "{\"product\":\"Ultimate 64\",\"firmware_version\":\"3.11\"}", 0));
        using var runner = new UltimateRunner(server.Address, null);
        var info = await runner.GetInfoAsync();
        Assert.Contains("3.12", info.FirmwareWarning);
        Assert.Null(server.Calls[0].Password);
        Assert.Null(new UltimateInfo("x", "3.12a", "", "", "").FirmwareWarning);
        Assert.NotNull(new UltimateInfo("x", "2.9", "", "", "").FirmwareWarning);
        Assert.Null(new UltimateInfo("x", "garbage", "", "", "").FirmwareWarning);
    }

    [Fact]
    public async Task RunPrgPostsTheProgramAsTheBody()
    {
        using var server = new FakeUltimate(Ok);
        using var runner = new UltimateRunner(server.Address, "pw");
        byte[] prg = [0x01, 0x08, 0x0B, 0x08, 0x0A, 0x00, 0x9E, 0x32, 0x30, 0x36, 0x31];
        await runner.RunPrgAsync(prg);
        var call = Assert.Single(server.Calls);
        Assert.Equal(("POST", "/v1/runners:run_prg", "pw"), (call.Method, call.Path, call.Password));
        Assert.Equal(prg, call.Body);
    }

    [Fact]
    public async Task RunCrtPostsTheCartridgeAndResetUsesPut()
    {
        using var server = new FakeUltimate(Ok);
        using var runner = new UltimateRunner(server.Address, "pw");
        await runner.RunCrtAsync([1, 2, 3]);
        await runner.ResetAsync();
        Assert.Equal(("POST", "/v1/runners:run_crt"), (server.Calls[0].Method, server.Calls[0].Path));
        Assert.Equal([1, 2, 3], server.Calls[0].Body);
        Assert.Equal(("PUT", "/v1/machine:reset", "pw"), (server.Calls[1].Method, server.Calls[1].Path, server.Calls[1].Password));
    }

    [Fact]
    public async Task ARefusedUploadFallsBackToThePutRouteWithAFilePath()
    {
        using var server = new FakeUltimate(call => call.Method == "POST" ? (405, "", 0) : (200, "{\"errors\":[]}", 0));
        var log = new List<string>();
        using var runner = new UltimateRunner(server.Address, "pw", log: log.Add);
        await runner.RunPrgAsync([1, 2], "/USB0/my game.prg");
        Assert.Equal(["POST", "PUT"], server.Calls.Select(call => call.Method).ToArray());
        Assert.Equal("/v1/runners:run_prg", server.Calls[1].Path);
        Assert.Contains("file=%2FUSB0%2Fmy%20game.prg", server.Calls[1].Query);
        Assert.Empty(server.Calls[1].Body);

        using var noFallback = new UltimateRunner(server.Address, "pw");
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => noFallback.RunPrgAsync([1]));
        Assert.Equal(UltimateErrorKind.NotFound, error.Kind);
    }

    [Fact]
    public async Task RunPrgFileUsesPutWithTheFileQuery()
    {
        using var server = new FakeUltimate(Ok);
        using var runner = new UltimateRunner(server.Address, null);
        await runner.RunPrgFileAsync("/Flash/game.prg");
        Assert.Equal(("PUT", "/v1/runners:run_prg"), (server.Calls[0].Method, server.Calls[0].Path));
        Assert.Contains("file=", server.Calls[0].Query);
    }

    [Fact]
    public async Task ConfigChangesUsePutWithTheValueQuery()
    {
        using var server = new FakeUltimate(Ok);
        using var runner = new UltimateRunner(server.Address, null);
        await runner.SetConfigAsync("U64 Specific Settings", "CPU Speed", "16");
        Assert.Equal("PUT", server.Calls[0].Method);
        Assert.Equal("/v1/configs/U64%20Specific%20Settings/CPU%20Speed", server.Calls[0].Path.Replace(" ", "%20"));
        Assert.Contains("value=16", server.Calls[0].Query);
    }

    [Fact]
    public async Task Status403MeansAWrongPasswordAndNamesNoSecret()
    {
        using var server = new FakeUltimate(call => (403, "forbidden", 0));
        using var runner = new UltimateRunner(server.Address, "hunter2");
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner.GetInfoAsync());
        Assert.Equal(UltimateErrorKind.Unauthorized, error.Kind);
        Assert.Contains("password", error.Message);
        Assert.DoesNotContain("hunter2", error.Message);
    }

    [Fact]
    public async Task ATimeoutIsReportedAsSuch()
    {
        using var server = new FakeUltimate(call => (200, "{}", 1500));
        using var runner = new UltimateRunner(server.Address, null, TimeSpan.FromMilliseconds(250));
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner.GetInfoAsync());
        Assert.Equal(UltimateErrorKind.Timeout, error.Kind);
        Assert.Contains("did not answer", error.Message);
    }

    [Fact]
    public async Task ADeadAddressIsReportedAsUnreachable()
    {
        int port;
        using (var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
        }

        using var runner = new UltimateRunner($"127.0.0.1:{port}", null, TimeSpan.FromSeconds(30));
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner.GetInfoAsync());
        Assert.Equal(UltimateErrorKind.Unreachable, error.Kind);
    }

    [Fact]
    public async Task DeviceErrorsInTheReplyAndServerErrorsAreFailures()
    {
        using var failing = new FakeUltimate(call => (200, "{\"errors\":[\"Cannot read file\"]}", 0));
        using var runner = new UltimateRunner(failing.Address, null);
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner.RunPrgAsync([1]));
        Assert.Equal(UltimateErrorKind.DeviceError, error.Kind);
        Assert.Contains("Cannot read file", error.Message);

        using var server500 = new FakeUltimate(call => (500, "boom", 0));
        using var runner500 = new UltimateRunner(server500.Address, null);
        var serverError = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner500.ResetAsync());
        Assert.Equal(UltimateErrorKind.DeviceError, serverError.Kind);
        Assert.Contains("500", serverError.Message);
    }

    [Fact]
    public async Task ANonJsonInfoReplyIsABadResponse()
    {
        using var server = new FakeUltimate(call => (200, "<html>router</html>", 0));
        using var runner = new UltimateRunner(server.Address, null);
        var error = await Assert.ThrowsAsync<UltimateDeviceException>(() => runner.GetInfoAsync());
        Assert.Equal(UltimateErrorKind.BadResponse, error.Kind);
    }

    [Fact]
    public async Task ThePasswordNeverReachesTheLog()
    {
        using var server = new FakeUltimate(Ok);
        var log = new List<string>();
        using var runner = new UltimateRunner(server.Address, "topsecret-pw", log: log.Add);
        await runner.GetInfoAsync();
        await runner.RunPrgAsync([1, 2, 3]);
        await runner.RunPrgFileAsync("/USB0/topsecret-pw.prg");
        await runner.ResetAsync();
        Assert.NotEmpty(log);
        Assert.All(log, line => Assert.DoesNotContain("topsecret-pw", line));
        Assert.All(log, line => Assert.DoesNotContain("X-Password", line));
    }

    [Theory]
    [InlineData("192.168.1.64", "http://192.168.1.64/")]
    [InlineData("u64.local:8080", "http://u64.local:8080/")]
    [InlineData("http://u64/", "http://u64/")]
    public void AddressesAreNormalised(string input, string expected) =>
        Assert.Equal(expected, UltimateRunner.NormalizeAddress(input).ToString());

    [Fact]
    public void AnInvalidAddressIsRejected() =>
        Assert.Throws<ArgumentException>(() => UltimateRunner.NormalizeAddress("ftp://host"));
}
