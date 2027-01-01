using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using YasuoTaskbarPet.Engine;
using YasuoTaskbarPet.Models;
using Color = System.Windows.Media.Color;

namespace YasuoTaskbarPet.Controls;

public partial class YasuoChibiCanvas : System.Windows.Controls.UserControl
{
    private readonly ParticleSystem _particleSystem = new(160, 150);
    private readonly Stopwatch _stopwatch = new();
    private readonly BitmapImage[] _gwenFrames = new BitmapImage[4];
    private readonly BitmapImage _yasuoFrame;

    private double _lastTimestampSeconds;
    private double _elapsedSeconds;
    private double _quoteRemaining;
    private bool _isRunning;
    private int _lastGwenFrameIndex = -1;
    private double _framePopTimer;

    // Mini-cartoon sequence: cheerful -> snip -> cheerful -> snip -> dizzy -> exhausted sit -> exhausted sit -> dizzy
    private static readonly int[] GwenSequence = [0, 1, 0, 1, 2, 3, 3, 2];
    private const double GwenFrameDuration = 0.65;

    private static readonly string[] YasuoQuotes =
    [
        "0/10 powerspike...",
        "Gió... lạnh quá...",
        "Hasaki... (thều thào)",
        "Rừng không gank...",
        "Death is like the wind...",
        "Còn... 1 giây hồi chiêu..."
    ];

    private static readonly string[] GwenQuotes =
    [
        "Snip, snip!",
        "Hết chỉ mất rồi...",
        "Sương Lam bảo vệ!",
        "Mệt quá đi mất...",
        "Cắt tỉa gọn gàng nào!"
    ];

    private static readonly Color[] LeafColors =
    [
        Color.FromRgb(234, 88, 12),   // Autumn orange
        Color.FromRgb(220, 38, 38),   // Maple crimson
        Color.FromRgb(245, 158, 11)   // Golden amber
    ];

    public bool IsPaused { get; set; }

    private CharacterKind _character = CharacterKind.GwenMiniCartoon;
    public CharacterKind Character
    {
        get => _character;
        set
        {
            if (_character == value) return;
            _character = value;
            _lastGwenFrameIndex = -1;
            ApplyCurrentSprite(0);
        }
    }

    public WindIntensity WindIntensity
    {
        get => _particleSystem.Intensity;
        set => _particleSystem.Intensity = value;
    }

    public YasuoChibiCanvas()
    {
        InitializeComponent();

        for (int i = 0; i < 4; i++)
        {
            _gwenFrames[i] = LoadEmbeddedImage($"pack://application:,,,/Assets/gwen_frame_{i + 1}.png");
        }
        _yasuoFrame = LoadEmbeddedImage("pack://application:,,,/Assets/yasuo_chibi_dying.png");

        ApplyCurrentSprite(0);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static BitmapImage LoadEmbeddedImage(string packUri)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.UriSource = new Uri(packUri, UriKind.Absolute);
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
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
        var pool = Character == CharacterKind.GwenMiniCartoon ? GwenQuotes : YasuoQuotes;
        QuoteText.Text = pool[Random.Shared.Next(pool.Length)];
        QuoteBubble.Visibility = Visibility.Visible;
        _quoteRemaining = 2.6;
        _framePopTimer = 0.22;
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
        if (_framePopTimer > 0) _framePopTimer = Math.Max(0, _framePopTimer - dt);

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

    private void ApplyCurrentSprite(int gwenFrameIndex)
    {
        if (Character == CharacterKind.GwenMiniCartoon)
        {
            YasuoSprite.Source = _gwenFrames[Math.Clamp(gwenFrameIndex, 0, 3)];
        }
        else
        {
            YasuoSprite.Source = _yasuoFrame;
        }
    }

    private void UpdateCharacterAnimation(double t)
    {
        if (Character == CharacterKind.GwenMiniCartoon)
        {
            int seqIdx = (int)(t / GwenFrameDuration) % GwenSequence.Length;
            int frameIdx = GwenSequence[seqIdx];
            if (frameIdx != _lastGwenFrameIndex)
            {
                _lastGwenFrameIndex = frameIdx;
                _framePopTimer = 0.16;
                ApplyCurrentSprite(frameIdx);
            }

            // Cute cartoon squash & bounce on frame switch + subtle idle sway
            double pop = _framePopTimer > 0 ? Math.Sin((_framePopTimer / 0.16) * Math.PI) * 0.06 : 0.0;
            double bob = Math.Sin(t * 4.2) * 0.02;
            BreathScale.ScaleY = 1.0 + bob - pop;
            BreathScale.ScaleX = 1.0 - bob * 0.5 + pop * 0.8;
            BreathRotate.Angle = frameIdx == 2 ? Math.Sin(t * 14.0) * 2.2 : Math.Sin(t * 3.0) * 1.4;
            ShiverTransform.X = 0;
            GroundAura.Opacity = 0.55 + Math.Sin(t * 2.8) * 0.25;
            return;
        }

        // Yasuo Dying: Ragged, exhausted breathing cadence
        double breath = Math.Sin(t * 2.6) * 0.72 + Math.Sin(t * 5.3) * 0.28;
        BreathScale.ScaleY = 1.0 + breath * 0.028;
        BreathScale.ScaleX = 1.0 - breath * 0.014;
        BreathRotate.Angle = breath * 1.3;

        double shiverCycle = t % 4.5;
        ShiverTransform.X = shiverCycle < 0.35 ? Math.Sin(t * 65.0) * 1.0 : 0;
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
