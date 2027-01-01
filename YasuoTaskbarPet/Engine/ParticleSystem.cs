using YasuoTaskbarPet.Models;

namespace YasuoTaskbarPet.Engine;

public enum ParticleKind
{
    Leaf,
    WindStreak,
    SpiritWisp
}

public sealed class Particle
{
    public ParticleKind Kind { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Vx { get; set; }
    public double Vy { get; set; }
    public double Size { get; set; }
    public double Angle { get; set; }
    public double AngularVelocity { get; set; }
    public double Age { get; set; }
    public double Lifetime { get; set; }
    public double Phase { get; set; }
    public int ColorVariant { get; set; }

    public double NormalizedAge => Lifetime > 0 ? Math.Clamp(Age / Lifetime, 0.0, 1.0) : 1.0;

    public double Opacity
    {
        get
        {
            double t = NormalizedAge;
            // Smooth fade-in (first 15%) and fade-out (last 35%)
            double fadeIn = Math.Clamp(t / 0.15, 0.0, 1.0);
            double fadeOut = Math.Clamp((1.0 - t) / 0.35, 0.0, 1.0);
            double baseAlpha = Kind switch
            {
                ParticleKind.WindStreak => 0.45,
                ParticleKind.SpiritWisp => 0.65,
                _ => 0.88
            };
            return baseAlpha * fadeIn * fadeOut;
        }
    }
}

public sealed class ParticleSystem
{
    private readonly List<Particle> _particles = [];
    private readonly Random _rng;
    private double _leafAccumulator;
    private double _windAccumulator;
    private double _wispAccumulator;

    public const int MaxParticles = 45;

    public IReadOnlyList<Particle> Particles => _particles;
    public double Width { get; set; }
    public double Height { get; set; }
    public WindIntensity Intensity { get; set; } = WindIntensity.Normal;

    public ParticleSystem(double width = 160, double height = 140, int? seed = null)
    {
        Width = width;
        Height = height;
        _rng = seed.HasValue ? new Random(seed.Value) : new Random();
    }

    public void Clear()
    {
        _particles.Clear();
    }

    public void Update(double dt)
    {
        if (dt <= 0) return;
        dt = Math.Min(dt, 0.1); // Clamp large frame spikes

        double rateMultiplier = Intensity switch
        {
            WindIntensity.Low => 0.5,
            WindIntensity.Storm => 2.1,
            _ => 1.0
        };

        double speedMultiplier = Intensity switch
        {
            WindIntensity.Low => 0.7,
            WindIntensity.Storm => 1.65,
            _ => 1.0
        };

        // Spawn leaves
        _leafAccumulator += dt * 1.4 * rateMultiplier;
        while (_leafAccumulator >= 1.0)
        {
            _leafAccumulator -= 1.0;
            if (_particles.Count < MaxParticles)
            {
                SpawnLeaf(speedMultiplier);
            }
        }

        // Spawn wind streaks
        _windAccumulator += dt * 1.1 * rateMultiplier;
        while (_windAccumulator >= 1.0)
        {
            _windAccumulator -= 1.0;
            if (_particles.Count < MaxParticles)
            {
                SpawnWindStreak(speedMultiplier);
            }
        }

        // Spawn dying spirit wisps rising from Yasuo
        _wispAccumulator += dt * 1.8 * rateMultiplier;
        while (_wispAccumulator >= 1.0)
        {
            _wispAccumulator -= 1.0;
            if (_particles.Count < MaxParticles)
            {
                SpawnSpiritWisp();
            }
        }

        // Update existing particles
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age += dt;

            if (p.Age >= p.Lifetime)
            {
                _particles.RemoveAt(i);
                continue;
            }

            switch (p.Kind)
            {
                case ParticleKind.Leaf:
                    p.X += p.Vx * dt;
                    p.Y += (p.Vy + Math.Sin(p.Age * 3.5 + p.Phase) * 8.0) * dt;
                    p.Angle += p.AngularVelocity * dt;
                    break;

                case ParticleKind.WindStreak:
                    p.X += p.Vx * dt;
                    p.Y += Math.Sin(p.Age * 4.0 + p.Phase) * 4.0 * dt;
                    break;

                case ParticleKind.SpiritWisp:
                    p.X += (p.Vx + Math.Sin(p.Age * 3.0 + p.Phase) * 6.0) * dt;
                    p.Y += p.Vy * dt;
                    break;
            }
        }
    }

    private void SpawnLeaf(double speedMultiplier)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.Leaf,
            X = -8 + _rng.NextDouble() * (Width * 0.35),
            Y = _rng.NextDouble() * (Height * 0.65),
            Vx = (28 + _rng.NextDouble() * 32) * speedMultiplier,
            Vy = 8 + _rng.NextDouble() * 14,
            Size = 5 + _rng.NextDouble() * 4,
            Angle = _rng.NextDouble() * 360,
            AngularVelocity = (_rng.NextDouble() - 0.5) * 220,
            Lifetime = 2.4 + _rng.NextDouble() * 1.4,
            Phase = _rng.NextDouble() * Math.PI * 2,
            ColorVariant = _rng.Next(0, 3)
        });
    }

    private void SpawnWindStreak(double speedMultiplier)
    {
        _particles.Add(new Particle
        {
            Kind = ParticleKind.WindStreak,
            X = -25,
            Y = Height * 0.25 + _rng.NextDouble() * (Height * 0.62),
            Vx = (75 + _rng.NextDouble() * 55) * speedMultiplier,
            Vy = 0,
            Size = 22 + _rng.NextDouble() * 24,
            Lifetime = 1.2 + _rng.NextDouble() * 0.7,
            Phase = _rng.NextDouble() * Math.PI * 2,
            ColorVariant = 0
        });
    }

    private void SpawnSpiritWisp()
    {
        // Spawn around Yasuo's center-bottom area
        double centerX = Width * 0.5;
        double baseY = Height * 0.86;
        _particles.Add(new Particle
        {
            Kind = ParticleKind.SpiritWisp,
            X = centerX + (_rng.NextDouble() - 0.5) * 44,
            Y = baseY - _rng.NextDouble() * 14,
            Vx = (_rng.NextDouble() - 0.35) * 8,
            Vy = -(14 + _rng.NextDouble() * 16),
            Size = 2.5 + _rng.NextDouble() * 3.0,
            Lifetime = 1.4 + _rng.NextDouble() * 1.0,
            Phase = _rng.NextDouble() * Math.PI * 2,
            ColorVariant = _rng.Next(0, 2)
        });
    }
}
