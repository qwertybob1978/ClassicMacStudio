using System.Net;
using System.Text.Json;

namespace ClassicMacIde.Core.Platforms.Ultimate;

/// <summary>Why a call to the device failed (each kind has its own message for the user).</summary>
public enum UltimateErrorKind
{
    Unreachable,
    Timeout,
    Unauthorized,
    NotFound,
    DeviceError,
    BadResponse,
}

/// <summary>A failed call to the device; the message is meant for the user and never contains the password.</summary>
public sealed class UltimateDeviceException(UltimateErrorKind kind, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public UltimateErrorKind Kind { get; } = kind;
}

/// <summary>What <c>GET /v1/info</c> reports.</summary>
public sealed record UltimateInfo(string Product, string FirmwareVersion, string FpgaVersion, string Hostname, string UniqueId)
{
    /// <summary>A hint when the firmware is older than 3.12 (the first with the <c>X-Password</c> header), or null.</summary>
    public string? FirmwareWarning
    {
        get
        {
            var version = ParseVersion(FirmwareVersion);
            return version is { } v && (v.Major < 3 || (v.Major == 3 && v.Minor < 12))
                ? $"Firmware {FirmwareVersion} is older than 3.12: the REST password header is not supported, so a device with a network password cannot be used. Update the firmware."
                : null;
        }
    }

    internal static (int Major, int Minor)? ParseVersion(string text)
    {
        var digits = new string(text.Trim().TakeWhile(c => char.IsAsciiDigit(c) || c == '.').ToArray()).Split('.', StringSplitOptions.RemoveEmptyEntries);
        return digits.Length >= 2 && int.TryParse(digits[0], out var major) && int.TryParse(digits[1], out var minor)
            ? (major, minor)
            : null;
    }
}

/// <summary>
/// Deploys to a Commodore 64 Ultimate over its REST API (firmware 3.11 and newer; the <c>X-Password</c> header from 3.12).
/// Programs are sent with <c>POST /v1/runners:run_prg</c> (the program is the body) or, for a file that is already on the
/// device, <c>PUT /v1/runners:run_prg?file=path</c>; cartridges likewise with <c>run_crt</c>; <c>PUT /v1/machine:reset</c> resets.
/// The upload form of the POST body is not specified in the documentation (verify on hardware), so the file route is the fallback.
/// The password is only ever put in the request header; it is never written to the log callback or to an error message.
/// </summary>
public sealed class UltimateRunner : IDisposable
{
    public const string PasswordHeader = "X-Password";

    private readonly HttpClient _client;
    private readonly string? _password;
    private readonly Action<string>? _log;

    public UltimateRunner(string address, string? password, TimeSpan? timeout = null, HttpMessageHandler? handler = null, Action<string>? log = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        BaseAddress = NormalizeAddress(address);
        _password = string.IsNullOrEmpty(password) ? null : password;
        _log = log;
        _client = handler is null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        _client.Timeout = timeout ?? TimeSpan.FromSeconds(15);
    }

    /// <summary>The device URL (<c>http://host</c> or <c>http://host:port</c>) without a trailing slash.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Accepts a host name, an IP address, <c>host:port</c> or a full URL.</summary>
    public static Uri NormalizeAddress(string address)
    {
        var text = address.Trim().TrimEnd('/');
        if (!text.Contains("://", StringComparison.Ordinal))
        {
            text = "http://" + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException($"'{address}' is not a device address (use a name or IP address).", nameof(address));
        }

        return uri;
    }

    /// <summary><c>GET /v1/info</c>: product and firmware version ("Test connection").</summary>
    public async Task<UltimateInfo> GetInfoAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "/v1/info", null, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;
            string Text(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
            return new UltimateInfo(Text("product"), Text("firmware_version"), Text("fpga_version"), Text("hostname"), Text("unique_id"));
        }
        catch (JsonException error)
        {
            throw new UltimateDeviceException(UltimateErrorKind.BadResponse, "The device answered, but not with the Ultimate REST format. Is this the right address?", error);
        }
    }

    /// <summary>
    /// Runs a PRG on the device: <c>POST /v1/runners:run_prg</c> with the program as the body. When the device does not
    /// accept the upload (404, 405, 415 or 501) and <paramref name="deviceFilePath"/> names a copy on the device,
    /// <c>PUT /v1/runners:run_prg?file=path</c> is used instead.
    /// </summary>
    public Task RunPrgAsync(byte[] program, string? deviceFilePath = null, CancellationToken cancellationToken = default) =>
        RunAsync("run_prg", program, deviceFilePath, cancellationToken);

    /// <summary>Runs a cartridge image: <c>POST /v1/runners:run_crt</c>, with the same file-route fallback.</summary>
    public Task RunCrtAsync(byte[] cartridge, string? deviceFilePath = null, CancellationToken cancellationToken = default) =>
        RunAsync("run_crt", cartridge, deviceFilePath, cancellationToken);

    /// <summary>Runs a PRG that is already on the device (USB stick or /flash): <c>PUT /v1/runners:run_prg?file=path</c>.</summary>
    public async Task RunPrgFileAsync(string deviceFilePath, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Put, FileRoute("run_prg", deviceFilePath), null, cancellationToken);
        await EnsureNoDeviceErrorsAsync(response, cancellationToken);
    }

    /// <summary><c>PUT /v1/machine:reset</c>.</summary>
    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Put, "/v1/machine:reset", null, cancellationToken);
        await EnsureNoDeviceErrorsAsync(response, cancellationToken);
    }

    /// <summary>
    /// <c>PUT /v1/configs/{category}/{item}?value=..</c>: changes one setting of the device (for example the CPU speed
    /// category of the U64 settings; the exact category and item names are firmware dependent: verify on hardware).
    /// </summary>
    public async Task SetConfigAsync(string category, string item, string value, CancellationToken cancellationToken = default)
    {
        var route = $"/v1/configs/{Uri.EscapeDataString(category)}/{Uri.EscapeDataString(item)}?value={Uri.EscapeDataString(value)}";
        using var response = await SendAsync(HttpMethod.Put, route, null, cancellationToken);
        await EnsureNoDeviceErrorsAsync(response, cancellationToken);
    }

    public void Dispose() => _client.Dispose();

    private static string FileRoute(string runner, string deviceFilePath) =>
        $"/v1/runners:{runner}?file={Uri.EscapeDataString(deviceFilePath)}";

    private async Task RunAsync(string runner, byte[] body, string? deviceFilePath, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await SendAsync(HttpMethod.Post, $"/v1/runners:{runner}", body, cancellationToken);
            await EnsureNoDeviceErrorsAsync(response, cancellationToken);
        }
        catch (UltimateDeviceException error) when (error.Kind == UltimateErrorKind.NotFound && deviceFilePath is not null)
        {
            _log?.Invoke($"The device does not accept an upload to {runner}; using the file route with {deviceFilePath}.");
            using var response = await SendAsync(HttpMethod.Put, FileRoute(runner, deviceFilePath), null, cancellationToken);
            await EnsureNoDeviceErrorsAsync(response, cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string route, byte[]? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, new Uri(BaseAddress, route));
        if (_password is not null)
        {
            request.Headers.TryAddWithoutValidation(PasswordHeader, _password);
        }

        if (body is not null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new("application/octet-stream");
        }

        // The route is logged without its query values and the headers are never logged: the password cannot appear.
        _log?.Invoke($"{method.Method} {(route.Contains('?') ? route[..route.IndexOf('?')] : route)}{(body is null ? "" : $" ({body.Length} bytes)")}");
        HttpResponseMessage response;
        try
        {
            response = await _client.SendAsync(request, cancellationToken);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UltimateDeviceException(UltimateErrorKind.Timeout, $"The device at {BaseAddress.Authority} did not answer in time. Is it switched on and on the same network?", error);
        }
        catch (HttpRequestException error)
        {
            throw new UltimateDeviceException(UltimateErrorKind.Unreachable, $"Cannot connect to {BaseAddress.Authority}. Check the address and that the Ultimate's network is up.", error);
        }

        try
        {
            switch (response.StatusCode)
            {
                case HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized:
                    throw new UltimateDeviceException(UltimateErrorKind.Unauthorized, "The device refused the request (403): the network password is missing or wrong. Enter it in the Ultimate settings.");
                case HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed or HttpStatusCode.UnsupportedMediaType or HttpStatusCode.NotImplemented:
                    throw new UltimateDeviceException(UltimateErrorKind.NotFound, $"The device does not support {method.Method} {route.Split('?')[0]} ({(int)response.StatusCode}). The firmware may be too old (REST needs 3.11).");
                case >= HttpStatusCode.BadRequest:
                    var detail = await response.Content.ReadAsStringAsync(cancellationToken);
                    throw new UltimateDeviceException(UltimateErrorKind.DeviceError, $"The device reported an error ({(int)response.StatusCode}){(string.IsNullOrWhiteSpace(detail) ? "" : ": " + Trim(detail))}.");
            }
        }
        catch
        {
            response.Dispose();
            throw;
        }

        return response;
    }

    private static string Trim(string text) => text.Length > 200 ? text[..200] + "..." : text.Trim();

    /// <summary>The replies of the action routes carry an <c>errors</c> array; a non-empty one is a failure even with status 200.</summary>
    private static async Task EnsureNoDeviceErrorsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
            {
                var messages = errors.EnumerateArray().Select(e => e.ToString()).ToArray();
                throw new UltimateDeviceException(UltimateErrorKind.DeviceError, "The device reported: " + string.Join("; ", messages));
            }
        }
        catch (JsonException)
        {
            // A reply that is not JSON (some firmware answers with an empty or plain body) is taken as success.
        }
    }
}
