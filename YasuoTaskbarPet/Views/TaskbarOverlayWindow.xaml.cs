using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using YasuoTaskbarPet.Models;
using YasuoTaskbarPet.Services;

namespace YasuoTaskbarPet.Views;

public partial class TaskbarOverlayWindow : Window
{
    private const double BaseWidth = 240.0;
    private const double BaseHeight = 170.0;

    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly DispatcherTimer _snapTimer;

    private bool _isDragging;
    private bool _hasMovedDuringDrag;
    private System.Windows.Point _dragStartScreen;
    private double _dragStartLeft;
    private double _dragStartTop;

    public event Action? ContextMenuRequested;

    public TaskbarOverlayWindow(SettingsService settingsService, AppSettings settings)
    {
        InitializeComponent();
        _settingsService = settingsService;
        _settings = settings;

        _snapTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _snapTimer.Tick += (_, _) => SnapToTaskbar(updateHorizontal: false);

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseRightButtonUp += OnMouseRightButtonUp;

        YasuoCanvas.HorizontalMoveRequested += OnHorizontalMoveRequested;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    private void OnHorizontalMoveRequested(double dx)
    {
        if (_isDragging) return;
        double maxX = Math.Max(0, SystemParameters.PrimaryScreenWidth - Width);
        double nextLeft = Left + dx;
        if (nextLeft <= 0)
        {
            nextLeft = 0;
            YasuoCanvas.FacingDirection = 1;
        }
        else if (nextLeft >= maxX)
        {
            nextLeft = maxX;
            YasuoCanvas.FacingDirection = -1;
        }
        Left = nextLeft;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ApplyClickThrough(_settings.IsClickThrough);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplySettings(_settings);
        SnapToTaskbar();
        _snapTimer.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _snapTimer.Stop();
        YasuoCanvas.HorizontalMoveRequested -= OnHorizontalMoveRequested;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(SnapToTaskbar);
    }

    public void ApplySettings(AppSettings settings)
    {
        Width = BaseWidth * settings.Scale;
        Height = BaseHeight * settings.Scale;
        YasuoCanvas.Character = settings.Character;
        YasuoCanvas.IsRoaming = settings.IsRoaming;
        YasuoCanvas.IsPaused = settings.IsPaused;
        YasuoCanvas.WindIntensity = settings.WindIntensity;
        ApplyClickThrough(settings.IsClickThrough);
        SnapToTaskbar();
    }

    public void ApplyClickThrough(bool enabled)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        TaskbarHelper.ConfigureToolWindow(hwnd, enabled);
    }

    public void ResetPosition()
    {
        _settings.HorizontalRatio = null;
        _settingsService.Save(_settings);
        SnapToTaskbar();
    }

    public void SnapToTaskbar(bool updateHorizontal = true)
    {
        if (_isDragging) return;

        var dpi = VisualTreeHelper.GetDpi(this);
        double dpiX = dpi.DpiScaleX <= 0 ? 1.0 : dpi.DpiScaleX;
        double dpiY = dpi.DpiScaleY <= 0 ? 1.0 : dpi.DpiScaleY;

        var primaryBounds = new PixelRect(
            0,
            0,
            (int)Math.Round(SystemParameters.PrimaryScreenWidth * dpiX),
            (int)Math.Round(SystemParameters.PrimaryScreenHeight * dpiY));

        var workArea = SystemParameters.WorkArea;
        var workAreaBounds = new PixelRect(
            (int)Math.Round(workArea.Left * dpiX),
            (int)Math.Round(workArea.Top * dpiY),
            (int)Math.Round(workArea.Right * dpiX),
            (int)Math.Round(workArea.Bottom * dpiY));

        var taskbar = TaskbarHelper.GetTaskbarInfo(primaryBounds, workAreaBounds);
        double baselineOffset = 10.0 * _settings.Scale;
        var pos = TaskbarHelper.CalculateOverlayPosition(
            taskbar,
            Width,
            Height,
            dpiX,
            dpiY,
            _settings.HorizontalRatio,
            baselineOffset);

        if (updateHorizontal || !_settings.IsRoaming)
        {
            Left = pos.X;
        }
        Top = pos.Y;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.IsClickThrough) return;

        _isDragging = true;
        _hasMovedDuringDrag = false;
        _dragStartScreen = PointToScreen(e.GetPosition(this));
        _dragStartLeft = Left;
        _dragStartTop = Top;
        CaptureMouse();
    }

    private void OnMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDragging) return;

        var currentScreen = PointToScreen(e.GetPosition(this));
        var dpi = VisualTreeHelper.GetDpi(this);
        double dx = (currentScreen.X - _dragStartScreen.X) / Math.Max(0.1, dpi.DpiScaleX);
        double dy = (currentScreen.Y - _dragStartScreen.Y) / Math.Max(0.1, dpi.DpiScaleY);

        if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)
        {
            _hasMovedDuringDrag = true;
        }

        double maxX = Math.Max(0, SystemParameters.PrimaryScreenWidth - Width);
        Left = Math.Clamp(_dragStartLeft + dx, 0, maxX);
        Top = _dragStartTop; // Keep locked to taskbar baseline while dragging
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;
        _isDragging = false;
        ReleaseMouseCapture();

        if (_hasMovedDuringDrag)
        {
            double maxX = Math.Max(1.0, SystemParameters.PrimaryScreenWidth - Width);
            _settings.HorizontalRatio = Math.Clamp(Left / maxX, 0.0, 1.0);
            _settingsService.Save(_settings);
            SnapToTaskbar();
        }
        else
        {
            YasuoCanvas.TriggerFullCombo();
        }
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ContextMenuRequested?.Invoke();
    }
}
