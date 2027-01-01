using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using YasuoTaskbarPet.Engine;
using YasuoTaskbarPet.Models;
using Color = System.Windows.Media.Color;

namespace YasuoTaskbarPet.Controls;

public partial class YasuoChibiCanvas : System.Windows.Controls.UserControl
{
    private readonly ParticleSystem _particleSystem = new(160, 140);
    private readonly Stopwatch _stopwatch = new();
    private double _lastTimestampSeconds;
    private double _elapsedSeconds;
    private double _nextBlinkTime = 2.6;
    private double _blinkRemaining;
    private double _quoteRemaining;
    private bool _isRunning;

    private static readonly string[] DyingQuotes =
    [
        "0/10 powerspike...",
        "Gió... lạnh quá...",
        "Hasaki... (thều thào)",
        "Rừng không gank...",
        "Death is like the wind...",
        "Còn... 1 giây hồi chiêu..."
    ];

    private static readonly Color[] LeafColors =
    [
        Color.FromRgb(234, 88, 12),   // Autumn orange
        Color.FromRgb(220, 38, 38),   // Maple crimson
        Color.FromRgb(245, 158, 11)   // Golden amber
    ];

    public bool IsPaused { get; set; }

    public WindIntensity WindIntensity
    {
        get => _particleSystem.Intensity;
        set => _particleSystem.Intensity = value;
    }

    public YasuoChibiCanvas()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_isRunning) return;
        _isRunning = true;
        _stopwatch.Restart();
        _lastTimestampSeconds = 0;
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_isRunning) return;
        _isRunning = false;
        CompositionTarget.Rendering -= OnRendering;
        _stopwatch.Stop();
    }

    public void ShowRandomQuote()
    {
        var idx = Random.Shared.Next(DyingQuotes.Length);
        QuoteText.Text = DyingQuotes[idx];
        QuoteBubble.Visibility = Visibility.Visible;
        _quoteRemaining = 2.8;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        double now = _stopwatch.Elapsed.TotalSeconds;
        double dt = now - _lastTimestampSeconds;
        _lastTimestampSeconds = now;

        if (dt <= 0 || dt > 0.25)
        {
            dt = 1.0 / 60.0;
        }

        if (IsPaused) return;

        _elapsedSeconds += dt;
        UpdateCharacterAnimation(_elapsedSeconds, dt);
        _particleSystem.Update(dt);
        RenderParticles();

        if (_quoteRemaining > 0)
        {
            _quoteRemaining -= dt;
            if (_quoteRemaining <= 0)
            {
                QuoteBubble.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void UpdateCharacterAnimation(double t, double dt)
    {
        // Ragged, exhausted breathing cadence
        double breath = Math.Sin(t * 2.5) * 0.72 + Math.Sin(t * 5.2) * 0.28;
        BreathTranslate.Y = breath * 2.2;
        BreathRotate.Angle = breath * 1.6;

        // Subtle head droop & panting
        HeadRotate.Angle = 5.0 + breath * 2.5;
        MouthShape.Height = 2.8 + Math.Max(0, breath) * 2.2;

        // Exhausted shiver bursts every ~4.5 seconds
        double shiverCycle = t % 4.5;
        if (shiverCycle < 0.35)
        {
            ShiverTransform.X = Math.Sin(t * 65.0) * 0.9;
        }
        else
        {
            ShiverTransform.X = 0;
        }

        // Sweat drop bobbing
        Canvas.SetTop(SweatDrop, Math.Sin(t * 2.0) * 1.5);

        // Wind sway on ponytail and scarf
        double windFactor = WindIntensity switch
        {
            WindIntensity.Low => 0.55,
            WindIntensity.Storm => 1.7,
            _ => 1.0
        };
        double windWave = Math.Sin(t * 3.4) * 5.5 + Math.Sin(t * 7.1) * 2.2;
        PonytailRotate.Angle = windWave * windFactor;
        ScarfRotate.Angle = (windWave * 0.85 - 2.0) * windFactor;
        ScarfTrimRotate.Angle = ScarfRotate.Angle;

        // Weak, fading aura pulse
        GroundAura.Opacity = 0.45 + Math.Sin(t * 2.1) * 0.25;

        // Slow tired blink
        if (_blinkRemaining > 0)
        {
            _blinkRemaining -= dt;
            if (_blinkRemaining <= 0)
            {
                EyesGroup.Visibility = Visibility.Visible;
                ClosedEyesGroup.Visibility = Visibility.Collapsed;
            }
        }
        else if (t >= _nextBlinkTime)
        {
            EyesGroup.Visibility = Visibility.Collapsed;
            ClosedEyesGroup.Visibility = Visibility.Visible;
            _blinkRemaining = 0.18;
            _nextBlinkTime = t + 2.5 + Random.Shared.NextDouble() * 2.8;
        }
    }

    private void RenderParticles()
    {
        BackParticleLayer.Children.Clear();
        FrontParticleLayer.Children.Clear();

        foreach (var p in _particleSystem.Particles)
        {
            double opacity = p.Opacity;
            if (opacity <= 0.02) continue;

            switch (p.Kind)
            {
                case ParticleKind.WindStreak:
                {
                    var line = new Line
                    {
                        X1 = p.X,
                        Y1 = p.Y,
                        X2 = p.X + p.Size,
                        Y2 = p.Y - 1.5,
                        Stroke = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
                        StrokeThickness = 1.4,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round,
                        Opacity = opacity
                    };
                    BackParticleLayer.Children.Add(line);
                    break;
                }
                case ParticleKind.SpiritWisp:
                {
                    var wisp = new Ellipse
                    {
                        Width = p.Size,
                        Height = p.Size,
                        Fill = new SolidColorBrush(p.ColorVariant == 0
                            ? Color.FromRgb(125, 211, 252)
                            : Color.FromRgb(224, 242, 254)),
                        Opacity = opacity
                    };
                    Canvas.SetLeft(wisp, p.X);
                    Canvas.SetTop(wisp, p.Y);
                    BackParticleLayer.Children.Add(wisp);
                    break;
                }
                case ParticleKind.Leaf:
                {
                    var leaf = new Path
                    {
                        Data = Geometry.Parse("M 0,0 C 3,-3 7,-2 9,1 C 6,4 2,4 0,0 Z"),
                        Fill = new SolidColorBrush(LeafColors[p.ColorVariant % LeafColors.Length]),
                        Opacity = opacity,
                        RenderTransform = new TransformGroup
                        {
                            Children =
                            {
                                new ScaleTransform(p.Size / 7.0, p.Size / 7.0),
                                new RotateTransform(p.Angle)
                            }
                        }
                    };
                    Canvas.SetLeft(leaf, p.X);
                    Canvas.SetTop(leaf, p.Y);
                    FrontParticleLayer.Children.Add(leaf);
                    break;
                }
            }
        }
    }
}
