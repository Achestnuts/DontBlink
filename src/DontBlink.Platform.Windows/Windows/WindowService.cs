using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DontBlink.Platform.Windows.Windows;

public sealed class WindowService
{
    private readonly int _currentProcessId = Environment.ProcessId;

    public IReadOnlyList<WindowTargetInfo> EnumerateTargets()
    {
        var results = new List<WindowTargetInfo>();
        EnumWindows((handle, ignoredParameter) =>
        {
            if (!IsWindowVisible(handle) || GetWindowTextLength(handle) <= 0)
            {
                return true;
            }

            _ = GetWindowThreadProcessId(handle, out var processId);
            if (processId == _currentProcessId)
            {
                return true;
            }

            var title = ReadTitle(handle);
            if (string.IsNullOrWhiteSpace(title))
            {
                return true;
            }

            try
            {
                var process = Process.GetProcessById((int)processId);
                results.Add(new WindowTargetInfo(handle, title, process.ProcessName));
            }
            catch
            {
                // 枚举期间进程退出属于正常竞态，忽略该快照即可。
            }

            return true;
        }, 0);

        return results
            .OrderBy(item => item.ProcessName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    public bool IsForeground(nint handle) => handle != 0 && GetForegroundWindow() == handle;

    public bool IsMinimized(nint handle) => handle == 0 || IsIconic(handle);

    public bool Exists(nint handle) => handle != 0 && IsWindow(handle);

    public nint ForegroundWindow => GetForegroundWindow();

    public bool TryGetClientArea(nint handle, out PhysicalRect area)
    {
        area = default;
        if (!IsWindow(handle) || !GetClientRect(handle, out var rect))
        {
            return false;
        }

        var origin = new NativePoint();
        if (!ClientToScreen(handle, ref origin))
        {
            return false;
        }

        area = new PhysicalRect(origin.X, origin.Y, rect.Right - rect.Left, rect.Bottom - rect.Top);
        return !area.IsEmpty;
    }

    private static string ReadTitle(nint handle)
    {
        var capacity = Math.Min(GetWindowTextLength(handle) + 1, 4096);
        var builder = new StringBuilder(capacity);
        _ = GetWindowText(handle, builder, capacity);
        return builder.ToString().Trim();
    }

    private delegate bool EnumWindowsCallback(nint windowHandle, nint parameter);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsCallback callback, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(nint windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(nint windowHandle);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint windowHandle, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint windowHandle, StringBuilder text, int maximumCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextLength(nint windowHandle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint windowHandle, out NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(nint windowHandle, ref NativePoint point);
}
