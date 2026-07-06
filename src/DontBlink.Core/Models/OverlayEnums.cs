namespace DontBlink.Core.Models;

public enum OverlayLayerKind
{
    Vignette,
    EdgeMask,
    Anchor,
    ReferenceLine,
    Image
}

public enum AnchorStyle
{
    Dot = 0,
    Ring = 1,
    ShortCross = 2,
    LongCross = 3,
    RingDot = 4,
    CornerBracketsHollowCross = 5
}

public enum ReferenceOrientation
{
    Horizontal,
    Vertical
}

public enum ReferenceStyle
{
    Short,
    Full
}

public enum ReferenceEndpointStyle
{
    None,
    Round,
    Dot,
    Ring,
    Arrow,
    Bar,
    Diamond
}

public enum OverlayTargetKind
{
    Display,
    Window
}

[Flags]
public enum HotKeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8
}
