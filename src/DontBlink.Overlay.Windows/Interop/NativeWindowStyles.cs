using System.Runtime.InteropServices;
using DontBlink.Platform.Windows.Windows;

namespace DontBlink.Overlay.Windows.Interop;

internal static class NativeWindowStyles
{
    private const int GwlExStyle = -20;
    private const long WsExTransparent = 0x00000020L;
    private const long WsExToolWindow = 0x00000080L;
    private const long WsExNoActivate = 0x08000000L;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;

    public static void SetInteractive(nint handle, bool interactive)
    {
        var style = GetWindowLongPtr(handle, GwlExStyle).ToInt64() | WsExToolWindow;
        style = interactive
            ? style & ~WsExTransparent & ~WsExNoActivate
            : style | WsExTransparent | WsExNoActivate;
        _ = SetWindowLongPtr(handle, GwlExStyle, new nint(style));
        _ = SetWindowPos(handle, new nint(-1), 0, 0, 0, 0, SwpNoActivate | SwpFrameChanged | 0x0003);
    }

    public static void Move(nint handle, PhysicalRect bounds)
    {
        _ = SetWindowPos(
            handle,
            new nint(-1),
            bounds.Left,
            bounds.Top,
            bounds.Width,
            bounds.Height,
            SwpNoActivate);
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern nint GetWindowLongPtr(nint handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern nint SetWindowLongPtr(nint handle, int index, nint newValue);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint handle,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);
}
