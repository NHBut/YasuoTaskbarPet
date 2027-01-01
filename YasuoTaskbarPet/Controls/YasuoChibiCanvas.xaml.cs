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
    private readonly ParticleSystem _particleSystem = new(160, 150);
    private readonly Stopwatch _stopwatch = new();
    private double _lastTimestampSeconds;
    private double _elapsedSeconds;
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
        UpdateCharacterAnimation(_elapsedSeconds);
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

    private void UpdateCharacterAnimation(double t)
    {
        // Ragged, exhausted breathing cadence (squash-and-stretch anchored at taskbar)
        double breath = Math.Sin(t * 2.6) * 0.72 + Math.Sin(t * 5.3) * 0.28;
        BreathScale.ScaleY = 1.0 + breath * 0.028;
        BreathScale.ScaleX = 1.0 - breath * 0.014;
        BreathRotate.Angle = breath * 1.3;

        // Exhausted shiver bursts every ~4.5 seconds
        double shiverCycle = t % 4.5;
        if (shiverCycle < 0.35)
        {
            ShiverTransform.X = Math.Sin(t * 65.0) * 1.0;
        }
        else
        {
            ShiverTransform.X = 0;
        }

        // Weak, fading spirit aura pulse
        GroundAura.Opacity = 0.45 + Math.Sin(t * 2.1) * 0.28;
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
                        StrokeThickness = 1.5,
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
