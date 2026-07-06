using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using DontBlink.Core.Models;
using DontBlink.Overlay.Windows.Rendering;

namespace DontBlink.App.Controls;

/// <summary>
/// 负责目标比例映射和预览背景，图层几何全部交给共用渲染器。
/// </summary>
public partial class OverlayPreviewControl : UserControl
{
    private readonly OverlayRenderer _renderer;
    private OverlayProfile? _profile;
    private double _targetPixelWidth = 1920;
    private double _targetPixelHeight = 1080;
    private double _targetDpi = 96;

    public OverlayPreviewControl()
    {
        InitializeComponent();
        _renderer = new OverlayRenderer(OverlayCanvas)
        {
            IsInteractive = true,
            ShowSelection = true,
            EnableSnapping = true
        };
        _renderer.LayerChanged += (_, layer) => LayerChanged?.Invoke(this, layer);
        _renderer.LayerSelected += (_, layer) => LayerSelected?.Invoke(this, layer);
        _renderer.InteractionCompleted += (_, layer) => InteractionCompleted?.Invoke(this, layer);
        SizeChanged += (_, _) => UpdateViewport();
        OverlayCanvas.SizeChanged += (_, _) => _renderer.Render(_profile);
    }

    public event EventHandler<OverlayLayer>? LayerChanged;
    public event EventHandler<OverlayLayer>? LayerSelected;
    public event EventHandler<OverlayLayer>? InteractionCompleted;

    public void ApplyProfile(OverlayProfile? profile)
    {
        _profile = profile;
        _renderer.Render(profile);
    }

    public void SelectLayer(Guid? layerId)
    {
        _renderer.SelectedLayerId = layerId;
        _renderer.Render(_profile);
    }

    public void SetTarget(double pixelWidth, double pixelHeight, double dpi)
    {
        pixelWidth = Math.Max(1, pixelWidth);
        pixelHeight = Math.Max(1, pixelHeight);
        dpi = Math.Max(1, dpi);
        if (Math.Abs(_targetPixelWidth - pixelWidth) < 0.1
            && Math.Abs(_targetPixelHeight - pixelHeight) < 0.1
            && Math.Abs(_targetDpi - dpi) < 0.1)
        {
            return;
        }

        _targetPixelWidth = pixelWidth;
        _targetPixelHeight = pixelHeight;
        _targetDpi = dpi;
        UpdateViewport();
    }

    public void SetBackground(string mode, string? imagePath)
    {
        SceneBackground.Visibility = mode == "Scene" ? Visibility.Visible : Visibility.Collapsed;
        SolidBackground.Visibility = mode is "Black" or "Gray" ? Visibility.Visible : Visibility.Collapsed;
        CheckerBackground.Visibility = mode == "Checker" ? Visibility.Visible : Visibility.Collapsed;
        ImageBackground.Visibility = mode == "Image" ? Visibility.Visible : Visibility.Collapsed;
        SolidBackground.Fill = new System.Windows.Media.SolidColorBrush(
            mode == "Black"
                ? System.Windows.Media.Colors.Black
                : System.Windows.Media.Color.FromRgb(43, 51, 60));

        if (mode == "Image")
        {
            ImageBackground.Source = null;
        }

        if (mode == "Image" && !string.IsNullOrWhiteSpace(imagePath) && File.Exists(imagePath))
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                ImageBackground.Source = bitmap;
            }
            catch
            {
                ImageBackground.Source = null;
            }
        }

        if (mode == "Image" && ImageBackground.Source is null)
        {
            ImageBackground.Visibility = Visibility.Collapsed;
            SceneBackground.Visibility = Visibility.Visible;
        }
    }

    private void UpdateViewport()
    {
        if (ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var ratio = _targetPixelWidth / _targetPixelHeight;
        var availableRatio = ActualWidth / ActualHeight;
        var width = availableRatio > ratio ? ActualHeight * ratio : ActualWidth;
        var height = availableRatio > ratio ? ActualHeight : ActualWidth / ratio;
        Frame.Width = Math.Max(1, width);
        Frame.Height = Math.Max(1, height);
        OverlayCanvas.Width = Frame.Width;
        OverlayCanvas.Height = Frame.Height;

        var targetDipWidth = _targetPixelWidth * 96d / _targetDpi;
        _renderer.RenderScale = Frame.Width / Math.Max(1, targetDipWidth);
        _renderer.Render(_profile);
    }
}
