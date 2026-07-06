using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DontBlink.Core.Models;

/// <summary>
/// 使用统一模型承载各图层参数，使排序、复制和配置迁移不依赖具体渲染控件。
/// </summary>
public sealed class OverlayLayer : INotifyPropertyChanged
{
    private string _name = "图层";
    private bool _isVisible = true;
    private bool _isLocked;
    private double _opacity = 0.7;
    private string _color = "#FF000000";
    private double _centerX = 0.5;
    private double _centerY = 0.5;
    private double _rangeX = 0.72;
    private double _rangeY = 0.72;
    private double _feather = 0.35;
    private double _size = 72;
    private double _thickness = 2;
    private double _length = 280;
    private double _anchorCenterGap = 10;
    private double _ringDiameter = 72;
    private double _dotDiameter = 8;
    private double _cornerLength = 18;
    private double _referenceCenterGap;
    private double _endpointSize = 12;
    private double _topWidth = 32;
    private double _bottomWidth = 32;
    private double _leftWidth = 40;
    private double _rightWidth = 40;
    private double _imageWidth = 160;
    private double _imageHeight = 160;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; set; } = Guid.NewGuid();

    public OverlayLayerKind Kind { get; set; }

    public string Name
    {
        get => _name;
        set => SetField(ref _name, string.IsNullOrWhiteSpace(value) ? "图层" : value.Trim());
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value);
    }

    public bool IsLocked
    {
        get => _isLocked;
        set => SetField(ref _isLocked, value);
    }

    public double Opacity
    {
        get => _opacity;
        set => SetField(ref _opacity, ClampFinite(value, 0, 1, 0.7));
    }

    public string Color
    {
        get => _color;
        set => SetField(ref _color, NormalizeColor(value));
    }

    public double CenterX
    {
        get => _centerX;
        set => SetField(ref _centerX, ClampFinite(value, 0, 1, 0.5));
    }

    public double CenterY
    {
        get => _centerY;
        set => SetField(ref _centerY, ClampFinite(value, 0, 1, 0.5));
    }

    public double RangeX
    {
        get => _rangeX;
        set => SetField(ref _rangeX, ClampFinite(value, 0.05, 1, 0.72));
    }

    public double RangeY
    {
        get => _rangeY;
        set => SetField(ref _rangeY, ClampFinite(value, 0.05, 1, 0.72));
    }

    public double Feather
    {
        get => _feather;
        set => SetField(ref _feather, ClampFinite(value, 0.01, 1, 0.35));
    }

    public double Size
    {
        get => _size;
        set => SetField(ref _size, ClampFinite(value, 1, 2000, 72));
    }

    public double Thickness
    {
        get => _thickness;
        set => SetField(ref _thickness, ClampFinite(value, 0.5, 100, 2));
    }

    public double Length
    {
        get => _length;
        set => SetField(ref _length, ClampFinite(value, 1, 10000, 280));
    }

    public double AnchorCenterGap
    {
        get => _anchorCenterGap;
        set => SetField(ref _anchorCenterGap, ClampFinite(value, 0, 1000, 10));
    }

    public double RingDiameter
    {
        get => _ringDiameter;
        set => SetField(ref _ringDiameter, ClampFinite(value, 1, 2000, 72));
    }

    public double DotDiameter
    {
        get => _dotDiameter;
        set => SetField(ref _dotDiameter, ClampFinite(value, 1, 1000, 8));
    }

    public double CornerLength
    {
        get => _cornerLength;
        set => SetField(ref _cornerLength, ClampFinite(value, 1, 1000, 18));
    }

    public double ReferenceCenterGap
    {
        get => _referenceCenterGap;
        set => SetField(ref _referenceCenterGap, ClampFinite(value, 0, 10000, 0));
    }

    public double EndpointSize
    {
        get => _endpointSize;
        set => SetField(ref _endpointSize, ClampFinite(value, 1, 500, 12));
    }

    public bool UseUniformEdgeWidth { get; set; } = true;
    public bool IsGradient { get; set; }
    public bool TopEnabled { get; set; } = true;
    public bool BottomEnabled { get; set; } = true;
    public bool LeftEnabled { get; set; } = true;
    public bool RightEnabled { get; set; } = true;

    public double TopWidth
    {
        get => _topWidth;
        set => SetField(ref _topWidth, ClampFinite(value, 0, 2000, 32));
    }

    public double BottomWidth
    {
        get => _bottomWidth;
        set => SetField(ref _bottomWidth, ClampFinite(value, 0, 2000, 32));
    }

    public double LeftWidth
    {
        get => _leftWidth;
        set => SetField(ref _leftWidth, ClampFinite(value, 0, 2000, 40));
    }

    public double RightWidth
    {
        get => _rightWidth;
        set => SetField(ref _rightWidth, ClampFinite(value, 0, 2000, 40));
    }

    public AnchorStyle AnchorStyle { get; set; } = AnchorStyle.Ring;
    public ReferenceOrientation Orientation { get; set; }
    public ReferenceStyle ReferenceStyle { get; set; }
    public bool LinkOuterEndpoints { get; set; } = true;
    public ReferenceEndpointStyle StartEndpoint { get; set; }
    public ReferenceEndpointStyle EndEndpoint { get; set; }
    public ReferenceEndpointStyle InnerStartEndpoint { get; set; }
    public ReferenceEndpointStyle InnerEndEndpoint { get; set; }
    public string? ImagePath { get; set; }

    public double ImageWidth
    {
        get => _imageWidth;
        set => SetField(ref _imageWidth, ClampFinite(value, 1, 8192, 160));
    }

    public double ImageHeight
    {
        get => _imageHeight;
        set => SetField(ref _imageHeight, ClampFinite(value, 1, 8192, 160));
    }

    public OverlayLayer Clone()
    {
        var clone = (OverlayLayer)MemberwiseClone();
        clone.Id = Guid.NewGuid();
        clone.PropertyChanged = null;
        clone.Name = $"{Name} - 副本";
        return clone;
    }

    public static OverlayLayer Create(OverlayLayerKind kind)
    {
        return kind switch
        {
            OverlayLayerKind.Vignette => new OverlayLayer
            {
                Kind = kind,
                Name = "暗角",
                Color = "#FF000000",
                Opacity = 0.72
            },
            OverlayLayerKind.EdgeMask => new OverlayLayer
            {
                Kind = kind,
                Name = "边缘遮挡",
                Color = "#FF000000",
                Opacity = 0.24
            },
            OverlayLayerKind.Anchor => new OverlayLayer
            {
                Kind = kind,
                Name = "视觉锚点",
                Color = "#FFE8F8FC",
                Opacity = 0.82
            },
            OverlayLayerKind.ReferenceLine => new OverlayLayer
            {
                Kind = kind,
                Name = "参考线",
                Color = "#FF65D9F1",
                Opacity = 0.55,
                Size = 1
            },
            OverlayLayerKind.Image => new OverlayLayer
            {
                Kind = kind,
                Name = "PNG 图层",
                Color = "#FFFFFFFF",
                Opacity = 1
            },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    private static double ClampFinite(double value, double minimum, double maximum, double fallback)
    {
        return double.IsFinite(value) ? Math.Clamp(value, minimum, maximum) : fallback;
    }

    private static string NormalizeColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "#FF000000";
        }

        var text = value.Trim().ToUpperInvariant();
        if (!text.StartsWith('#'))
        {
            text = $"#{text}";
        }

        if (text.Length == 7)
        {
            text = $"#FF{text[1..]}";
        }

        return text.Length == 9 && text[1..].All(Uri.IsHexDigit) ? text : "#FF000000";
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
