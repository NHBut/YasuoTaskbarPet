using System.Threading;
using System.Windows;
using YasuoTaskbarPet.Services;
using YasuoTaskbarPet.Views;

namespace YasuoTaskbarPet;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstanceMutex;
    private TrayIconManager? _trayIconManager;
    private TaskbarOverlayWindow? _overlayWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, "YasuoTaskbarPet_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "Lãng Khách đang chạy ở góc System Tray rồi!",
                "Lãng Khách Taskbar Pet",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var settingsService = new SettingsService();
        var settings = settingsService.Load();

        _overlayWindow = new TaskbarOverlayWindow(settingsService, settings);
        _trayIconManager = new TrayIconManager(settingsService, settings, _overlayWindow, ExitApplication);

        _overlayWindow.Show();
    }

    private void ExitApplication()
    {
        _trayIconManager?.Dispose();
        _trayIconManager = null;

        _overlayWindow?.Close();
        _overlayWindow = null;

        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;

        Shutdown();
    }
}
