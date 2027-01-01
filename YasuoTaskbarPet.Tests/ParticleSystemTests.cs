using Xunit;
using YasuoTaskbarPet.Engine;
using YasuoTaskbarPet.Models;

namespace YasuoTaskbarPet.Tests;

public class ParticleSystemTests
{
    [Fact]
    public void Update_SpawnsAndExpiresParticlesWithinCap()
    {
        var ps = new ParticleSystem(160, 140, seed: 42)
        {
            Intensity = WindIntensity.Storm
        };

        for (int i = 0; i < 300; i++)
        {
            ps.Update(1.0 / 60.0);
            Assert.True(ps.Particles.Count <= ParticleSystem.MaxParticles);
        }

        Assert.NotEmpty(ps.Particles);

        ps.Clear();
        Assert.Empty(ps.Particles);
    }

    [Fact]
    public void ParticleOpacity_FadesInAndOut()
    {
        var p = new Particle
        {
            Kind = ParticleKind.SpiritWisp,
            Lifetime = 1.0,
            Age = 0.0
        };
        Assert.Equal(0.0, p.Opacity, 3);

        p.Age = 0.5;
        Assert.True(p.Opacity > 0.5);

        p.Age = 1.0;
        Assert.Equal(0.0, p.Opacity, 3);
    }
}
