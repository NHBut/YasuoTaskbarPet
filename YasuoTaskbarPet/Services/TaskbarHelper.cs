using System.Runtime.InteropServices;

namespace YasuoTaskbarPet.Services;

public enum TaskbarEdge
{
    Left = 0,
    Top = 1,
    Right = 2,
    Bottom = 3
}

public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

public readonly record struct TaskbarInfo(TaskbarEdge Edge, PixelRect Bounds, PixelRect WorkArea);

public readonly record struct DipPoint(double X, double Y);

public static class TaskbarHelper
{
    private const int ABM_GETTASKBARPOS = 0x00000005;
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    [StructLayout(LayoutKind.Sequential)]
    private struct APPBARDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public IntPtr lParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("shell32.dll", SetLastError = true)]
    private static extern IntPtr SHAppBarMessage(int dwMessage, ref APPBARDATA pData);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    public static TaskbarInfo GetTaskbarInfo(PixelRect primaryScreenBounds, PixelRect workAreaBounds)
    {
        if (OperatingSystem.IsWindows())
        {
            var data = new APPBARDATA
            {
                cbSize = Marshal.SizeOf<APPBARDATA>()
            };

            if (SHAppBarMessage(ABM_GETTASKBARPOS, ref data) != IntPtr.Zero)
            {
                var rect = new PixelRect(data.rc.Left, data.rc.Top, data.rc.Right, data.rc.Bottom);
                var edge = data.uEdge switch
                {
                    0 => TaskbarEdge.Left,
                    1 => TaskbarEdge.Top,
                    2 => TaskbarEdge.Right,
                    _ => TaskbarEdge.Bottom
                };
                return new TaskbarInfo(edge, rect, workAreaBounds);
            }
        }

        // Fallback inference from WorkArea vs PrimaryScreenBounds
        if (workAreaBounds.Top > primaryScreenBounds.Top)
        {
            return new TaskbarInfo(
                TaskbarEdge.Top,
                new PixelRect(primaryScreenBounds.Left, primaryScreenBounds.Top, primaryScreenBounds.Right, workAreaBounds.Top),
                workAreaBounds);
        }
        if (workAreaBounds.Left > primaryScreenBounds.Left)
        {
            return new TaskbarInfo(
                TaskbarEdge.Left,
                new PixelRect(primaryScreenBounds.Left, primaryScreenBounds.Top, workAreaBounds.Left, primaryScreenBounds.Bottom),
                workAreaBounds);
        }
        if (workAreaBounds.Right < primaryScreenBounds.Right)
        {
            return new TaskbarInfo(
                TaskbarEdge.Right,
                new PixelRect(workAreaBounds.Right, primaryScreenBounds.Top, primaryScreenBounds.Right, primaryScreenBounds.Bottom),
                workAreaBounds);
        }

        return new TaskbarInfo(
            TaskbarEdge.Bottom,
            new PixelRect(primaryScreenBounds.Left, workAreaBounds.Bottom, primaryScreenBounds.Right, primaryScreenBounds.Bottom),
            workAreaBounds);
    }

    /// <summary>
    /// Computes the top-left DIP coordinates for the overlay window so Yasuo sits flush on the taskbar.
    /// </summary>
    public static DipPoint CalculateOverlayPosition(
        TaskbarInfo taskbar,
        double overlayWidthDip,
        double overlayHeightDip,
        double dpiScaleX,
        double dpiScaleY,
        double? horizontalRatio,
        double baselineOffsetDip = 8.0)
    {
        dpiScaleX = dpiScaleX <= 0 ? 1.0 : dpiScaleX;
        dpiScaleY = dpiScaleY <= 0 ? 1.0 : dpiScaleY;

        double tbLeft = taskbar.Bounds.Left / dpiScaleX;
        double tbTop = taskbar.Bounds.Top / dpiScaleY;
        double tbRight = taskbar.Bounds.Right / dpiScaleX;
        double tbBottom = taskbar.Bounds.Bottom / dpiScaleY;

        double waLeft = taskbar.WorkArea.Left / dpiScaleX;
        double waTop = taskbar.WorkArea.Top / dpiScaleY;
        double waRight = taskbar.WorkArea.Right / dpiScaleX;
        double waBottom = taskbar.WorkArea.Bottom / dpiScaleY;

        // Default near right side (next to system tray)
        double ratio = horizontalRatio ?? 0.86;
        ratio = Math.Clamp(ratio, 0.0, 1.0);

        switch (taskbar.Edge)
        {
            case TaskbarEdge.Bottom:
            {
                double minX = tbLeft;
                double maxX = Math.Max(minX, tbRight - overlayWidthDip);
                double x = minX + (maxX - minX) * ratio;
                double y = tbTop - overlayHeightDip + baselineOffsetDip;
                return new DipPoint(x, y);
            }
            case TaskbarEdge.Top:
            {
                double minX = tbLeft;
                double maxX = Math.Max(minX, tbRight - overlayWidthDip);
                double x = minX + (maxX - minX) * ratio;
                double y = tbBottom - baselineOffsetDip;
                return new DipPoint(x, y);
            }
            case TaskbarEdge.Left:
            {
                double minY = tbTop;
                double maxY = Math.Max(minY, tbBottom - overlayHeightDip);
                double y = minY + (maxY - minY) * ratio;
                double x = tbRight - baselineOffsetDip;
                return new DipPoint(x, y);
            }
            case TaskbarEdge.Right:
            {
                double minY = tbTop;
                double maxY = Math.Max(minY, tbBottom - overlayHeightDip);
                double y = minY + (maxY - minY) * ratio;
                double x = tbLeft - overlayWidthDip + baselineOffsetDip;
                return new DipPoint(x, y);
            }
            default:
                return new DipPoint(waRight - overlayWidthDip - 32, waBottom - overlayHeightDip + baselineOffsetDip);
        }
    }

    public static void ConfigureToolWindow(IntPtr hwnd, bool clickThrough)
    {
        if (!OperatingSystem.IsWindows() || hwnd == IntPtr.Zero) return;

        int style = GetWindowLong(hwnd, GWL_EXSTYLE);
        style |= WS_EX_TOOLWINDOW;
        if (clickThrough)
        {
            style |= WS_EX_TRANSPARENT;
        }
        else
        {
            style &= ~WS_EX_TRANSPARENT;
        }

        SetWindowLong(hwnd, GWL_EXSTYLE, style);
    }
}
