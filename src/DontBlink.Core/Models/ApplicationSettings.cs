namespace DontBlink.Core.Models;

public sealed class ApplicationSettings
{
    public int FormatVersion { get; set; } = 1;
    public string Language { get; set; } = "zh-CN";
    public Guid? LastProfileId { get; set; }
    public bool RunAtStartup { get; set; }
    public HotKeyGesture ToggleHotKey { get; set; } = HotKeyGesture.Default;
    public string PreviewBackground { get; set; } = "Scene";
    public string? PreviewBackgroundImagePath { get; set; }
}

public sealed class HotKeyGesture
{
    public HotKeyModifiers Modifiers { get; set; } = HotKeyModifiers.Alt;
    public int VirtualKey { get; set; } = 0x59;
    public string KeyName { get; set; } = "Y";

    public static HotKeyGesture Default => new();

    public HotKeyGesture Clone() => new()
    {
        Modifiers = Modifiers,
        VirtualKey = VirtualKey,
        KeyName = KeyName
    };

    public override string ToString()
    {
        var names = new List<string>();
        if (Modifiers.HasFlag(HotKeyModifiers.Control)) names.Add("Ctrl");
        if (Modifiers.HasFlag(HotKeyModifiers.Alt)) names.Add("Alt");
        if (Modifiers.HasFlag(HotKeyModifiers.Shift)) names.Add("Shift");
        if (Modifiers.HasFlag(HotKeyModifiers.Windows)) names.Add("Win");
        names.Add(KeyName);
        return string.Join('+', names);
    }
}
