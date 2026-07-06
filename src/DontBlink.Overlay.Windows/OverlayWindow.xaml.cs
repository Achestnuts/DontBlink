using System.Windows;
using System.Windows.Interop;
using DontBlink.Core.Models;
using DontBlink.Overlay.Windows.Interop;
using DontBlink.Overlay.Windows.Rendering;
using DontBlink.Platform.Windows.Windows;

namespace DontBlink.Overlay.Windows;

/// <summary>
/// 动态渲染配置图层，并在非编辑状态保持完全穿透。
/// </summary>
public partial class OverlayWindow : Window
{
    private readonly OverlayRenderer _renderer;
    private OverlayProfile? _profile;
    private nint _handle;

    public OverlayWindow()
    {
        InitializeComponent();
        _renderer = new OverlayRenderer(RootCanvas);
        _renderer.LayerChanged += (_, layer) => LayerDragged?.Invoke(this, layer);
        _renderer.InteractionCompleted += (_, layer) => LayerInteractionCompleted?.Invoke(this, layer);
        SizeChanged += (_, _) => _renderer.Render(_profile);
    }

    public event EventHandler<OverlayLayer>? LayerDragged;
    public event EventHandler<OverlayLayer>? LayerInteractionCompleted;

    public void ApplyProfile(OverlayProfile profile)
    {
        _profile = profile;
        _renderer.Render(profile);
    }

    public void MoveTo(PhysicalRect bounds)
    {
        if (_handle != 0 && !bounds.IsEmpty)
        {
            NativeWindowStyles.Move(_handle, bounds);
        }
    }

    public void SetInteractive(bool interactive)
    {
        _renderer.IsInteractive = interactive;
        RootCanvas.IsHitTestVisible = interactive;
        if (_handle != 0)
        {
            NativeWindowStyles.SetInteractive(_handle, interactive);
        }
    }

    protected override void OnSourceInitialized(EventArgs eventArgs)
    {
        base.OnSourceInitialized(eventArgs);
        _handle = new WindowInteropHelper(this).Handle;
        NativeWindowStyles.SetInteractive(_handle, false);
    }
}
