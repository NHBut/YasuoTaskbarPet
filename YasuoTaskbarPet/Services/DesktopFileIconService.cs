using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YasuoTaskbarPet.Services;

public sealed record RealFileEntry(string Name, ImageSource? Icon, string FallbackEmoji);

public static class DesktopFileIconService
{
    private const uint ShgfiIcon = 0x000000100;
    private const uint ShgfiLargeIcon = 0x000000000;
    private const uint ShgfiUseFileAttributes = 0x000000010;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct ShFileInfo
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        ref ShFileInfo psfi,
        uint cbFileInfo,
        uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly string[] FallbackEmojis = ["📁", "📄", "🌐", "💻", "⚔️", "🎵"];

    public static string SanitizeDisplayName(string path) =>
        Engine.ComboPhysics.SanitizeFileDisplayName(path);

    public static List<RealFileEntry> LoadRealEntries(int maxCount = 16)
    {
        var results = new List<RealFileEntry>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var candidateDirs = new[]
        {
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };

        foreach (string dir in candidateDirs)
        {
            if (results.Count >= maxCount) break;
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;

            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    if (results.Count >= maxCount) break;
                    string fileName = Path.GetFileName(entry);
                    if (string.IsNullOrWhiteSpace(fileName) ||
                        fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) ||
                        fileName.StartsWith('.'))
                    {
                        continue;
                    }

                    if (!seenPaths.Add(entry)) continue;

                    ImageSource? icon = ExtractShellIcon(entry);
                    string fallback = Directory.Exists(entry)
                        ? "📁"
                        : FallbackEmojis[results.Count % FallbackEmojis.Length];

                    results.Add(new RealFileEntry(SanitizeDisplayName(entry), icon, fallback));
                }
            }
            catch
            {
                // Ignore inaccessible directories
            }
        }

        if (results.Count == 0)
        {
            string[] defaults = ["Files", "Notes", "Browser", "Code", "Game", "Music"];
            for (int i = 0; i < defaults.Length; i++)
            {
                results.Add(new RealFileEntry(defaults[i], null, FallbackEmojis[i]));
            }
        }

        return results;
    }

    private static ImageSource? ExtractShellIcon(string path)
    {
        try
        {
            var shfi = new ShFileInfo();
            uint flags = ShgfiIcon | ShgfiLargeIcon;
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                flags |= ShgfiUseFileAttributes;
            }

            IntPtr res = SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf<ShFileInfo>(), flags);
            if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
            {
                try
                {
                    var bmp = Imaging.CreateBitmapSourceFromHIcon(
                        shfi.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(24, 24));
                    bmp.Freeze();
                    return bmp;
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
            }

            if (File.Exists(path))
            {
                using Icon? associated = Icon.ExtractAssociatedIcon(path);
                if (associated is not null)
                {
                    var bmp = Imaging.CreateBitmapSourceFromHIcon(
                        associated.Handle,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromWidthAndHeight(24, 24));
                    bmp.Freeze();
                    return bmp;
                }
            }
        }
        catch
        {
            // Fallback to emoji if shell icon fails
        }

        return null;
    }
}
