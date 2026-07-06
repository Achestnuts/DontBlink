namespace DontBlink.Platform.Windows.Windows;

public sealed record WindowTargetInfo(nint Handle, string Title, string ProcessName)
{
    public string DisplayName => $"{Title}  ·  {ProcessName}";
}
