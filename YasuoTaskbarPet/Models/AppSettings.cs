namespace YasuoTaskbarPet.Models;

public enum WindIntensity
{
    Low,
    Normal,
    Storm
}

public enum CharacterKind
{
    GwenMiniCartoon,
    YasuoDying
}

public sealed class AppSettings
{
    /// <summary>
    /// Normalized horizontal offset along the taskbar (0.0 = left, 1.0 = right).
    /// Null means default position near the system tray.
    /// </summary>
    public double? HorizontalRatio { get; set; }

    public double Scale { get; set; } = 1.0;

    public bool IsClickThrough { get; set; } = false;

    public bool IsPaused { get; set; } = false;

    public WindIntensity WindIntensity { get; set; } = WindIntensity.Normal;

    public bool ShowQuotesOnClick { get; set; } = true;

    public bool IsRoaming { get; set; } = true;

    public CharacterKind Character { get; set; } = CharacterKind.YasuoDying;
}
