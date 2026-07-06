using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using DontBlink.Core.Models;

namespace DontBlink.Platform.Windows.Input;

/// <summary>
/// 使用系统热键消息，避免键盘 Hook 对游戏输入和反作弊环境造成额外干扰。
/// </summary>
public sealed class GlobalHotKey : IDisposable
{
    private const int WmHotKey = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private readonly int _identifier;
    private readonly nint _windowHandle;
    private readonly HwndSource _messageSource;
    private readonly Action _callback;
    private bool _disposed;

    private GlobalHotKey(int identifier, nint windowHandle, HwndSource messageSource, Action callback)
    {
        _identifier = identifier;
        _windowHandle = windowHandle;
        _messageSource = messageSource;
        _callback = callback;
        _messageSource.AddHook(ProcessWindowMessage);
    }

    public static GlobalHotKey? TryRegister(
        Window owner,
        int identifier,
        HotKeyGesture gesture,
        Action callback,
        out int nativeError)
    {
        var handle = new WindowInteropHelper(owner).Handle;
        var source = HwndSource.FromHwnd(handle);
        if (source is null)
        {
            nativeError = -1;
            return null;
        }

        return TryRegister(source, identifier, gesture, callback, out nativeError);
    }

    public static GlobalHotKey? TryRegister(
        HwndSource source,
        int identifier,
        HotKeyGesture gesture,
        Action callback,
        out int nativeError)
    {
        nativeError = 0;
        var handle = source.Handle;
        if (handle == 0)
        {
            nativeError = -1;
            return null;
        }

        var modifiers = (uint)gesture.Modifiers | ModNoRepeat;
        if (!RegisterHotKey(handle, identifier, modifiers, gesture.VirtualKey))
        {
            nativeError = Marshal.GetLastWin32Error();
            return null;
        }

        return new GlobalHotKey(identifier, handle, source, callback);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _messageSource.RemoveHook(ProcessWindowMessage);
        _ = UnregisterHotKey(_windowHandle, _identifier);
        _disposed = true;
    }

    private nint ProcessWindowMessage(
        nint windowHandle,
        int message,
        nint wordParameter,
        nint longParameter,
        ref bool handled)
    {
        if (message == WmHotKey && wordParameter == _identifier)
        {
            _callback();
            handled = true;
        }

        return 0;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(nint handle, int identifier, uint modifiers, int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(nint handle, int identifier);
}
