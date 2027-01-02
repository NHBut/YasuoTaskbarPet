using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using YasuoTaskbarPet.Engine;
using YasuoTaskbarPet.Models;
using YasuoTaskbarPet.Services;
using Color = System.Windows.Media.Color;

namespace YasuoTaskbarPet.Controls;

public enum PetMotionState
{
    Walk,
    Flute,
    Chase,
    DashE,
    StabQ,
    CastQ3,
    UltR,
    Finisher,
    Kneel
}

public enum EnemyKind
{
    Teemo,
    CannonMinion,
    ScuttleCrab,
    TargetDummy
}

public partial class YasuoChibiCanvas : System.Windows.Controls.UserControl
{
    private readonly ParticleSystem _particleSystem = new(240, 170);
    private readonly Stopwatch _stopwatch = new();
    private readonly BitmapImage[] _gwenFrames = new BitmapImage[4];
    private readonly BitmapImage[] _yasuoFrames = new BitmapImage[18]; // 0-7 run, 8 idle, 9 windup, 10-11 dash, 12-14 stab, 15 q3, 16 jump, 17 kneel
    private readonly Dictionary<EnemyKind, BitmapImage> _enemyImages = [];

    private double _lastTimestampSeconds;
    private double _elapsedSeconds;
    private double _quoteRemaining;
    private double _masteryRemaining;
    private bool _isRunning;
    private int _lastSpriteIndex = -1;
    private double _stateTimer = 2.5;
    private double _encounterCooldown = 3.0;
    private double _walkAnim;
    private int _qStacks;

    // Local enemy state inside the 240x170 arena
    private EnemyKind? _activeEnemy;
    private double _enemyX;
    private double _enemyY;
    private double _enemyVy;
    private bool _enemyAirborne;
    private double _enemyRot;

    // Tornado VFX inside arena
    private bool _tornadoActive;
    private double _tornadoX;
    private double _tornadoVx;
    private double _tornadoAge;

    private sealed class ShockwaveVfx { public double X, Y, R, MaxR, Age, Life; public Color Color; }
    private sealed class FloatTextVfx { public string Text = ""; public double X, Y, Age, Life; public Color Color; }
    private sealed class SlashVfx { public double X, Y, Angle, Radius, Age, Life; public Color Color; }
    private sealed class BurstParticleVfx { public double X, Y, Vx, Vy, Size, Age, Life; public Color Color; }
    private sealed class KnockedFileVfx { public RealFileEntry Entry = new("File", null, "📁"); public double X, Y, Vx, Vy, Rot, VRot, Age, Life; }
    private readonly List<ShockwaveVfx> _shockwaves = [];
    private readonly List<FloatTextVfx> _floats = [];
    private readonly List<SlashVfx> _slashes = [];
    private readonly List<BurstParticleVfx> _vfxParticles = [];
    private readonly List<KnockedFileVfx> _knockedFiles = [];
    private readonly List<RealFileEntry> _realFiles = [];
    private double _slashSpawnAccum;

    public event Action<double>? HorizontalMoveRequested;

    private static readonly string[] YasuoQuotes =
    [
        "Hyaa!!",
        "Gió Cuối Cùng!!",
        "0/10 powerspike...",
        "Gió... lạnh quá...",
        "Còn... 1 giây hồi chiêu..."
    ];

    private static readonly string[] GwenQuotes =
    [
        "Xoẹt xoẹt!",
        "Hết chỉ mất rồi...",
        "Sương Lam bảo vệ!",
        "Mệt quá đi mất!"
    ];

    private static readonly Color[] LeafColors =
    [
        Color.FromRgb(234, 88, 12),
        Color.FromRgb(220, 38, 38),
        Color.FromRgb(245, 158, 11)
    ];

    public bool IsPaused { get; set; }
    public bool IsRoaming { get; set; } = true;
    public int FacingDirection { get; set; } = 1;
    public PetMotionState MotionState { get; private set; } = PetMotionState.Walk;

    private CharacterKind _character = CharacterKind.YasuoDying;
    public CharacterKind Character
    {
        get => _character;
        set
        {
            if (_character == value) return;
            _character = value;
            _lastSpriteIndex = -1;
            ApplySprite(0);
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
            _gwenFrames[i] = LoadEmbeddedImage($"pack://application:,,,/Assets/gwen_frame_{i + 1}.png");
        string[] names = { "run1","run2","run3","run4","run5","run6","run7","run8","idle","windup","dash1","dash2","stab1","stab2","stab3","q3","jump","kneel" };
        for (int i = 0; i < names.Length; i++)
            _yasuoFrames[i] = LoadEmbeddedImage($"pack://application:,,,/Assets/y_{names[i]}.png");

        _enemyImages[EnemyKind.Teemo] = LoadEmbeddedImage("pack://application:,,,/Assets/enemy_teemo.png");
        _enemyImages[EnemyKind.CannonMinion] = LoadEmbeddedImage("pack://application:,,,/Assets/enemy_cannon.png");
        _enemyImages[EnemyKind.ScuttleCrab] = LoadEmbeddedImage("pack://application:,,,/Assets/enemy_crab.png");
        _enemyImages[EnemyKind.TargetDummy] = LoadEmbeddedImage("pack://application:,,,/Assets/enemy_dummy.png");

        _realFiles.AddRange(DesktopFileIconService.LoadRealEntries(16));

        ApplySprite(0);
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

    public void SpawnEnemy(EnemyKind kind)
    {
        _activeEnemy = kind;
        _enemyX = FacingDirection > 0 ? 55 : -55;
        _enemyY = 0;
        _enemyVy = 0;
        _enemyAirborne = false;
        _enemyRot = 0;

        EnemySprite.Source = _enemyImages[kind];
        EnemySprite.Visibility = Visibility.Visible;
        EnemyFacingScale.ScaleX = FacingDirection > 0 ? 1 : -1;

        MotionState = PetMotionState.Chase;
        _stateTimer = 2.0;
    }

    public void TriggerFullCombo()
    {
        if (MotionState == PetMotionState.UltR) return;
        if (_activeEnemy is null)
        {
            SpawnEnemy(EnemyKind.TargetDummy);
        }
        else
        {
            _enemyY = 0;
            _enemyVy = 0;
            _enemyAirborne = false;
            _enemyRot = 0;
        }
        _qStacks = 2;
        MotionState = PetMotionState.DashE;
        _stateTimer = 0.28;
        ShowQuote("Hyaa!!");
    }

    public void PlayFluteAndMastery()
    {
        _masteryRemaining = 2.2;
        MasteryBadge.Visibility = Visibility.Visible;
        if (Character == CharacterKind.YasuoDying)
        {
            MotionState = PetMotionState.Flute;
            _stateTimer = 2.8;
            ShowQuote("♪ ♫ Sáo trúc...");
        }
        else
        {
            ShowQuote("Xoẹt xoẹt!");
        }
    }

    public void ShowRandomQuote()
    {
        var pool = Character == CharacterKind.GwenMiniCartoon ? GwenQuotes : YasuoQuotes;
        ShowQuote(pool[Random.Shared.Next(pool.Length)]);
    }

    private void ShowQuote(string text)
    {
        QuoteText.Text = text;
        QuoteBubble.Visibility = Visibility.Visible;
        _quoteRemaining = 2.2;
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
        UpdateStateMachine(dt);
        UpdateEnemyAndTornado(dt);
        UpdateCharacterAnimation(_elapsedSeconds);
        _particleSystem.Update(dt);

        for (int i = _shockwaves.Count - 1; i >= 0; i--)
        {
            _shockwaves[i].Age += dt;
            if (_shockwaves[i].Age >= _shockwaves[i].Life) _shockwaves.RemoveAt(i);
        }
        for (int i = _floats.Count - 1; i >= 0; i--)
        {
            _floats[i].Age += dt;
            _floats[i].Y -= 32.0 * dt;
            if (_floats[i].Age >= _floats[i].Life) _floats.RemoveAt(i);
        }
        for (int i = _slashes.Count - 1; i >= 0; i--)
        {
            _slashes[i].Age += dt;
            if (_slashes[i].Age >= _slashes[i].Life) _slashes.RemoveAt(i);
        }
        for (int i = _vfxParticles.Count - 1; i >= 0; i--)
        {
            var vp = _vfxParticles[i];
            vp.Age += dt;
            vp.X += vp.Vx * dt;
            vp.Y += vp.Vy * dt;
            if (vp.Age >= vp.Life) _vfxParticles.RemoveAt(i);
        }
        for (int i = _knockedFiles.Count - 1; i >= 0; i--)
        {
            var kf = _knockedFiles[i];
            kf.Age += dt;
            (kf.X, kf.Y, kf.Vy, kf.Rot) = ComboPhysics.StepKnockedFile(kf.X, kf.Y, kf.Vx, kf.Vy, kf.Rot, kf.VRot, dt);
            if (kf.Y > 152 || kf.Age >= kf.Life) _knockedFiles.RemoveAt(i);
        }

        if (MotionState == PetMotionState.UltR)
        {
            _slashSpawnAccum += dt;
            if (_slashSpawnAccum >= 0.045)
            {
                _slashSpawnAccum = 0;
                double ex = 120 + _enemyX;
                double ey = 96;
                _slashes.Add(new SlashVfx
                {
                    X = ex + (Random.Shared.NextDouble() - 0.5) * 26,
                    Y = ey + (Random.Shared.NextDouble() - 0.5) * 26,
                    Angle = Random.Shared.NextDouble() * 360.0,
                    Radius = 46,
                    Age = 0,
                    Life = 0.22,
                    Color = Random.Shared.NextDouble() < 0.55 ? Color.FromRgb(253, 224, 71) : Color.FromRgb(56, 189, 248)
                });
                _vfxParticles.Add(new BurstParticleVfx
                {
                    X = ex, Y = ey,
                    Vx = (Random.Shared.NextDouble() - 0.5) * 160,
                    Vy = (Random.Shared.NextDouble() - 0.5) * 160,
                    Size = 4.5, Age = 0, Life = 0.32,
                    Color = Color.FromRgb(253, 224, 71)
                });
            }
        }
        else if (MotionState == PetMotionState.Finisher && Random.Shared.NextDouble() < 0.4)
        {
            _vfxParticles.Add(new BurstParticleVfx
            {
                X = 120 + (Random.Shared.NextDouble() - 0.5) * 44,
                Y = 148,
                Vx = (Random.Shared.NextDouble() - 0.5) * 20,
                Vy = -55 - Random.Shared.NextDouble() * 35,
                Size = 3.5, Age = 0, Life = 0.5,
                Color = Color.FromRgb(125, 211, 252)
            });
        }

        double shadowScale = Math.Max(0.45, 1.0 + PetTranslate.Y / 100.0);
        GroundShadow.Width = 54 * shadowScale;
        Canvas.SetLeft(GroundShadow, 120 + PetTranslate.X - GroundShadow.Width / 2);

        RenderParticles();

        if (_quoteRemaining > 0)
        {
            _quoteRemaining -= dt;
            Canvas.SetTop(QuoteBubble, 2);
            if (_quoteRemaining <= 0) QuoteBubble.Visibility = Visibility.Collapsed;
        }

        if (_masteryRemaining > 0)
        {
            _masteryRemaining -= dt;
            double baseTop = _quoteRemaining > 0 ? 28.0 : 12.0;
            Canvas.SetTop(MasteryBadge, baseTop + Math.Sin(_elapsedSeconds * 8.0) * 3.0);
            if (_masteryRemaining <= 0) MasteryBadge.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateStateMachine(double dt)
    {
        if (!IsRoaming && _activeEnemy is null && MotionState == PetMotionState.Walk)
        {
            MotionState = PetMotionState.Kneel;
            return;
        }

        _stateTimer -= dt;

        if (MotionState == PetMotionState.Walk)
        {
            _walkAnim += dt * 9.5;
            if (IsRoaming)
            {
                double speed = Character == CharacterKind.GwenMiniCartoon ? 58.0 : 68.0;
                HorizontalMoveRequested?.Invoke(FacingDirection * speed * dt);
            }

            _encounterCooldown -= dt;
            if (_encounterCooldown <= 0)
            {
                var kinds = Enum.GetValues<EnemyKind>();
                SpawnEnemy(kinds[Random.Shared.Next(kinds.Length)]);
                _encounterCooldown = 5.5 + Random.Shared.NextDouble() * 3.0;
                return;
            }

            if (_stateTimer <= 0)
            {
                MotionState = Character == CharacterKind.YasuoDying ? PetMotionState.Flute : PetMotionState.Kneel;
                _stateTimer = 2.2;
            }
        }
        else if (MotionState == PetMotionState.Flute)
        {
            if (_stateTimer <= 0)
            {
                MotionState = PetMotionState.Walk;
                _stateTimer = 2.4;
            }
        }
        else if (MotionState == PetMotionState.Chase)
        {
            if (_activeEnemy is null) { MotionState = PetMotionState.Walk; _stateTimer = 2.0; return; }
            _walkAnim += dt * 11.0;
            if (_stateTimer <= 1.2)
            {
                MotionState = PetMotionState.DashE;
                _stateTimer = 0.25;
            }
        }
        else if (MotionState == PetMotionState.DashE)
        {
            if (IsRoaming)
            {
                HorizontalMoveRequested?.Invoke(FacingDirection * 180.0 * dt);
            }
            if (_stateTimer <= 0)
            {
                if (Character == CharacterKind.GwenMiniCartoon)
                {
                    MotionState = PetMotionState.StabQ;
                    _stateTimer = 0.65;
                    ShowQuote("Xoẹt xoẹt!");
                    ClearEnemyWithMastery();
                }
                else if (_qStacks >= 2)
                {
                    _qStacks = 0;
                    MotionState = PetMotionState.CastQ3;
                    _stateTimer = 1.45;
                    ShowQuote("Hyaa!!");
                    _tornadoActive = true;
                    _tornadoX = 120 + FacingDirection * 18;
                    _tornadoVx = FacingDirection * 210;
                    _tornadoAge = 0;
                    _shockwaves.Add(new ShockwaveVfx { X = 120 + FacingDirection * 16, Y = 126, R = 6, MaxR = 48, Age = 0, Life = 0.35, Color = Color.FromRgb(125, 211, 252) });
                    KnockUpFiles(120 + FacingDirection * 32, 3);
                }
                else
                {
                    _qStacks++;
                    MotionState = PetMotionState.StabQ;
                    _stateTimer = 0.32;
                    _slashes.Add(new SlashVfx
                    {
                        X = 120 + FacingDirection * 36,
                        Y = 112,
                        Angle = FacingDirection > 0 ? -15 : 165,
                        Radius = 42,
                        Age = 0,
                        Life = 0.24,
                        Color = Color.FromRgb(56, 189, 248)
                    });
                    if (_activeEnemy is not null)
                    {
                        _floats.Add(new FloatTextVfx { Text = $"-{120 + _qStacks * 35}", X = 120 + _enemyX, Y = 86, Age = 0, Life = 1.0, Color = Color.FromRgb(125, 211, 252) });
                    }
                }
            }
        }
        else if (MotionState == PetMotionState.StabQ)
        {
            if (_stateTimer <= 0)
            {
                MotionState = _activeEnemy is not null ? PetMotionState.DashE : PetMotionState.Walk;
                _stateTimer = 0.28;
            }
        }
        else if (MotionState == PetMotionState.CastQ3)
        {
            if (_activeEnemy is not null && _enemyAirborne)
            {
                MotionState = PetMotionState.UltR;
                _stateTimer = 0.9;
                _enemyY = -56;
                _enemyVy = 0;
                _shockwaves.Add(new ShockwaveVfx { X = 120 + _enemyX, Y = 92, R = 8, MaxR = 72, Age = 0, Life = 0.38, Color = Color.FromRgb(253, 224, 71) });
                ShowQuote("Gió Cuối Cùng!!");
            }
            else if (_stateTimer <= 0)
            {
                MotionState = PetMotionState.Walk;
                _stateTimer = 2.0;
            }
        }
        else if (MotionState == PetMotionState.UltR)
        {
            if (_activeEnemy is not null)
            {
                _enemyY = -56;
                _enemyVy = 0;
            }
            if (_stateTimer <= 0)
            {
                if (_activeEnemy is not null)
                {
                    string bonus = _activeEnemy == EnemyKind.CannonMinion ? "+60g 💰" : "Hạ gục! ✨";
                    _floats.Add(new FloatTextVfx { Text = bonus, X = 120 + _enemyX, Y = 78, Age = 0, Life = 1.2, Color = Color.FromRgb(253, 224, 71) });
                    _shockwaves.Add(new ShockwaveVfx { X = 120 + _enemyX, Y = 148, R = 10, MaxR = 82, Age = 0, Life = 0.4, Color = Color.FromRgb(56, 189, 248) });
                    KnockUpFiles(120 + _enemyX, 5);
                }
                ClearEnemyWithMastery();
                MotionState = PetMotionState.Finisher;
                _stateTimer = 1.9;
                string[] winQuotes = ["Một nhát, một mạng. ⚔️", "Gió luôn ở bên ta. 🌪️", "Chết theo cơn gió! ⚡"];
                ShowQuote(winQuotes[Random.Shared.Next(winQuotes.Length)]);
            }
        }
        else if (MotionState == PetMotionState.Finisher)
        {
            if (_stateTimer <= 0)
            {
                MotionState = PetMotionState.Walk;
                _stateTimer = 2.4;
                if (Random.Shared.NextDouble() < 0.45) FacingDirection *= -1;
            }
        }
        else if (MotionState == PetMotionState.Kneel)
        {
            if (_stateTimer <= 0)
            {
                MotionState = PetMotionState.Walk;
                _stateTimer = 2.6;
                if (Random.Shared.NextDouble() < 0.45) FacingDirection *= -1;
            }
        }
    }

    private void KnockUpFiles(double originX, int count)
    {
        if (_realFiles.Count == 0) return;
        for (int i = 0; i < count; i++)
        {
            double offset = (i - (count - 1) / 2.0) * 28.0;
            var entry = _realFiles[Random.Shared.Next(_realFiles.Count)];
            _knockedFiles.Add(new KnockedFileVfx
            {
                Entry = entry,
                X = Math.Clamp(originX + offset, 26, 214),
                Y = 146,
                Vx = offset * 1.3 + (Random.Shared.NextDouble() - 0.5) * 40,
                Vy = -265 - Random.Shared.NextDouble() * 95,
                Rot = 0,
                VRot = (Random.Shared.NextDouble() - 0.5) * 620,
                Age = 0,
                Life = 1.25
            });
        }
    }

    private void ClearEnemyWithMastery()
    {
        _activeEnemy = null;
        _enemyAirborne = false;
        EnemySprite.Visibility = Visibility.Collapsed;
        _masteryRemaining = 2.2;
        MasteryBadge.Visibility = Visibility.Visible;
    }

    private void UpdateEnemyAndTornado(double dt)
    {
        if (_tornadoActive)
        {
            _tornadoAge += dt;
            _tornadoX += _tornadoVx * dt;
            double enemyScreenX = 120 + _enemyX;
            if (_activeEnemy is not null && ComboPhysics.IsTornadoHit(_tornadoX, enemyScreenX, _enemyAirborne))
            {
                _enemyAirborne = true;
                _enemyVy = -280;
                _floats.Add(new FloatTextVfx { Text = "Hất tung!", X = enemyScreenX, Y = 86, Age = 0, Life = 1.0, Color = Color.FromRgb(125, 211, 252) });
            }
            if (_tornadoAge > 1.2 || _tornadoX < -25 || _tornadoX > 265)
            {
                _tornadoActive = false;
            }
        }

        if (_activeEnemy is not null)
        {
            if (_enemyAirborne && MotionState != PetMotionState.UltR)
            {
                _enemyVy += 520 * dt;
                _enemyY += _enemyVy * dt;
                _enemyRot += 360 * dt;
                if (_enemyY >= 0)
                {
                    _enemyY = 0; _enemyVy = 0; _enemyAirborne = false; _enemyRot = 0;
                }
            }
            Canvas.SetLeft(EnemySprite, 82 + _enemyX);
            EnemyTranslate.Y = _enemyY;
            EnemyRotate.Angle = _enemyRot;
        }
    }

    private void ApplySprite(int idx)
    {
        if (Character == CharacterKind.GwenMiniCartoon)
        {
            YasuoSprite.Source = _gwenFrames[Math.Clamp(idx, 0, 3)];
        }
        else
        {
            YasuoSprite.Source = _yasuoFrames[Math.Clamp(idx, 0, 17)];
        }
    }

    private void UpdateCharacterAnimation(double t)
    {
        FacingScale.ScaleX = FacingDirection;

        int spriteIdx;
        if (Character == CharacterKind.GwenMiniCartoon)
        {
            spriteIdx = MotionState switch
            {
                PetMotionState.Walk or PetMotionState.Chase or PetMotionState.DashE => ((int)_walkAnim) % 2,
                PetMotionState.StabQ => 2,
                _ => 3
            };
        }
        else
        {
            int tick = (int)(t * 14.0);
            spriteIdx = MotionState switch
            {
                PetMotionState.Walk or PetMotionState.Chase => ((int)_walkAnim) % 8,
                PetMotionState.DashE => 10 + (tick % 2),
                PetMotionState.StabQ => 12 + (tick % 3),
                PetMotionState.CastQ3 => 15,
                PetMotionState.UltR => tick % 2 == 0 ? 16 : 14,
                PetMotionState.Finisher or PetMotionState.Flute => 8,
                _ => 17 // Kneel 0/10
            };
        }

        if (spriteIdx != _lastSpriteIndex)
        {
            _lastSpriteIndex = spriteIdx;
            ApplySprite(spriteIdx);
        }

        if (MotionState == PetMotionState.UltR)
        {
            PetTranslate.X = _enemyX + Math.Sin(t * 26.0) * 12.0;
            PetTranslate.Y = -54.0 + Math.Cos(t * 22.0) * 6.0;
            BreathScale.ScaleX = 1.0;
            BreathScale.ScaleY = 1.0;
            BreathRotate.Angle = 0;
        }
        else if (MotionState == PetMotionState.DashE)
        {
            PetTranslate.X = FacingDirection * 14.0;
            PetTranslate.Y = 0;
        }
        else if (MotionState == PetMotionState.Walk || MotionState == PetMotionState.Chase)
        {
            PetTranslate.X = 0;
            PetTranslate.Y = -Math.Abs(Math.Sin((_walkAnim % 4) * Math.PI / 4.0)) * 2.5;
            BreathScale.ScaleX = 1.0;
            BreathScale.ScaleY = 1.0;
            BreathRotate.Angle = 0;
        }
        else
        {
            PetTranslate.X = 0;
            PetTranslate.Y = 0;
            double breath = Math.Sin(t * 2.8) * 0.7 + Math.Sin(t * 5.4) * 0.3;
            BreathScale.ScaleY = 1.0 + breath * 0.025;
            BreathScale.ScaleX = 1.0 - breath * 0.012;
            BreathRotate.Angle = breath * 1.1;
        }
    }

    private void RenderParticles()
    {
        BackParticleLayer.Children.Clear();
        FrontParticleLayer.Children.Clear();

        if (MotionState == PetMotionState.DashE)
        {
            for (int g = 1; g <= 2; g++)
            {
                var ghost = new System.Windows.Controls.Image
                {
                    Source = _yasuoFrames[11],
                    Width = 112,
                    Height = 112,
                    Opacity = 0.28 / g,
                    RenderTransform = new ScaleTransform(FacingDirection, 1, 56, 56)
                };
                RenderOptions.SetBitmapScalingMode(ghost, BitmapScalingMode.HighQuality);
                Canvas.SetLeft(ghost, 64 - FacingDirection * g * 18);
                Canvas.SetTop(ghost, 48);
                BackParticleLayer.Children.Add(ghost);
            }
        }

        if (_tornadoActive)
        {
            var funnel = new Polygon
            {
                Points = new PointCollection
                {
                    new System.Windows.Point(_tornadoX - 10, 154),
                    new System.Windows.Point(_tornadoX - 32, 60),
                    new System.Windows.Point(_tornadoX + 32, 60),
                    new System.Windows.Point(_tornadoX + 10, 154)
                },
                Fill = new LinearGradientBrush(
                    Color.FromArgb(25, 224, 242, 254),
                    Color.FromArgb(100, 56, 189, 248),
                    90),
                Effect = new DropShadowEffect { Color = Color.FromRgb(56, 189, 248), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.9 }
            };
            FrontParticleLayer.Children.Add(funnel);

            for (int r = 0; r < 9; r++)
            {
                double frac = r / 8.0;
                double rx = 8 + frac * 22 + Math.Sin(_tornadoAge * 18 + r * 0.9) * 3;
                double xShift = Math.Sin(_tornadoAge * 14 + r) * 2.5;
                var ring = new Ellipse
                {
                    Width = rx * 2,
                    Height = 7,
                    Stroke = new SolidColorBrush(r % 2 == 0
                        ? Color.FromRgb(224, 242, 254)
                        : Color.FromRgb(56, 189, 248)),
                    StrokeThickness = 2.6 - frac * 0.7,
                    Opacity = 0.9
                };
                Canvas.SetLeft(ring, _tornadoX + xShift - rx);
                Canvas.SetTop(ring, 148 - frac * 78);
                FrontParticleLayer.Children.Add(ring);
            }
        }

        if (MotionState == PetMotionState.Finisher)
        {
            double gx = 120 + FacingDirection * 18;
            double gy = 114;
            double s = 9 + Math.Sin(_elapsedSeconds * 18) * 3.5;
            var star = new Polygon
            {
                Points = new PointCollection
                {
                    new System.Windows.Point(0, -s), new System.Windows.Point(2.5, -2.5),
                    new System.Windows.Point(s, 0), new System.Windows.Point(2.5, 2.5),
                    new System.Windows.Point(0, s), new System.Windows.Point(-2.5, 2.5),
                    new System.Windows.Point(-s, 0), new System.Windows.Point(-2.5, -2.5)
                },
                Fill = new SolidColorBrush(Color.FromRgb(254, 240, 138)),
                Stroke = new SolidColorBrush(Color.FromRgb(253, 224, 71)),
                StrokeThickness = 1,
                Effect = new DropShadowEffect { Color = Color.FromRgb(253, 224, 71), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.95 }
            };
            Canvas.SetLeft(star, gx);
            Canvas.SetTop(star, gy);
            FrontParticleLayer.Children.Add(star);
        }

        foreach (var sl in _slashes)
        {
            double p = sl.Age / sl.Life;
            double fade = Math.Max(0, 1.0 - p);
            double scale = 0.85 + p * 0.35;
            var holder = new Canvas
            {
                Width = 100,
                Height = 100,
                Opacity = fade,
                IsHitTestVisible = false,
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new TransformGroup
                {
                    Children = { new ScaleTransform(scale, scale), new RotateTransform(sl.Angle) }
                }
            };
            var halo = new Path
            {
                Data = Geometry.Parse("M 18,-42 A 46,46 0 0 1 18,42 Q 34,0 18,-42 Z"),
                Stroke = new SolidColorBrush(sl.Color),
                StrokeThickness = 8,
                Opacity = 0.32
            };
            var outer = new Path
            {
                Data = Geometry.Parse("M 18,-42 A 46,46 0 0 1 18,42 Q 34,0 18,-42 Z"),
                Fill = new SolidColorBrush(sl.Color),
                Effect = new DropShadowEffect { Color = sl.Color, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.95 }
            };
            var inner = new Path
            {
                Data = Geometry.Parse("M 20,-32 A 40,40 0 0 1 20,32 Q 36,0 20,-32 Z"),
                Fill = System.Windows.Media.Brushes.White,
                Opacity = 0.85
            };
            Canvas.SetLeft(halo, 50);
            Canvas.SetTop(halo, 50);
            Canvas.SetLeft(outer, 50);
            Canvas.SetTop(outer, 50);
            Canvas.SetLeft(inner, 50);
            Canvas.SetTop(inner, 50);
            holder.Children.Add(halo);
            holder.Children.Add(outer);
            holder.Children.Add(inner);
            Canvas.SetLeft(holder, sl.X - 50);
            Canvas.SetTop(holder, sl.Y - 50);
            FrontParticleLayer.Children.Add(holder);
        }

        foreach (var kf in _knockedFiles)
        {
            var stack = new StackPanel
            {
                RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
                RenderTransform = new RotateTransform(kf.Rot)
            };

            UIElement iconVisual = kf.Entry.Icon is not null
                ? new System.Windows.Controls.Image
                {
                    Source = kf.Entry.Icon,
                    Width = 22,
                    Height = 22,
                    Stretch = Stretch.Uniform
                }
                : new TextBlock
                {
                    Text = kf.Entry.FallbackEmoji,
                    FontSize = 13,
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = System.Windows.VerticalAlignment.Center
                };

            var card = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(Color.FromArgb(225, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(165, 125, 211, 252)),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Child = iconVisual
            };
            stack.Children.Add(card);
            stack.Children.Add(new TextBlock
            {
                Text = kf.Entry.Name,
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 8.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 3, ShadowDepth = 0, Opacity = 1.0 }
            });

            Canvas.SetLeft(stack, kf.X - 18);
            Canvas.SetTop(stack, kf.Y - 14);
            FrontParticleLayer.Children.Add(stack);
        }

        if (_activeEnemy is not null)
        {
            double ex = 120 + _enemyX;
            double ey = 72 + _enemyY;
            var hpBg = new Border
            {
                Width = 34, Height = 5,
                Background = new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)),
                Child = new Border { Width = 32, Height = 3, Background = new SolidColorBrush(Color.FromRgb(239, 68, 68)), HorizontalAlignment = System.Windows.HorizontalAlignment.Left }
            };
            Canvas.SetLeft(hpBg, ex - 17);
            Canvas.SetTop(hpBg, ey);
            FrontParticleLayer.Children.Add(hpBg);
        }

        foreach (var vp in _vfxParticles)
        {
            double p = vp.Age / vp.Life;
            var dot = new Ellipse
            {
                Width = vp.Size * 2,
                Height = vp.Size * 2,
                Fill = new SolidColorBrush(vp.Color),
                Opacity = Math.Max(0, 1.0 - p)
            };
            Canvas.SetLeft(dot, vp.X - vp.Size);
            Canvas.SetTop(dot, vp.Y - vp.Size);
            FrontParticleLayer.Children.Add(dot);
        }

        foreach (var sw in _shockwaves)
        {
            double p = sw.Age / sw.Life;
            double r = sw.R + (sw.MaxR - sw.R) * (1 - Math.Pow(1 - p, 3));
            var ring = new Ellipse
            {
                Width = r * 2,
                Height = r * 0.72,
                Stroke = new SolidColorBrush(sw.Color),
                StrokeThickness = 2.5 * (1 - p) + 0.8,
                Opacity = Math.Max(0, (1 - p) * 0.85),
                Effect = new DropShadowEffect { Color = sw.Color, BlurRadius = 10, ShadowDepth = 0, Opacity = 0.85 }
            };
            Canvas.SetLeft(ring, sw.X - r);
            Canvas.SetTop(ring, sw.Y - r * 0.36);
            FrontParticleLayer.Children.Add(ring);
        }

        foreach (var f in _floats)
        {
            double p = f.Age / f.Life;
            var tb = new TextBlock
            {
                Text = f.Text,
                Foreground = new SolidColorBrush(f.Color),
                FontWeight = FontWeights.ExtraBold,
                FontSize = 12,
                Opacity = Math.Max(0, 1 - p * p),
                Effect = new DropShadowEffect { Color = Color.FromRgb(15, 23, 42), BlurRadius = 3, ShadowDepth = 0, Opacity = 1.0 }
            };
            Canvas.SetLeft(tb, f.X - 26);
            Canvas.SetTop(tb, f.Y);
            FrontParticleLayer.Children.Add(tb);
        }

        foreach (var p in _particleSystem.Particles)
        {
            double opacity = p.Opacity;
            if (opacity <= 0.02 || p.Kind != ParticleKind.SpiritWisp) continue;

            var wisp = new Ellipse
            {
                Width = Math.Max(2.5, p.Size * 0.7),
                Height = Math.Max(2.5, p.Size * 0.7),
                Fill = new SolidColorBrush(Color.FromRgb(186, 230, 253)),
                Opacity = opacity * 0.55
            };
            Canvas.SetLeft(wisp, p.X);
            Canvas.SetTop(wisp, p.Y);
            BackParticleLayer.Children.Add(wisp);
        }
    }
}
