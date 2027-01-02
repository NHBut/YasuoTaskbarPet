using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using YasuoTaskbarPet.Models;
using YasuoTaskbarPet.Views;

namespace YasuoTaskbarPet.Services;

public sealed class TrayIconManager : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly SettingsService _settingsService;
    private readonly AppSettings _settings;
    private readonly TaskbarOverlayWindow _overlayWindow;
    private readonly Action _exitAction;

    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _clickThroughItem;
    private readonly ToolStripMenuItem _quotesItem;
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem _scaleSmallItem;
    private readonly ToolStripMenuItem _scaleMediumItem;
    private readonly ToolStripMenuItem _scaleLargeItem;
    private readonly ToolStripMenuItem _windLowItem;
    private readonly ToolStripMenuItem _windNormalItem;
    private readonly ToolStripMenuItem _windStormItem;
    private readonly ToolStripMenuItem _charGwenItem;
    private readonly ToolStripMenuItem _charYasuoItem;
    private readonly ToolStripMenuItem _roamingItem;

    private Icon? _customIcon;
    private IntPtr _iconHandle;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public TrayIconManager(
        SettingsService settingsService,
        AppSettings settings,
        TaskbarOverlayWindow overlayWindow,
        Action exitAction)
    {
        _settingsService = settingsService;
        _settings = settings;
        _overlayWindow = overlayWindow;
        _exitAction = exitAction;

        _menu = new ContextMenuStrip();

        _charGwenItem = new ToolStripMenuItem("Thợ Cắt Mini (Pixel, bản cũ)", null, (_, _) => SetCharacter(CharacterKind.GwenMiniCartoon));
        _charYasuoItem = new ToolStripMenuItem("Lãng Khách Trăn Trối (Pixel)", null, (_, _) => SetCharacter(CharacterKind.YasuoDying));
        var charMenu = new ToolStripMenuItem("Nhân vật");
        charMenu.DropDownItems.AddRange([_charGwenItem, _charYasuoItem]);

        _roamingItem = new ToolStripMenuItem("Đi dạo trên Taskbar (Colab Mode)", null, (_, _) => ToggleRoaming());
        _pauseItem = new ToolStripMenuItem("Tạm dừng animation", null, (_, _) => TogglePause());
        _clickThroughItem = new ToolStripMenuItem("Xuyên chuột (Click-through)", null, (_, _) => ToggleClickThrough());
        _quotesItem = new ToolStripMenuItem("Thoại khi click", null, (_, _) => ToggleQuotes());
        _startupItem = new ToolStripMenuItem("Khởi động cùng Windows", null, (_, _) => ToggleStartup());

        _scaleSmallItem = new ToolStripMenuItem("Nhỏ (75%)", null, (_, _) => SetScale(0.75));
        _scaleMediumItem = new ToolStripMenuItem("Vừa (100%)", null, (_, _) => SetScale(1.0));
        _scaleLargeItem = new ToolStripMenuItem("Lớn (125%)", null, (_, _) => SetScale(1.25));
        var scaleMenu = new ToolStripMenuItem("Kích thước");
        scaleMenu.DropDownItems.AddRange([_scaleSmallItem, _scaleMediumItem, _scaleLargeItem]);

        _windLowItem = new ToolStripMenuItem("Nhẹ", null, (_, _) => SetWind(WindIntensity.Low));
        _windNormalItem = new ToolStripMenuItem("Bình thường", null, (_, _) => SetWind(WindIntensity.Normal));
        _windStormItem = new ToolStripMenuItem("Bão tố", null, (_, _) => SetWind(WindIntensity.Storm));
        var windMenu = new ToolStripMenuItem("Độ mạnh gió & lá");
        windMenu.DropDownItems.AddRange([_windLowItem, _windNormalItem, _windStormItem]);

        var comboItem = new ToolStripMenuItem("Tung Combo ngay (E-Q-R!)", null, (_, _) => _overlayWindow.YasuoCanvas.TriggerFullCombo());
        var fluteItem = new ToolStripMenuItem("Thổi sáo & Nháy Thông Thạo 7", null, (_, _) => _overlayWindow.YasuoCanvas.PlayFluteAndMastery());

        var spawnMenu = new ToolStripMenuItem("Thả đối thủ trên Taskbar");
        spawnMenu.DropDownItems.AddRange(
        [
            new ToolStripMenuItem("Nấm Độc", null, (_, _) => _overlayWindow.YasuoCanvas.SpawnEnemy(Controls.EnemyKind.Teemo)),
            new ToolStripMenuItem("Golem Đồng (+60g)", null, (_, _) => _overlayWindow.YasuoCanvas.SpawnEnemy(Controls.EnemyKind.CannonMinion)),
            new ToolStripMenuItem("Cua Đá", null, (_, _) => _overlayWindow.YasuoCanvas.SpawnEnemy(Controls.EnemyKind.ScuttleCrab)),
            new ToolStripMenuItem("Bù nhìn tập", null, (_, _) => _overlayWindow.YasuoCanvas.SpawnEnemy(Controls.EnemyKind.TargetDummy))
        ]);

        var resetPosItem = new ToolStripMenuItem("Đặt lại vị trí mặc định", null, (_, _) => _overlayWindow.ResetPosition());
        var exitItem = new ToolStripMenuItem("Thoát", null, (_, _) => _exitAction());

        _menu.Items.AddRange(
        [
            charMenu,
            comboItem,
            spawnMenu,
            fluteItem,
            new ToolStripSeparator(),
            _roamingItem,
            _pauseItem,
            _clickThroughItem,
            scaleMenu,
            windMenu,
            _quotesItem,
            new ToolStripSeparator(),
            _startupItem,
            resetPosItem,
            new ToolStripSeparator(),
            exitItem
        ]);

        _customIcon = CreateYasuoTrayIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _customIcon,
            Text = "Lãng Khách - Đang Trăn Trối",
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => TogglePause();
        _overlayWindow.ContextMenuRequested += ShowContextMenuAtCursor;

        SyncMenuState();
    }

    public void ShowContextMenuAtCursor()
    {
        SyncMenuState();
        _menu.Show(Cursor.Position);
    }

    private void TogglePause()
    {
        _settings.IsPaused = !_settings.IsPaused;
        SaveAndApply();
    }

    private void ToggleClickThrough()
    {
        _settings.IsClickThrough = !_settings.IsClickThrough;
        SaveAndApply();
    }

    private void ToggleQuotes()
    {
        _settings.ShowQuotesOnClick = !_settings.ShowQuotesOnClick;
        SaveAndApply();
    }

    private void ToggleStartup()
    {
        bool next = !_settingsService.IsStartupEnabled();
        _settingsService.SetStartupEnabled(next);
        SyncMenuState();
    }

    private void SetScale(double scale)
    {
        _settings.Scale = scale;
        SaveAndApply();
    }

    private void ToggleRoaming()
    {
        _settings.IsRoaming = !_settings.IsRoaming;
        SaveAndApply();
    }

    private void SetCharacter(CharacterKind character)
    {
        _settings.Character = character;
        SaveAndApply();
    }

    private void SetWind(WindIntensity intensity)
    {
        _settings.WindIntensity = intensity;
        SaveAndApply();
    }

    private void SaveAndApply()
    {
        _settingsService.Save(_settings);
        _overlayWindow.ApplySettings(_settings);
        SyncMenuState();
    }

    private void SyncMenuState()
    {
        _charGwenItem.Checked = _settings.Character == CharacterKind.GwenMiniCartoon;
        _charYasuoItem.Checked = _settings.Character == CharacterKind.YasuoDying;
        _roamingItem.Checked = _settings.IsRoaming;

        _pauseItem.Checked = _settings.IsPaused;
        _pauseItem.Text = _settings.IsPaused ? "Tiếp tục animation" : "Tạm dừng animation";
        _clickThroughItem.Checked = _settings.IsClickThrough;
        _quotesItem.Checked = _settings.ShowQuotesOnClick;
        _startupItem.Checked = _settingsService.IsStartupEnabled();

        _scaleSmallItem.Checked = Math.Abs(_settings.Scale - 0.75) < 0.05;
        _scaleMediumItem.Checked = Math.Abs(_settings.Scale - 1.0) < 0.05;
        _scaleLargeItem.Checked = Math.Abs(_settings.Scale - 1.25) < 0.05;

        _windLowItem.Checked = _settings.WindIntensity == WindIntensity.Low;
        _windNormalItem.Checked = _settings.WindIntensity == WindIntensity.Normal;
        _windStormItem.Checked = _settings.WindIntensity == WindIntensity.Storm;
    }

    private Icon CreateYasuoTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        // Background badge
        using var bgBrush = new SolidBrush(Color.FromArgb(240, 15, 23, 42));
        using var borderPen = new Pen(Color.FromArgb(125, 211, 252), 1.8f);
        g.FillEllipse(bgBrush, 2, 2, 28, 28);
        g.DrawEllipse(borderPen, 2, 2, 28, 28);

        // Chibi head
        using var skinBrush = new SolidBrush(Color.FromArgb(253, 230, 138));
        g.FillEllipse(skinBrush, 9, 11, 14, 13);

        // Spiky hair + ponytail silhouette
        using var hairBrush = new SolidBrush(Color.FromArgb(30, 41, 59));
        g.FillPolygon(hairBrush, new Point[]
        {
            new(7, 15),
            new(11, 7),
            new(15, 10),
            new(18, 5),
            new(22, 10),
            new(25, 15),
            new(21, 14),
            new(16, 12),
            new(11, 14)
        });

        // Ponytail
        g.FillPolygon(hairBrush, new Point[]
        {
            new(9, 11),
            new(3, 14),
            new(6, 18)
        });

        // Half-closed eyes
        using var eyePen = new Pen(Color.FromArgb(15, 23, 42), 1.6f);
        g.DrawLine(eyePen, 12, 17, 15, 18);
        g.DrawLine(eyePen, 18, 18, 21, 17);

        // Small katana accent
        using var bladePen = new Pen(Color.FromArgb(226, 232, 240), 1.5f);
        g.DrawLine(bladePen, 24, 19, 24, 29);

        _iconHandle = bmp.GetHicon();
        return Icon.FromHandle(_iconHandle);
    }

    public void Dispose()
    {
        _overlayWindow.ContextMenuRequested -= ShowContextMenuAtCursor;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _customIcon?.Dispose();
        if (_iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
            _iconHandle = IntPtr.Zero;
        }
    }
}
