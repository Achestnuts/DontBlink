namespace DontBlink.Platform.Windows.Windows;

public readonly record struct PhysicalRect(int Left, int Top, int Width, int Height)
{
    public bool IsEmpty => Width <= 0 || Height <= 0;
}
