using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace ClassicMacIde.App;

/// <summary>
/// Codifractic, the assistant's pet: a small robot whose antenna is a Sierpinski triangle (a fractal made of code-sized
/// pieces). It is drawn here from plain WPF shapes (no image files) and has one pose per activity: idle, thinking, reading,
/// coding, running, celebrate and error. The artwork is original to ClassicStudio.
/// </summary>
internal sealed class CodifracticPet : Viewbox
{
    public static readonly string[] States = ["idle", "thinking", "reading", "coding", "running", "celebrate", "error"];

    private static readonly Brush Body = Frozen(0x4F, 0x6D, 0xE8);
    private static readonly Brush BodyShade = Frozen(0x3A, 0x52, 0xB8);
    private static readonly Brush Screen = Frozen(0x15, 0x1E, 0x38);
    private static readonly Brush Glow = Frozen(0x6B, 0xF2, 0xC8);
    private static readonly Brush Warn = Frozen(0xFF, 0x6B, 0x6B);
    private static readonly Brush Spark = Frozen(0xFF, 0xD1, 0x4D);

    private readonly Canvas _canvas = new() { Width = 64, Height = 70 };
    private readonly Canvas _figure = new() { Width = 64, Height = 70 };
    private readonly Ellipse _leftEye = new() { Width = 8, Height = 9, Fill = Glow };
    private readonly Ellipse _rightEye = new() { Width = 8, Height = 9, Fill = Glow };
    private readonly Path _mouth = new() { Stroke = Glow, StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    private readonly Path _leftArm = Arm();
    private readonly Path _rightArm = Arm();
    private readonly TextBlock _accessory = new()
    {
        FontFamily = new FontFamily("Consolas"),
        FontSize = 11,
        FontWeight = FontWeights.SemiBold,
        Foreground = Spark,
    };
    private readonly TranslateTransform _bob = new();
    private readonly RotateTransform _tilt = new(0, 32, 35);
    private readonly ScaleTransform _blink = new(1, 1, 4, 4.5);
    private readonly string _restState;
    private readonly Storyboard _animation = new();
    private string _state = "idle";

    /// <param name="restState">The pose used while the activity is "idle" (each personality has its own).</param>
    public CodifracticPet(string restState = "idle")
    {
        _restState = restState;
        Width = 64;
        Height = 70;
        Stretch = Stretch.Uniform;
        Child = _canvas;
        Build();
        SetActivity("idle");
        IsVisibleChanged += (_, _) => { if (IsVisible) { Animate(); } };
    }

    public string State => _state;

    private static Brush Frozen(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Path Arm() => new()
    {
        Stroke = BodyShade,
        StrokeThickness = 4,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
    };

    private void Build()
    {
        _figure.RenderTransform = new TransformGroup { Children = { _bob, _tilt } };

        // Sierpinski antenna: three triangles (one on top, two below) with a stem.
        Add(new Line { X1 = 32, Y1 = 14, X2 = 32, Y2 = 19, Stroke = BodyShade, StrokeThickness = 2 });
        AddTriangle(32, 5, 5, Glow);
        AddTriangle(27, 12, 5, Glow);
        AddTriangle(37, 12, 5, Glow);

        // Legs and body.
        Add(new Rectangle { Width = 7, Height = 8, RadiusX = 2, RadiusY = 2, Fill = BodyShade }, 20, 58);
        Add(new Rectangle { Width = 7, Height = 8, RadiusX = 2, RadiusY = 2, Fill = BodyShade }, 37, 58);
        Add(new Rectangle { Width = 40, Height = 30, RadiusX = 8, RadiusY = 8, Fill = Body }, 12, 29);
        Add(_leftArm);
        Add(_rightArm);

        // Face screen.
        Add(new Rectangle { Width = 32, Height = 20, RadiusX = 5, RadiusY = 5, Fill = Screen }, 16, 23);
        Add(_leftEye, 23, 27);
        Add(_rightEye, 34, 27);
        _leftEye.RenderTransform = _blink;
        _rightEye.RenderTransform = new ScaleTransform(1, 1, 4, 4.5);
        Add(_mouth);
        Add(new Ellipse { Width = 5, Height = 3, Fill = Warn, Opacity = 0.5 }, 18, 38);
        Add(new Ellipse { Width = 5, Height = 3, Fill = Warn, Opacity = 0.5 }, 41, 38);

        // A tiny chest light.
        Add(new Ellipse { Width = 5, Height = 5, Fill = Glow, Opacity = 0.85 }, 29.5, 50);

        _canvas.Children.Add(_figure);
        _canvas.Children.Add(_accessory);
    }

    private void Add(UIElement element, double? x = null, double? y = null)
    {
        _figure.Children.Add(element);
        if (x is { } left)
        {
            Canvas.SetLeft(element, left);
        }

        if (y is { } top)
        {
            Canvas.SetTop(element, top);
        }
    }

    private void AddTriangle(double cx, double top, double size, Brush fill) =>
        Add(new Polygon
        {
            Points = [new Point(cx, top), new Point(cx - size, top + size * 1.4), new Point(cx + size, top + size * 1.4)],
            Fill = fill,
            Opacity = 0.9,
        });

    /// <summary>Sets the activity; "idle" uses the rest pose chosen at construction.</summary>
    public void SetActivity(string activity)
    {
        var pose = activity == "idle" ? _restState : activity;
        _state = activity;
        _accessory.Text = pose switch
        {
            "thinking" => "?",
            "coding" => "</>",
            "reading" => "[=]",
            "celebrate" => "*",
            "error" => "!",
            "running" => "~~",
            _ => string.Empty,
        };
        _accessory.Foreground = pose == "error" ? Warn : Spark;
        Canvas.SetLeft(_accessory, pose == "coding" ? 40 : 46);
        Canvas.SetTop(_accessory, pose == "celebrate" ? 0 : 6);

        _leftEye.Height = _rightEye.Height = pose is "thinking" or "reading" ? 6 : 9;
        _leftEye.Fill = _rightEye.Fill = pose == "error" ? Warn : Glow;
        _mouth.Stroke = pose == "error" ? Warn : Glow;
        _mouth.Data = Geometry.Parse(pose switch
        {
            "celebrate" => "M24,38 Q32,46 40,38",
            "error" => "M26,41 Q32,36 38,41",
            "thinking" => "M28,40 L36,40",
            "coding" => "M27,40 L33,41 L37,39",
            "running" => "M27,39 Q32,43 37,39",
            "reading" => "M28,39 Q32,41 36,39",
            _ => "M26,38 Q32,43 38,38",
        });
        _leftArm.Data = Geometry.Parse(pose switch
        {
            "celebrate" => "M13,36 Q4,28 6,16",
            "thinking" => "M13,38 Q6,34 9,26",
            "coding" or "reading" => "M13,42 Q6,48 14,53",
            "running" => "M13,38 Q4,40 5,48",
            "error" => "M13,36 Q4,30 6,22",
            _ => "M13,38 Q5,44 7,52",
        });
        _rightArm.Data = Geometry.Parse(pose switch
        {
            "celebrate" => "M51,36 Q60,28 58,16",
            "thinking" => "M51,40 Q58,46 54,52",
            "coding" or "reading" => "M51,42 Q58,48 50,53",
            "running" => "M51,38 Q60,34 59,28",
            "error" => "M51,36 Q60,30 58,22",
            _ => "M51,38 Q59,44 57,52",
        });
        Animate();
    }

    private void Animate()
    {
        var pose = _state == "idle" ? _restState : _state;
        var fast = pose is "coding" or "running" or "celebrate";
        _animation.Stop(_figure);
        _animation.Children.Clear();

        var bob = new DoubleAnimation
        {
            From = 0,
            To = pose is "running" ? 3 : -2.5,
            Duration = TimeSpan.FromSeconds(fast ? 0.35 : 1.2),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase(),
        };
        Storyboard.SetTarget(bob, _bob);
        Storyboard.SetTargetProperty(bob, new PropertyPath(TranslateTransform.YProperty));
        _animation.Children.Add(bob);

        var tilt = new DoubleAnimation
        {
            From = pose == "thinking" ? -4 : -2,
            To = pose == "thinking" ? 6 : 2,
            Duration = TimeSpan.FromSeconds(pose == "celebrate" ? 0.5 : 1.8),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase(),
        };
        Storyboard.SetTarget(tilt, _tilt);
        Storyboard.SetTargetProperty(tilt, new PropertyPath(RotateTransform.AngleProperty));
        _animation.Children.Add(tilt);

        // A slow blink of both eyes.
        var blink = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(3.6), RepeatBehavior = RepeatBehavior.Forever };
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0)));
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.1, KeyTime.FromPercent(0.93)));
        blink.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromPercent(0.97)));
        Storyboard.SetTarget(blink, _blink);
        Storyboard.SetTargetProperty(blink, new PropertyPath(ScaleTransform.ScaleYProperty));
        _animation.Children.Add(blink);

        _animation.Begin(_figure, true);
    }
}

/// <summary>The optional overlay of the Assistant pane: Codifractic with its name and a one-word status.</summary>
internal sealed class CodifracticOverlay : Border
{
    private readonly StackPanel _content = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly TextBlock _status = new() { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
    private CodifracticPet _pet = new();
    private string _rest = "idle";
    private string _state = "idle";

    public CodifracticOverlay()
    {
        Width = 104;
        Height = 100;
        Padding = new Thickness(4);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(5);
        Opacity = 0.94;
        IsHitTestVisible = false;
        SetResourceReference(BackgroundProperty, "Theme.Surface");
        SetResourceReference(BorderBrushProperty, "Theme.SurfaceBorder");
        var title = new TextBlock { Text = "Codifractic", FontWeight = FontWeights.SemiBold, FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center };
        title.SetResourceReference(TextBlock.ForegroundProperty, "Theme.WindowText");
        _status.SetResourceReference(TextBlock.ForegroundProperty, "Theme.MutedText");
        _pet.Width = 58;
        _pet.Height = 64;
        _content.Children.Add(title);
        _content.Children.Add(_pet);
        _content.Children.Add(_status);
        Child = _content;
        SetActivity("idle");
    }

    /// <summary>The first selected personality decides the rest pose.</summary>
    public void SetPersonalities(IEnumerable<string> ids)
    {
        var rest = ClassicMacIde.Core.Ai.AiPersonalityCatalog.Resolve(ids).First().PetState;
        if (rest == _rest)
        {
            return;
        }

        _rest = rest;
        var index = _content.Children.IndexOf(_pet);
        _content.Children.RemoveAt(index);
        _pet = new CodifracticPet(rest) { Width = 58, Height = 64 };
        _content.Children.Insert(index, _pet);
        _pet.SetActivity(_state);
    }

    public void SetActivity(string state)
    {
        _state = state;
        _pet.SetActivity(state);
        _status.Text = state switch
        {
            "thinking" => "Thinking",
            "coding" => "Writing",
            "reading" => "Using tools",
            "celebrate" => "Done",
            "error" => "Needs help",
            "running" => "Working",
            _ => "Idle",
        };
    }
}
