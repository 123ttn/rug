using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Rug;

/// <summary>
/// A small on-disk log for problems that happen on machines we cannot see: the overlay host, window z-order,
/// monitor layout and start errors. The tray menu opens it so a user can send it back.
/// </summary>
internal static class Diagnostics
{
    private static readonly object Sync = new();

    public static string LogPath => Path.Combine(AppSettings.DataDir, "rug.log");

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(AppSettings.DataDir);
                var info = new FileInfo(LogPath);
                if (info.Exists && info.Length > 1_000_000) File.Delete(LogPath);
                File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch (Exception)
        {
        }
    }

    public static string DescribeStartup()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Rug {typeof(Diagnostics).Assembly.GetName().Version} pid={Environment.ProcessId} base={AppContext.BaseDirectory}");
        sb.AppendLine($"OS {Environment.OSVersion.VersionString} ({RuntimeInformation.OSArchitecture}) systemDpi={SystemDpi()}");
        try
        {
            foreach (Screen screen in Screen.AllScreens)
                sb.AppendLine($"screen {screen.DeviceName} primary={screen.Primary} bounds={screen.Bounds} work={screen.WorkingArea}");
        }
        catch (Exception e)
        {
            sb.AppendLine("screens failed: " + e.Message);
        }
        return sb.ToString().TrimEnd();
    }

    public static string DescribeWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return "hwnd=0";
        var cls = new StringBuilder(256);
        GetClassName(hwnd, cls, cls.Capacity);
        var title = new StringBuilder(256);
        GetWindowText(hwnd, title, title.Capacity);
        GetWindowRect(hwnd, out RECT rect);
        int z = ZOrderIndex(hwnd);
        return $"hwnd=0x{hwnd.ToInt64():X} class={cls} title={title} rect={rect.Left},{rect.Top},{rect.Right - rect.Left}x{rect.Bottom - rect.Top} visible={IsWindowVisible(hwnd)} z={z}";
    }

    // 0 is the top of the top-level z-order; -1 when the window is not enumerated.
    public static int ZOrderIndex(IntPtr target)
    {
        int index = -1, i = 0;
        EnumWindows((h, _) =>
        {
            if (h == target)
            {
                index = i;
                return false;
            }
            i++;
            return true;
        }, IntPtr.Zero);
        return index;
    }

    private static int SystemDpi()
    {
        try { return (int)GetDpiForSystem(); }
        catch (Exception) { return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int maxCount);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
