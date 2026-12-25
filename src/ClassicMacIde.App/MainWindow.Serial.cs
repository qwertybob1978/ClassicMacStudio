using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ClassicMacIde.Core;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace ClassicMacIde.App;

/// <summary>Serial terminal and Serial Agent windows.</summary>
public partial class MainWindow
{
    private void SerialAgentConnectionWindowMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (SerialAgentConnectionWindowMenuItem.IsChecked)
        {
            OpenSerialAgentConnectionWindow();
        }
        else
        {
            _serialAgentConnectionWindow?.Hide();
        }
    }

    private void OpenSerialAgentConnectionWindow()
    {
        if (_serialAgentConnectionWindow is { IsLoaded: true } existingWindow)
        {
            if (!existingWindow.IsVisible)
            {
                existingWindow.Show();
            }
            existingWindow.Activate();
            SerialAgentConnectionWindowMenuItem.IsChecked = true;
            return;
        }

        var connectionWindow = new SerialAgentConnectionWindow
        {
            Owner = this,
        };
        connectionWindow.Closed += (_, _) =>
        {
            if (ReferenceEquals(_serialAgentConnectionWindow, connectionWindow))
            {
                _serialAgentConnectionWindow = null;
                SerialAgentConnectionWindowMenuItem.IsChecked = false;
            }
        };
        _serialAgentConnectionWindow = connectionWindow;
        SerialAgentConnectionWindowMenuItem.IsChecked = true;
        connectionWindow.Show();
    }

    private RetroLinkWindow? _retroLinkWindow;

    private void RetroLinkWindowMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (_retroLinkWindow is null)
        {
            _retroLinkWindow = new RetroLinkWindow { Owner = this };
            _retroLinkWindow.Closed += (_, _) => _retroLinkWindow = null;
            _retroLinkWindow.Show();
        }

        _retroLinkWindow.Activate();
    }

    private void SerialTerminalWindowMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (SerialTerminalWindowMenuItem.IsChecked)
        {
            OpenSerialTerminalWindow();
        }
        else
        {
            _serialTerminalWindow?.Hide();
        }
    }

    private void OpenSerialTerminalWindow()
    {
        if (_serialTerminalWindow is { IsLoaded: true } existingWindow)
        {
            if (!existingWindow.IsVisible)
            {
                existingWindow.Show();
            }
            existingWindow.Activate();
            SerialTerminalWindowMenuItem.IsChecked = true;
            return;
        }

        var terminalWindow = new SerialTerminalWindow(_basiliskSerialA, _basiliskSerialB)
        {
            Owner = this,
        };
        terminalWindow.BasiliskSerialPortsChanged += (serialA, serialB) =>
        {
            _basiliskSerialA = serialA;
            _basiliskSerialB = serialB;
            StatusText.Text = serialA is not null || serialB is not null
                ? $"Basilisk II serial configured: A={serialA ?? "unused"}, B={serialB ?? "unused"}."
                : "Basilisk II serial configuration cleared.";
        };
        terminalWindow.Closed += (_, _) =>
        {
            if (ReferenceEquals(_serialTerminalWindow, terminalWindow))
            {
                _serialTerminalWindow = null;
                SerialTerminalWindowMenuItem.IsChecked = false;
            }
        };
        _serialTerminalWindow = terminalWindow;
        SerialTerminalWindowMenuItem.IsChecked = true;
        terminalWindow.Show();
    }
}
