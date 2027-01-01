using Xunit;
using YasuoTaskbarPet.Services;

namespace YasuoTaskbarPet.Tests;

public class TaskbarHelperTests
{
    [Fact]
    public void CalculateOverlayPosition_BottomTaskbar_PlacesYasuoFlushAboveTaskbar()
    {
        var taskbar = new TaskbarInfo(
            TaskbarEdge.Bottom,
            new PixelRect(0, 1032, 1920, 1080),
            new PixelRect(0, 0, 1920, 1032));

        var pos = TaskbarHelper.CalculateOverlayPosition(
            taskbar,
            overlayWidthDip: 160,
            overlayHeightDip: 140,
            dpiScaleX: 1.0,
            dpiScaleY: 1.0,
            horizontalRatio: 0.5,
            baselineOffsetDip: 10);

        Assert.Equal((1920 - 160) * 0.5, pos.X, 1);
        Assert.Equal(1032 - 140 + 10, pos.Y, 1);
    }

    [Fact]
    public void CalculateOverlayPosition_HighDpi_ScalesCoordinatesCorrectly()
    {
        var taskbar = new TaskbarInfo(
            TaskbarEdge.Bottom,
            new PixelRect(0, 2064, 3840, 2160),
            new PixelRect(0, 0, 3840, 2064));

        var pos = TaskbarHelper.CalculateOverlayPosition(
            taskbar,
            overlayWidthDip: 160,
            overlayHeightDip: 140,
            dpiScaleX: 1.5,
            dpiScaleY: 1.5,
            horizontalRatio: 1.0,
            baselineOffsetDip: 10);

        double expectedTbWidthDip = 3840 / 1.5;
        double expectedTbTopDip = 2064 / 1.5;

        Assert.Equal(expectedTbWidthDip - 160, pos.X, 1);
        Assert.Equal(expectedTbTopDip - 140 + 10, pos.Y, 1);
    }

    [Fact]
    public void CalculateOverlayPosition_TopTaskbar_PlacesBelowTopBar()
    {
        var taskbar = new TaskbarInfo(
            TaskbarEdge.Top,
            new PixelRect(0, 0, 1920, 48),
            new PixelRect(0, 48, 1920, 1080));

        var pos = TaskbarHelper.CalculateOverlayPosition(
            taskbar,
            overlayWidthDip: 160,
            overlayHeightDip: 140,
            dpiScaleX: 1.0,
            dpiScaleY: 1.0,
            horizontalRatio: 0.0,
            baselineOffsetDip: 8);

        Assert.Equal(0, pos.X, 1);
        Assert.Equal(48 - 8, pos.Y, 1);
    }
}
