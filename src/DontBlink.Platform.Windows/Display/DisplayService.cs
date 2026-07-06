using System.Runtime.InteropServices;
using DontBlink.Platform.Windows.Windows;
using Forms = System.Windows.Forms;

namespace DontBlink.Platform.Windows.Display;

public sealed class DisplayService
{
    public IReadOnlyList<DisplayTargetInfo> EnumerateTargets()
    {
        return Forms.Screen.AllScreens.Select(screen =>
        {
            var point = new NativePoint
            {
                X = screen.Bounds.Left + Math.Max(1, screen.Bounds.Width / 2),
                Y = screen.Bounds.Top + Math.Max(1, screen.Bounds.Height / 2)
            };
            var monitor = MonitorFromPoint(point, MonitorDefaultToNearest);
            var dpi = TryGetDpi(monitor);
            var bounds = new PhysicalRect(
                screen.Bounds.Left,
                screen.Bounds.Top,
                screen.Bounds.Width,
                screen.Bounds.Height);
            return new DisplayTargetInfo(screen.DeviceName, screen.Primary, bounds, dpi);
        }).ToArray();
    }

    public bool IsWindowOnDisplay(nint windowHandle, DisplayTargetInfo display)
    {
        return windowHandle != 0
            && string.Equals(
                Forms.Screen.FromHandle(windowHandle).DeviceName,
                display.DeviceName,
                StringComparison.OrdinalIgnoreCase);
    }

    public uint GetWindowDpi(nint windowHandle)
    {
        try
        {
            var dpi = GetDpiForWindow(windowHandle);
            return dpi == 0 ? 96 : dpi;
        }
        catch (EntryPointNotFoundException)
        {
            return 96;
        }
    }

    private static uint TryGetDpi(nint monitor)
    {
        try
        {
            return GetDpiForMonitor(monitor, 0, out var dpiX, out _) == 0 ? dpiX : 96;
        }
        catch (DllNotFoundException)
        {
            return 96;
        }
        catch (EntryPointNotFoundException)
        {
            return 96;
        }
    }

    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint windowHandle);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint monitor, int dpiType, out uint dpiX, out uint dpiY);
}
