using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Windows;
using System.Windows.Input;
using ClassicMacIde.Core.RetroLink;
using Microsoft.Win32;

namespace ClassicMacIde.App;

/// <summary>Talks to a RetroLink agent: connect, send and run, console and log, memory and breakpoints.</summary>
public partial class RetroLinkWindow : Window
{
    private RetroLinkSession? _session;
    private CancellationTokenSource? _connecting;
    private byte[]? _buildId;

    public RetroLinkWindow()
    {
        InitializeComponent();
        Closed += async (_, _) => await DisconnectAsync();
    }

    private void EndpointComboBox_DropDownOpened(object sender, EventArgs e)
    {
        if (LinkComboBox.SelectedIndex == 2)
            SerialPortChoices.RefreshEditable(EndpointComboBox, SerialPortChoices.Available());
    }

    private async void ConnectButton_Click(object sender, RoutedEventArgs e)
    {
        ConnectButton.IsEnabled = false;
        DisconnectButton.IsEnabled = true; // also cancels the wait for an emulator
        _connecting = new CancellationTokenSource();
        try
        {
            var transport = await OpenTransportAsync(_connecting.Token);
            var session = new RetroLinkSession(transport);
            _session = session;
            session.LogReceived += record => Dispatcher.BeginInvoke(() => Log($"[{record.Severity}] {record.Text}"));
            var agent = await session.ConnectAsync(_connecting.Token);
            AgentTextBlock.Text = $"{agent.Name}, agent {agent.AgentVersion}, protocol {agent.ProtocolVersion} over {session.Description}. " +
                                  $"Offers: {agent.Capabilities}.";
            Enable(agent);
            Log("Connected.");
        }
        catch (OperationCanceledException)
        {
            await DisconnectAsync();
        }
        catch (Exception error) when (IsExpected(error))
        {
            Log(error.Message);
            await DisconnectAsync();
        }
    }

    private async Task<IRetroLinkTransport> OpenTransportAsync(CancellationToken cancellationToken)
    {
        var endpoint = EndpointComboBox.Text.Trim();
        switch (LinkComboBox.SelectedIndex)
        {
            case 0:
                using (var listener = TcpRetroLink.Listen(int.Parse(endpoint, CultureInfo.InvariantCulture)))
                {
                    Log($"Waiting on 127.0.0.1:{listener.Port}. Point the emulator's serial port there.");
                    return await listener.AcceptAsync(cancellationToken);
                }

            case 1:
                var colon = endpoint.LastIndexOf(':');
                if (colon <= 0) throw new FormatException("Enter host:port.");
                return await TcpRetroLink.ConnectAsync(
                    endpoint[..colon], int.Parse(endpoint[(colon + 1)..], CultureInfo.InvariantCulture), cancellationToken);
            default:
                var port = new SerialPort(endpoint, int.Parse(BaudComboBox.Text, CultureInfo.InvariantCulture), Parity.None, 8, StopBits.One)
                {
                    DtrEnable = true,
                    RtsEnable = true,
                    WriteTimeout = 5000,
                };
                port.Open();
                var stream = new CancellableSerialPortStream(port);
                return new StreamRetroLinkTransport(stream, $"{endpoint} {port.BaudRate} 8N1", port.Dispose);
        }
    }

    private async void DisconnectButton_Click(object sender, RoutedEventArgs e) => await DisconnectAsync();

    private async Task DisconnectAsync()
    {
        _connecting?.Cancel();
        var session = _session;
        _session = null;
        _buildId = null;
        if (session is not null)
        {
            await session.DisposeAsync();
            Log("Disconnected.");
        }

        ConnectButton.IsEnabled = true;
        DisconnectButton.IsEnabled = false;
        AgentTextBlock.Text = "Not connected.";
        FileGroup.IsEnabled = DebugGroup.IsEnabled = ConsoleButton.IsEnabled = RunButton.IsEnabled = false;
        FileTextBlock.Text = string.Empty;
    }

    /// <summary>Only what the agent advertises can be used.</summary>
    private void Enable(RetroLinkAgentInfo agent)
    {
        FileGroup.IsEnabled = agent.Has(RetroLinkCapabilities.Put);
        DebugGroup.IsEnabled = agent.Has(RetroLinkCapabilities.MemoryRead);
        WriteButton.IsEnabled = agent.Has(RetroLinkCapabilities.MemoryWrite);
        ExecuteButton.IsEnabled = agent.Has(RetroLinkCapabilities.Execute);
        BreakButton.IsEnabled = ResumeButton.IsEnabled = agent.Has(RetroLinkCapabilities.Breakpoints);
        ConsoleButton.IsEnabled = agent.Has(RetroLinkCapabilities.Console);
    }

    private async void SendFileButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Send a file to the target" };
        if (dialog.ShowDialog(this) != true) return;
        await SendFileAsync(dialog.FileName);
    }

    internal Task SendFileAsync(string path) => RunCommandAsync(async session =>
    {
        var name = Path.GetFileName(path);
        var content = await File.ReadAllBytesAsync(path);
        _buildId = null;
        RunButton.IsEnabled = false;
        var progress = new Progress<long>(sent => FileTextBlock.Text = $"{name}: {sent} of {content.Length} bytes");
        _buildId = await session.PutAsync(content, name, progress);
        RunButton.IsEnabled = session.Agent?.Has(RetroLinkCapabilities.Run) == true;
        Log($"Sent {name} ({content.Length} bytes), checksum verified.");
    });

    private async void RunButton_Click(object sender, RoutedEventArgs e) => await RunCommandAsync(async session =>
    {
        if (_buildId is null) return;
        await session.RunAsync(_buildId);
        Log("The target ran the file.");
    });

    private async void ReadButton_Click(object sender, RoutedEventArgs e) => await RunCommandAsync(async session =>
    {
        var address = Address();
        if (!int.TryParse(LengthTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) ||
            length is < 1 or > 4096)
        {
            throw new FormatException("The length is 1 to 4096 bytes.");
        }

        Log(RetroLinkText.HexDump(address, await session.ReadMemoryAsync(address, length)).TrimEnd());
    });

    private async void WriteButton_Click(object sender, RoutedEventArgs e) => await RunCommandAsync(async session =>
    {
        var address = Address();
        if (!RetroLinkText.TryParseBytes(BytesTextBox.Text, out var bytes)) throw new FormatException("Enter bytes such as A9 01 60.");
        await session.WriteMemoryAsync(address, bytes);
        Log($"Wrote {bytes.Length} byte(s) at ${address:X4}.");
    });

    private async void ExecuteButton_Click(object sender, RoutedEventArgs e) =>
        await RunCommandAsync(async session => await ReportAsync(session, await session.ExecuteAsync(Address())));

    private async void ResumeButton_Click(object sender, RoutedEventArgs e) =>
        await RunCommandAsync(async session => await ReportAsync(session, await session.ResumeAsync()));

    private async void BreakButton_Click(object sender, RoutedEventArgs e) => await RunCommandAsync(async session =>
    {
        var address = Address();
        await session.SetBreakpointAsync(address);
        Log($"Breakpoint at ${address:X4} (removed when hit).");
    });

    private async void ConsoleButton_Click(object sender, RoutedEventArgs e) => await SendConsoleAsync();

    private async void ConsoleTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ConsoleButton.IsEnabled) await SendConsoleAsync();
    }

    private Task SendConsoleAsync() => RunCommandAsync(async session =>
    {
        await session.SendConsoleAsync(ConsoleTextBox.Text);
        ConsoleTextBox.Clear();
    });

    private async Task ReportAsync(RetroLinkSession session, RetroLinkExecution execution)
    {
        if (execution.Stop != RetroLinkStop.Breakpoint)
        {
            Log("The code returned.");
            return;
        }

        var registers = session.Agent?.Has(RetroLinkCapabilities.Registers) == true ? await session.ReadRegistersAsync() : [];
        Log($"Stopped at ${execution.Address:X4}. " + string.Join("  ", registers.Select(r => $"{r.Name}=${r.Value:X2}")));
    }

    private uint Address() => RetroLinkText.TryParseAddress(AddressTextBox.Text, out var address)
        ? address
        : throw new FormatException("Enter an address such as $C000 or B800:0000.");

    /// <summary>One command at a time: the buttons are locked while it runs.</summary>
    private async Task RunCommandAsync(Func<RetroLinkSession, Task> command)
    {
        if (_session is not { } session) return;
        var file = FileGroup.IsEnabled;
        var debug = DebugGroup.IsEnabled;
        var console = ConsoleButton.IsEnabled;
        FileGroup.IsEnabled = DebugGroup.IsEnabled = ConsoleButton.IsEnabled = false;
        try
        {
            await command(session);
        }
        catch (Exception error) when (IsExpected(error))
        {
            Log(error.Message);
        }
        finally
        {
            if (ReferenceEquals(_session, session))
            {
                FileGroup.IsEnabled = file;
                DebugGroup.IsEnabled = debug;
                ConsoleButton.IsEnabled = console;
            }
        }
    }

    private static bool IsExpected(Exception error) =>
        error is IOException or TimeoutException or FormatException or ArgumentException or NotSupportedException or
            InvalidOperationException or UnauthorizedAccessException or System.Net.Sockets.SocketException or
            OverflowException or OperationCanceledException;

    private void Log(string line)
    {
        LogTextBox.AppendText(line + Environment.NewLine);
        LogTextBox.ScrollToEnd();
    }
}
