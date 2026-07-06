using System.Text;

namespace DontBlink.Infrastructure.Diagnostics;

/// <summary>
/// 仅记录应用状态与错误，不接触或保存任何屏幕内容。
/// </summary>
public sealed class FileLogger
{
    private const long MaximumLogBytes = 2 * 1024 * 1024;
    private readonly object _syncRoot = new();
    private readonly string _logPath;

    public FileLogger(string dataDirectory)
    {
        var logDirectory = Path.Combine(dataDirectory, "logs");
        try
        {
            Directory.CreateDirectory(logDirectory);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            throw new UnauthorizedAccessException(
                $"数据目录不可写：{dataDirectory}。请将程序放到当前用户可写目录后重试。",
                exception);
        }

        _logPath = Path.Combine(logDirectory, "dontblink.log");
    }

    public void Info(string message) => Write("信息", message);

    public void Error(string message, Exception? exception = null)
    {
        Write("错误", exception is null ? message : $"{message}{Environment.NewLine}{exception}");
    }

    public void WriteCrashReport(string message, Exception? exception)
    {
        lock (_syncRoot)
        {
            var directory = Path.Combine(Path.GetDirectoryName(_logPath)!, "crash-reports");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, $"crash-{DateTime.Now:yyyyMMdd-HHmmss-fff}.txt");
            File.WriteAllText(
                path,
                $"{DateTimeOffset.Now:O}{Environment.NewLine}{message}{Environment.NewLine}{exception}",
                new UTF8Encoding(false));
        }
    }

    private void Write(string level, string message)
    {
        lock (_syncRoot)
        {
            RotateIfNeeded();
            var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {message}{Environment.NewLine}";
            File.AppendAllText(_logPath, line, new UTF8Encoding(false));
        }
    }

    private void RotateIfNeeded()
    {
        var file = new FileInfo(_logPath);
        if (!file.Exists || file.Length < MaximumLogBytes)
        {
            return;
        }

        var backupPath = $"{_logPath}.1";
        File.Move(_logPath, backupPath, true);
    }
}
