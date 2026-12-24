using System.IO.Ports;
using System.Windows.Controls;

namespace ClassicMacIde.App;

internal static class SerialPortChoices
{
    public static string[] Available() => SerialPort.GetPortNames()
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Order(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    public static void RefreshEditable(ComboBox selector, IEnumerable<string> ports)
    {
        var current = selector.Text;
        selector.ItemsSource = ports.ToArray();
        selector.Text = current;
    }
}
