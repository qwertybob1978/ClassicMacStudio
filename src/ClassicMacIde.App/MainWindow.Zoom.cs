using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClassicMacIde.Core;

namespace ClassicMacIde.App;

/// <summary>Designer zoom, rulers and cursor readout (W0 F7).</summary>
public partial class MainWindow
{
    private bool _zoomToFit = true;
    private double _zoom = 1.0;

    /// <summary>The effective zoom factor (the fit factor when "Fit" is chosen).</summary>
    internal double DesignerZoomFactor => _zoom;

    private void ZoomSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ZoomSelector.SelectedItem is not ComboBoxItem { Content: string text })
        {
            return;
        }

        _zoomToFit = text == "Fit";
        if (!_zoomToFit &&
            double.TryParse(
                text.TrimEnd('%'),
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out var percent))
        {
            _zoom = percent / 100.0;
        }

        ApplyZoom();
    }

    private void ApplyZoom()
    {
        if (PreviewCanvas is null || DesignerScroll is null)
        {
            return;
        }

        if (_zoomToFit)
        {
            _zoom = DesignerZoom.Fit(
                DesignerScroll.ViewportWidth > 0
                    ? DesignerScroll.ViewportWidth
                    : DesignerScroll.ActualWidth,
                DesignerScroll.ViewportHeight > 0
                    ? DesignerScroll.ViewportHeight
                    : DesignerScroll.ActualHeight,
                PreviewCanvas.Width,
                PreviewCanvas.Height);
            // Fit never needs scrollbars; keep them from changing the viewport.
            DesignerScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            DesignerScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
        }
        else
        {
            DesignerScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            DesignerScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        PreviewCanvas.LayoutTransform = Math.Abs(_zoom - 1.0) < 0.0001
            ? Transform.Identity
            : new ScaleTransform(_zoom, _zoom);
    }

    private void DesignerScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_zoomToFit)
        {
            ApplyZoom();
        }
    }

    private void RulersToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (HorizontalRuler is null)
        {
            return;
        }

        var visibility = RulersToggle.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
        HorizontalRuler.Visibility = visibility;
        VerticalRuler.Visibility = visibility;
        RulerCorner.Visibility = visibility;
    }

    private void DesignerScroll_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        var position = e.GetPosition(FormCanvas);
        var inside = position.X >= 0 && position.Y >= 0 &&
            position.X <= FormCanvas.Width && position.Y <= FormCanvas.Height;
        HorizontalRuler.MarkerPosition = position.X;
        VerticalRuler.MarkerPosition = position.Y;
        CursorPositionText.Text = inside
            ? $"x {Math.Round(position.X):0}, y {Math.Round(position.Y):0}"
            : string.Empty;
    }

    private void DesignerScroll_MouseLeave(object sender, MouseEventArgs e)
    {
        HorizontalRuler.MarkerPosition = null;
        VerticalRuler.MarkerPosition = null;
        CursorPositionText.Text = string.Empty;
    }

    private void InitializeRulers()
    {
        HorizontalRuler.Target = FormCanvas;
        VerticalRuler.Target = FormCanvas;
    }

    /// <summary>
    /// Startup self-check used by <c>--smoke-test</c>: every zoom choice must
    /// produce a sane factor, and the form canvas must scale by that factor.
    /// </summary>
    internal string? SelfTestZoom()
    {
        var original = ZoomSelector.SelectedIndex;
        try
        {
            foreach (var item in ZoomSelector.Items.OfType<ComboBoxItem>())
            {
                ZoomSelector.SelectedItem = item;
                UpdateLayout();
                var factor = DesignerZoomFactor;
                if (factor is < DesignerZoom.Minimum or > DesignerZoom.Maximum)
                {
                    return $"zoom '{item.Content}' gave factor {factor}";
                }

                var shown = FormCanvas.TransformToVisual(DesignerScroll)
                    .TransformBounds(new Rect(0, 0, FormCanvas.Width, 1)).Width;
                if (Math.Abs(shown - (FormCanvas.Width * factor)) > 1.0)
                {
                    return $"zoom '{item.Content}': canvas shows {shown:0.#}px, " +
                        $"expected {FormCanvas.Width * factor:0.#}px";
                }
            }

            return null;
        }
        finally
        {
            ZoomSelector.SelectedIndex = original;
        }
    }
}
