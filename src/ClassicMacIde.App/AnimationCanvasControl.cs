using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClassicMacIde.Core;
using ClassicMacIde.Core.Assets;

namespace ClassicMacIde.App;

/// <summary>Shows one sprite frame with an onion skin of the previous frame and draggable, resizable hit boxes.</summary>
public sealed class AnimationCanvasControl : FrameworkElement
{
    private const int Margin = 24;
    private HitBox? _drag;
    private bool _resize;
    private Point _last;

    public AnimationCanvasControl()
    {
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        Focusable = true;
    }

    public event EventHandler? BoxesChanged;

    public int Scale { get; set; } = 6;

    public DatasetSprite? Sprite { get; set; }

    public IReadOnlyList<ClassicMacRgbColor> Palette { get; set; } = [];

    public AnimFrame? Frame { get; set; }

    public AnimFrame? Onion { get; set; }

    public HitBox? Selected { get; set; }

    protected override Size MeasureOverride(Size availableSize) =>
        new(((Sprite?.Width ?? 32) * Scale) + (Margin * 2), ((Sprite?.Height ?? 48) * Scale) + (Margin * 2));

    private static Brush KindBrush(HitBoxKind kind, byte alpha) => new SolidColorBrush(kind switch
    {
        HitBoxKind.Attack => Color.FromArgb(alpha, 230, 50, 50),
        HitBoxKind.Hurt => Color.FromArgb(alpha, 60, 130, 240),
        HitBoxKind.Push => Color.FromArgb(alpha, 60, 190, 90),
        _ => Color.FromArgb(alpha, 230, 190, 40),
    });

    private BitmapSource? Render(int frameIndex)
    {
        if (Sprite is null || frameIndex < 0 || frameIndex >= Sprite.Frames.Count)
        {
            return null;
        }

        var bitmap = Sprite.Frames[frameIndex];
        var pixels = new byte[bitmap.Width * bitmap.Height * 4];
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var index = bitmap.Get(x, y);
                if (index == 0 || index >= Palette.Count)
                {
                    continue;
                }

                var color = Palette[index];
                var offset = ((y * bitmap.Width) + x) * 4;
                pixels[offset] = color.Blue;
                pixels[offset + 1] = color.Green;
                pixels[offset + 2] = color.Red;
                pixels[offset + 3] = 255;
            }
        }

        return BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Bgra32, null, pixels, bitmap.Width * 4);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = (Sprite?.Width ?? 32) * Scale;
        var height = (Sprite?.Height ?? 48) * Scale;
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(40, 40, 48)), null, new Rect(0, 0, width + (Margin * 2), height + (Margin * 2)));
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(70, 70, 82)), null, new Rect(Margin, Margin, width, height));
        void Draw(AnimFrame? frame, double opacity)
        {
            if (frame is null || Render(frame.SpriteFrame) is not { } image)
            {
                return;
            }

            dc.PushOpacity(opacity);
            dc.DrawImage(image, new Rect(Margin + (frame.OffsetX * Scale), Margin + (frame.OffsetY * Scale), width, height));
            dc.Pop();
        }

        Draw(Onion, 0.3);
        Draw(Frame, 1);
        if (Frame is null)
        {
            return;
        }

        foreach (var box in Frame.Boxes)
        {
            var rect = BoxRect(box);
            var selected = ReferenceEquals(box, Selected);
            dc.DrawRectangle(KindBrush(box.Kind, 70), new Pen(KindBrush(box.Kind, 255), selected ? 3 : 1), rect);
            if (selected)
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(rect.Right - 5, rect.Bottom - 5, 8, 8));
            }
        }
    }

    private Rect BoxRect(HitBox box) => new(Margin + (box.X * Scale), Margin + (box.Y * Scale), box.Width * Scale, box.Height * Scale);

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        var point = e.GetPosition(this);
        _last = point;
        _drag = null;
        if (Frame is not null)
        {
            for (var i = Frame.Boxes.Count - 1; i >= 0; i--)
            {
                if (BoxRect(Frame.Boxes[i]).Contains(point) || (ReferenceEquals(Frame.Boxes[i], Selected) && new Rect(BoxRect(Frame.Boxes[i]).Right - 8, BoxRect(Frame.Boxes[i]).Bottom - 8, 16, 16).Contains(point)))
                {
                    _drag = Frame.Boxes[i];
                    var rect = BoxRect(_drag);
                    _resize = ReferenceEquals(_drag, Selected) && point.X > rect.Right - 8 && point.Y > rect.Bottom - 8;
                    break;
                }
            }
        }

        Selected = _drag;
        BoxesChanged?.Invoke(this, EventArgs.Empty);
        if (_drag is not null)
        {
            CaptureMouse();
        }

        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag is null || !IsMouseCaptured)
        {
            return;
        }

        var point = e.GetPosition(this);
        var dx = (int)Math.Round((point.X - _last.X) / Scale);
        var dy = (int)Math.Round((point.Y - _last.Y) / Scale);
        if (dx == 0 && dy == 0)
        {
            return;
        }

        if (_resize)
        {
            _drag.Width = Math.Max(1, _drag.Width + dx);
            _drag.Height = Math.Max(1, _drag.Height + dy);
        }
        else
        {
            _drag.X += dx;
            _drag.Y += dy;
        }

        _last = new Point(_last.X + (dx * Scale), _last.Y + (dy * Scale));
        BoxesChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();
        _drag = null;
    }
}
