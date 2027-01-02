using System.IO;

namespace YasuoTaskbarPet.Engine;

public static class ComboPhysics
{
    public static bool IsTornadoHit(double tornadoX, double enemyScreenX, bool alreadyAirborne, double hitRadius = 38.0)
        => !alreadyAirborne && Math.Abs(tornadoX - enemyScreenX) < hitRadius;

    public static (double X, double Y, double Vy, double Rot) StepKnockedFile(
        double x, double y, double vx, double vy, double rot, double vRot, double dt, double gravity = 740.0)
    {
        double nextVy = vy + gravity * dt;
        double nextX = x + vx * dt;
        double nextY = y + nextVy * dt;
        double nextRot = rot + vRot * dt;
        return (nextX, nextY, nextVy, nextRot);
    }

    public static string SanitizeFileDisplayName(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "File";
        string leaf = path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
        string name = Path.GetFileNameWithoutExtension(leaf);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = leaf;
        }
        if (string.IsNullOrWhiteSpace(name)) return "File";
        return name.Length > 12 ? name[..11] + "…" : name;
    }
}
