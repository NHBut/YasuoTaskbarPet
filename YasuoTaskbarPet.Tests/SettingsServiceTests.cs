using System.IO;
using Xunit;
using YasuoTaskbarPet.Models;
using YasuoTaskbarPet.Services;

namespace YasuoTaskbarPet.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsAndClampsValues()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"yasuo_test_{Guid.NewGuid():N}");
        var filePath = Path.Combine(tempDir, "settings.json");

        try
        {
            var service = new SettingsService(filePath);
            var initial = service.Load();
            Assert.Equal(1.0, initial.Scale);

            service.Save(new AppSettings
            {
                HorizontalRatio = 1.5, // Should clamp to 1.0
                Scale = 5.0,           // Should clamp to 2.0
                IsClickThrough = true,
                IsPaused = true,
                WindIntensity = WindIntensity.Storm,
                ShowQuotesOnClick = false
            });

            var loaded = service.Load();
            Assert.Equal(1.0, loaded.HorizontalRatio);
            Assert.Equal(2.0, loaded.Scale);
            Assert.True(loaded.IsClickThrough);
            Assert.True(loaded.IsPaused);
            Assert.Equal(WindIntensity.Storm, loaded.WindIntensity);
            Assert.False(loaded.ShowQuotesOnClick);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
