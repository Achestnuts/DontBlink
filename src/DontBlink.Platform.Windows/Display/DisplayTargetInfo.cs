using DontBlink.Platform.Windows.Windows;

namespace DontBlink.Platform.Windows.Display;

public sealed record DisplayTargetInfo(
    string DeviceName,
    bool IsPrimary,
    PhysicalRect Bounds,
    uint Dpi)
{
    public int ScalingPercent => (int)Math.Round(Dpi / 96d * 100);

    public string DisplayName =>
        $"{(IsPrimary ? "主屏" : "副屏")} · {DeviceName} · {Bounds.Width}×{Bounds.Height} · {ScalingPercent}%";
}
