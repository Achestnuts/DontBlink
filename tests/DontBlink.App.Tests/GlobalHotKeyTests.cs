using System.Runtime.InteropServices;
using System.Windows.Interop;
using DontBlink.Core.Models;
using DontBlink.Platform.Windows.Input;

namespace DontBlink.App.Tests;

public sealed class GlobalHotKeyTests
{
    [Fact]
    public void RegisteredHotKey_WhenSystemMessageArrives_InvokesCallback()
    {
        Exception? observedException = null;
        var callbackInvoked = false;
        var thread = new Thread(() =>
        {
            try
            {
                using var source = new HwndSource(new HwndSourceParameters("DontBlink 热键测试")
                {
                    Width = 1,
                    Height = 1,
                    WindowStyle = unchecked((int)0x80000000)
                });
                const int identifier = 0xDB77;
                var gesture = new HotKeyGesture
                {
                    Modifiers = HotKeyModifiers.Control
                        | HotKeyModifiers.Alt
                        | HotKeyModifiers.Shift
                        | HotKeyModifiers.Windows,
                    VirtualKey = 0x7B,
                    KeyName = "F12"
                };
                using var hotKey = GlobalHotKey.TryRegister(
                    source,
                    identifier,
                    gesture,
                    () => callbackInvoked = true,
                    out var nativeError);
                if (hotKey is null)
                {
                    throw new InvalidOperationException($"测试热键注册失败：{nativeError}");
                }

                _ = SendMessage(source.Handle, 0x0312, new nint(identifier), 0);
            }
            catch (Exception exception)
            {
                observedException = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(observedException);
        Assert.True(callbackInvoked);
    }

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint handle, int message, nint wordParameter, nint longParameter);
}
