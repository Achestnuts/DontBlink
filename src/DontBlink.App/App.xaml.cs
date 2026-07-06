using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using DontBlink.Infrastructure.Diagnostics;

namespace DontBlink.App;

public partial class App : System.Windows.Application
{
    private FileLogger? _logger;

    protected override void OnStartup(StartupEventArgs eventArgs)
    {
        base.OnStartup(eventArgs);
        try
        {
            _logger = new FileLogger(Path.Combine(AppContext.BaseDirectory, "data"));
            DispatcherUnhandledException += HandleDispatcherException;
            AppDomain.CurrentDomain.UnhandledException += HandleDomainException;
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception exception)
        {
            _logger?.Error("应用启动失败。", exception);
            MessageBox.Show(exception.Message, "DontBlink 启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    private void HandleDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs eventArgs)
    {
        _logger?.Error("界面线程发生未处理异常。", eventArgs.Exception);
        _logger?.WriteCrashReport("界面线程发生未处理异常。", eventArgs.Exception);
        MessageBox.Show(
            $"发生未处理错误，详情已写入本地日志：{eventArgs.Exception.Message}",
            "DontBlink",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        eventArgs.Handled = true;
    }

    private void HandleDomainException(object? sender, UnhandledExceptionEventArgs eventArgs)
    {
        _logger?.Error("进程发生未处理异常。", eventArgs.ExceptionObject as Exception);
        _logger?.WriteCrashReport("进程发生未处理异常。", eventArgs.ExceptionObject as Exception);
    }
}
