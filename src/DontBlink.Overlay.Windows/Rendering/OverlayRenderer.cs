using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DontBlink.Core.Models;

namespace DontBlink.Overlay.Windows.Rendering;

/// <summary>
/// 为实际覆盖窗口与内嵌预览提供同一套图层几何、绘制和命中规则。
/// </summary>
public sealed class OverlayRenderer
{
    private const double SnapDistance = 8;
    private readonly Canvas _canvas;
    private OverlayProfile? _profile;
    private DragState? _drag;

    public OverlayRenderer(Canvas canvas)
    {
        _canvas = canvas;
        _canvas.MouseMove += ContinueDrag;
        _canvas.MouseLeftButtonUp += EndDrag;
    }

    public bool IsInteractive { get; set; }
    public bool ShowSelection { get; set; }
    public bool EnableSnapping { get; set; } = true;
    public double RenderScale { get; set; } = 1;
    public Guid? SelectedLayerId { get; set; }

    public event EventHandler<OverlayLayer>? LayerChanged;
    public event EventHandler<OverlayLayer>? LayerSelected;
    public event EventHandler<OverlayLayer>? InteractionCompleted;

    public void Render(OverlayProfile? profile)
    {
        _profile = profile;
        _canvas.Children.Clear();
        if (profile is null || _canvas.ActualWidth <= 0 || _canvas.ActualHeight <= 0)
        {
            return;
        }

        foreach (var layer in profile.Layers.Where(item => item.IsVisible))
        {
            foreach (var element in CreateElements(layer))
            {
                element.Opacity = layer.Opacity;
                AttachInteraction(element, layer, GetMoveAction(layer));
                _canvas.Children.Add(element);
            }
        }

        if (ShowSelection
            && SelectedLayerId is Guid selectedId
            && profile.Layers.FirstOrDefault(item => item.Id == selectedId) is { IsVisible: true } selected)
        {
            AddSelection(selected);
        }
    }

    private IEnumerable<FrameworkElement> CreateElements(OverlayLayer layer)
    {
        return layer.Kind switch
        {
            OverlayLayerKind.Vignette => [CreateVignette(layer)],
            OverlayLayerKind.EdgeMask => CreateEdgeMasks(layer),
            OverlayLayerKind.Anchor => [CreateAnchor(layer)],
            OverlayLayerKind.ReferenceLine => [CreateReferenceLine(layer)],
            OverlayLayerKind.Image => CreateImage(layer),
            _ => []
        };
    }

    private Rectangle CreateVignette(OverlayLayer layer)
    {
        var color = ParseColor(layer.Color);
        var brush = new RadialGradientBrush
        {
            Center = new Point(layer.CenterX, layer.CenterY),
            GradientOrigin = new Point(layer.CenterX, layer.CenterY),
            RadiusX = layer.RangeX,
            RadiusY = layer.RangeY,
            MappingMode = BrushMappingMode.RelativeToBoundingBox
        };
        brush.GradientStops.Add(new GradientStop(
            Color.FromArgb(0, color.R, color.G, color.B),
            Math.Clamp(1 - layer.Feather, 0, 0.99)));
        brush.GradientStops.Add(new GradientStop(color, 1));
        return new Rectangle
        {
            Width = _canvas.ActualWidth,
            Height = _canvas.ActualHeight,
            Fill = brush
        };
    }

    private IEnumerable<FrameworkElement> CreateEdgeMasks(OverlayLayer layer)
    {
        var uniform = Scale(layer.TopWidth);
        var top = layer.UseUniformEdgeWidth ? uniform : Scale(layer.TopWidth);
        var bottom = layer.UseUniformEdgeWidth ? uniform : Scale(layer.BottomWidth);
        var left = layer.UseUniformEdgeWidth ? uniform : Scale(layer.LeftWidth);
        var right = layer.UseUniformEdgeWidth ? uniform : Scale(layer.RightWidth);
        var color = ParseColor(layer.Color);

        if (layer.TopEnabled && top > 0)
            yield return CreateEdge(layer, color, 0, 0, _canvas.ActualWidth, top, true, false);
        if (layer.BottomEnabled && bottom > 0)
            yield return CreateEdge(layer, color, 0, _canvas.ActualHeight - bottom, _canvas.ActualWidth, bottom, true, true);
        if (layer.LeftEnabled && left > 0)
            yield return CreateEdge(layer, color, 0, 0, left, _canvas.ActualHeight, false, false);
        if (layer.RightEnabled && right > 0)
            yield return CreateEdge(layer, color, _canvas.ActualWidth - right, 0, right, _canvas.ActualHeight, false, true);
    }

    private static Rectangle CreateEdge(
        OverlayLayer layer,
        Color color,
        double left,
        double top,
        double width,
        double height,
        bool vertical,
        bool reverse)
    {
        Brush brush = new SolidColorBrush(color);
        if (layer.IsGradient)
        {
            var transparent = Color.FromArgb(0, color.R, color.G, color.B);
            brush = new LinearGradientBrush(
                reverse ? transparent : color,
                reverse ? color : transparent,
                vertical ? new Point(0.5, 0) : new Point(0, 0.5),
                vertical ? new Point(0.5, 1) : new Point(1, 0.5));
        }

        var rectangle = new Rectangle { Width = width, Height = height, Fill = brush };
        Canvas.SetLeft(rectangle, left);
        Canvas.SetTop(rectangle, top);
        return rectangle;
    }

    private FrameworkElement CreateAnchor(OverlayLayer layer)
    {
        var brush = new SolidColorBrush(ParseColor(layer.Color));
        var thickness = Scale(layer.Thickness);
        if (layer.AnchorStyle == AnchorStyle.LongCross)
        {
            var canvas = new Canvas { Width = _canvas.ActualWidth, Height = _canvas.ActualHeight };
            var horizontal = CreateHorizontalLine(brush, thickness, _canvas.ActualWidth);
            var vertical = CreateVerticalLine(brush, thickness, _canvas.ActualHeight);
            Canvas.SetTop(horizontal, layer.CenterY * _canvas.ActualHeight - thickness / 2);
            Canvas.SetLeft(vertical, layer.CenterX * _canvas.ActualWidth - thickness / 2);
            canvas.Children.Add(horizontal);
            canvas.Children.Add(vertical);
            return canvas;
        }

        var size = layer.AnchorStyle == AnchorStyle.RingDot
            ? Math.Max(Scale(layer.RingDiameter), Scale(layer.DotDiameter))
            : Scale(layer.Size);
        var grid = new Grid { Width = size, Height = size, Background = Brushes.Transparent };
        switch (layer.AnchorStyle)
        {
            case AnchorStyle.Dot:
                grid.Children.Add(new Ellipse { Fill = brush, Width = size, Height = size });
                break;
            case AnchorStyle.Ring:
                grid.Children.Add(new Ellipse
                {
                    Stroke = brush,
                    StrokeThickness = thickness,
                    Width = size,
                    Height = size
                });
                break;
            case AnchorStyle.ShortCross:
                grid.Children.Add(CreateHorizontalLine(brush, thickness, size));
                grid.Children.Add(CreateVerticalLine(brush, thickness, size));
                break;
            case AnchorStyle.RingDot:
                grid.Children.Add(new Ellipse
                {
                    Stroke = brush,
                    StrokeThickness = thickness,
                    Width = Scale(layer.RingDiameter),
                    Height = Scale(layer.RingDiameter)
                });
                grid.Children.Add(new Ellipse
                {
                    Fill = brush,
                    Width = Scale(layer.DotDiameter),
                    Height = Scale(layer.DotDiameter)
                });
                break;
            case AnchorStyle.CornerBracketsHollowCross:
                return CreateCornerBracketAnchor(layer, brush, thickness);
        }

        PositionAtCenter(grid, layer, size, size);
        return grid;
    }

    private FrameworkElement CreateCornerBracketAnchor(OverlayLayer layer, Brush brush, double thickness)
    {
        var size = Scale(layer.Size);
        var corner = Math.Min(Scale(layer.CornerLength), size / 2);
        var gap = Math.Min(Scale(layer.AnchorCenterGap), size / 3);
        var canvas = new Canvas { Width = size, Height = size, Background = Brushes.Transparent };

        AddCorner(0, 0, corner, corner, false, false);
        AddCorner(size, 0, corner, corner, true, false);
        AddCorner(0, size, corner, corner, false, true);
        AddCorner(size, size, corner, corner, true, true);

        var available = Math.Max(thickness * 4, size - (corner + gap) * 2);
        var crossSize = Math.Min(size * 0.38, available);
        var arm = Math.Max(thickness * 2.2, crossSize * 0.28);
        var half = crossSize / 2;
        var halfArm = Math.Min(arm / 2, half * 0.8);
        var center = size / 2;
        var hollowCross = new Polygon
        {
            Fill = Brushes.Transparent,
            Stroke = brush,
            StrokeThickness = thickness,
            StrokeLineJoin = PenLineJoin.Round,
            Points =
            [
                new(center - halfArm, center - half),
                new(center + halfArm, center - half),
                new(center + halfArm, center - halfArm),
                new(center + half, center - halfArm),
                new(center + half, center + halfArm),
                new(center + halfArm, center + halfArm),
                new(center + halfArm, center + half),
                new(center - halfArm, center + half),
                new(center - halfArm, center + halfArm),
                new(center - half, center + halfArm),
                new(center - half, center - halfArm),
                new(center - halfArm, center - halfArm)
            ]
        };
        canvas.Children.Add(hollowCross);
        PositionAtCenter(canvas, layer, size, size);
        return canvas;

        void AddCorner(double x, double y, double horizontal, double vertical, bool right, bool bottom)
        {
            var horizontalDirection = right ? -1 : 1;
            var verticalDirection = bottom ? -1 : 1;
            canvas.Children.Add(new Polyline
            {
                Stroke = brush,
                StrokeThickness = thickness,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Points =
                [
                    new(x + horizontalDirection * horizontal, y),
                    new(x, y),
                    new(x, y + verticalDirection * vertical)
                ]
            });
        }
    }

    private FrameworkElement CreateReferenceLine(OverlayLayer layer)
    {
        var brush = new SolidColorBrush(ParseColor(layer.Color));
        var thickness = Scale(layer.Thickness);
        var full = layer.ReferenceStyle == ReferenceStyle.Full;
        var total = layer.Orientation == ReferenceOrientation.Horizontal
            ? (full ? _canvas.ActualWidth : Scale(layer.Length))
            : (full ? _canvas.ActualHeight : Scale(layer.Length));
        var crossSize = Math.Max(Math.Max(thickness, Scale(layer.EndpointSize)), 8);
        var width = layer.Orientation == ReferenceOrientation.Horizontal ? total : crossSize;
        var height = layer.Orientation == ReferenceOrientation.Vertical ? total : crossSize;
        var canvas = new Canvas { Width = width, Height = height, Background = Brushes.Transparent };
        var gap = Math.Clamp(Scale(layer.ReferenceCenterGap), 0, total);
        var segmentLength = Math.Max(0, (total - gap) / 2);

        AddSegment(0, segmentLength);
        AddSegment(total - segmentLength, segmentLength);
        AddEndpoint(layer.StartEndpoint, 0, -1);
        AddEndpoint(layer.EndEndpoint, total, 1);
        if (gap > 0 && segmentLength > 0)
        {
            AddEndpoint(layer.InnerStartEndpoint, segmentLength, 1);
            AddEndpoint(layer.InnerEndEndpoint, total - segmentLength, -1);
        }

        if (full && layer.Orientation == ReferenceOrientation.Horizontal)
        {
            Canvas.SetTop(canvas, layer.CenterY * _canvas.ActualHeight - height / 2);
        }
        else if (full)
        {
            Canvas.SetLeft(canvas, layer.CenterX * _canvas.ActualWidth - width / 2);
        }
        else
        {
            PositionAtCenter(canvas, layer, width, height);
        }

        return canvas;

        void AddSegment(double start, double length)
        {
            if (length <= 0)
            {
                return;
            }

            var line = layer.Orientation == ReferenceOrientation.Horizontal
                ? CreateHorizontalLine(brush, thickness, length)
                : CreateVerticalLine(brush, thickness, length);
            if (layer.Orientation == ReferenceOrientation.Horizontal)
            {
                Canvas.SetLeft(line, start);
                Canvas.SetTop(line, (crossSize - thickness) / 2);
            }
            else
            {
                Canvas.SetLeft(line, (crossSize - thickness) / 2);
                Canvas.SetTop(line, start);
            }

            canvas.Children.Add(line);
        }

        void AddEndpoint(ReferenceEndpointStyle style, double position, int direction)
        {
            var endpoint = CreateReferenceEndpoint(style, brush, thickness, Scale(layer.EndpointSize),
                layer.Orientation, direction);
            if (endpoint is null)
            {
                return;
            }

            endpoint.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var endpointWidth = endpoint.Width;
            var endpointHeight = endpoint.Height;
            if (layer.Orientation == ReferenceOrientation.Horizontal)
            {
                Canvas.SetLeft(endpoint, position - endpointWidth / 2);
                Canvas.SetTop(endpoint, (crossSize - endpointHeight) / 2);
            }
            else
            {
                Canvas.SetLeft(endpoint, (crossSize - endpointWidth) / 2);
                Canvas.SetTop(endpoint, position - endpointHeight / 2);
            }

            canvas.Children.Add(endpoint);
        }
    }

    private static FrameworkElement? CreateReferenceEndpoint(
        ReferenceEndpointStyle style,
        Brush brush,
        double thickness,
        double size,
        ReferenceOrientation orientation,
        int direction)
    {
        size = Math.Max(size, thickness);
        return style switch
        {
            ReferenceEndpointStyle.None => null,
            ReferenceEndpointStyle.Round => new Ellipse
            {
                Width = thickness,
                Height = thickness,
                Fill = brush
            },
            ReferenceEndpointStyle.Dot => new Ellipse { Width = size, Height = size, Fill = brush },
            ReferenceEndpointStyle.Ring => new Ellipse
            {
                Width = size,
                Height = size,
                Stroke = brush,
                StrokeThickness = thickness
            },
            ReferenceEndpointStyle.Bar => orientation == ReferenceOrientation.Horizontal
                ? new Rectangle { Width = thickness, Height = size, Fill = brush }
                : new Rectangle { Width = size, Height = thickness, Fill = brush },
            ReferenceEndpointStyle.Diamond => new Polygon
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Fill,
                Fill = brush,
                Points = [new(size / 2, 0), new(size, size / 2), new(size / 2, size), new(0, size / 2)]
            },
            ReferenceEndpointStyle.Arrow => CreateArrow(),
            _ => null
        };

        Polygon CreateArrow()
        {
            PointCollection points;
            if (orientation == ReferenceOrientation.Horizontal)
            {
                points = direction < 0
                    ? [new(0, size / 2), new(size, 0), new(size, size)]
                    : [new(size, size / 2), new(0, 0), new(0, size)];
            }
            else
            {
                points = direction < 0
                    ? [new(size / 2, 0), new(0, size), new(size, size)]
                    : [new(size / 2, size), new(0, 0), new(size, 0)];
            }

            return new Polygon { Width = size, Height = size, Fill = brush, Points = points };
        }
    }

    private IEnumerable<FrameworkElement> CreateImage(OverlayLayer layer)
    {
        var path = layer.ImagePath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return [];
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            var width = Scale(layer.ImageWidth);
            var height = Scale(layer.ImageHeight);
            var image = new Image
            {
                Source = bitmap,
                Width = width,
                Height = height,
                Stretch = Stretch.Fill
            };
            PositionAtCenter(image, layer, width, height);
            return [image];
        }
        catch
        {
            // 图片保存后被外部破坏时跳过该图层，避免覆盖窗口整体失败。
            return [];
        }
    }

    private void AddSelection(OverlayLayer layer)
    {
        AddCenterGuides();
        var bounds = GetBounds(layer);
        if (bounds is Rect rectangle)
        {
            var outline = new Rectangle
            {
                Width = rectangle.Width,
                Height = rectangle.Height,
                Stroke = new SolidColorBrush(Color.FromRgb(77, 220, 255)),
                StrokeThickness = 1,
                StrokeDashArray = [4, 3],
                IsHitTestVisible = false
            };
            Canvas.SetLeft(outline, rectangle.Left);
            Canvas.SetTop(outline, rectangle.Top);
            _canvas.Children.Add(outline);
        }

        AddCoordinateLabel(layer);
        if (layer.IsLocked)
        {
            return;
        }

        if (layer.Kind == OverlayLayerKind.Vignette)
        {
            AddHandle(layer, DragAction.Move, layer.CenterX * _canvas.ActualWidth, layer.CenterY * _canvas.ActualHeight);
        }
        else if (layer.Kind == OverlayLayerKind.Image && bounds is Rect imageBounds)
        {
            AddImageHandles(layer, imageBounds);
        }
    }

    private void AddCenterGuides()
    {
        var guideBrush = new SolidColorBrush(Color.FromArgb(95, 77, 220, 255));
        var vertical = new Line
        {
            X1 = _canvas.ActualWidth / 2,
            X2 = _canvas.ActualWidth / 2,
            Y1 = 0,
            Y2 = _canvas.ActualHeight,
            Stroke = guideBrush,
            StrokeThickness = 1,
            StrokeDashArray = [2, 5],
            IsHitTestVisible = false
        };
        var horizontal = new Line
        {
            X1 = 0,
            X2 = _canvas.ActualWidth,
            Y1 = _canvas.ActualHeight / 2,
            Y2 = _canvas.ActualHeight / 2,
            Stroke = guideBrush,
            StrokeThickness = 1,
            StrokeDashArray = [2, 5],
            IsHitTestVisible = false
        };
        _canvas.Children.Add(vertical);
        _canvas.Children.Add(horizontal);
    }

    private void AddImageHandles(OverlayLayer layer, Rect bounds)
    {
        AddHandle(layer, DragAction.ResizeTopLeft, bounds.Left, bounds.Top);
        AddHandle(layer, DragAction.ResizeTopRight, bounds.Right, bounds.Top);
        AddHandle(layer, DragAction.ResizeBottomLeft, bounds.Left, bounds.Bottom);
        AddHandle(layer, DragAction.ResizeBottomRight, bounds.Right, bounds.Bottom);
        AddHandle(layer, DragAction.ResizeLeft, bounds.Left, bounds.Top + bounds.Height / 2);
        AddHandle(layer, DragAction.ResizeRight, bounds.Right, bounds.Top + bounds.Height / 2);
        AddHandle(layer, DragAction.ResizeTop, bounds.Left + bounds.Width / 2, bounds.Top);
        AddHandle(layer, DragAction.ResizeBottom, bounds.Left + bounds.Width / 2, bounds.Bottom);
    }

    private void AddHandle(OverlayLayer layer, DragAction action, double x, double y)
    {
        var handle = new Border
        {
            Width = 10,
            Height = 10,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Color.FromRgb(77, 220, 255)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1),
            Cursor = GetCursor(action)
        };
        Canvas.SetLeft(handle, x - 5);
        Canvas.SetTop(handle, y - 5);
        AttachInteraction(handle, layer, action);
        _canvas.Children.Add(handle);
    }

    private void AddCoordinateLabel(OverlayLayer layer)
    {
        var label = new Border
        {
            Padding = new Thickness(5, 2, 5, 2),
            Background = new SolidColorBrush(Color.FromArgb(220, 12, 18, 24)),
            CornerRadius = new CornerRadius(3),
            IsHitTestVisible = false,
            Child = new TextBlock
            {
                Text = $"X {layer.CenterX:P1}  Y {layer.CenterY:P1}",
                Foreground = Brushes.White,
                FontSize = 11
            }
        };
        Canvas.SetLeft(label, Math.Clamp(layer.CenterX * _canvas.ActualWidth + 10, 0, Math.Max(0, _canvas.ActualWidth - 110)));
        Canvas.SetTop(label, Math.Clamp(layer.CenterY * _canvas.ActualHeight + 10, 0, Math.Max(0, _canvas.ActualHeight - 28)));
        _canvas.Children.Add(label);
    }

    private Rect? GetBounds(OverlayLayer layer)
    {
        return layer.Kind switch
        {
            OverlayLayerKind.Vignette => new Rect(0, 0, _canvas.ActualWidth, _canvas.ActualHeight),
            OverlayLayerKind.EdgeMask => new Rect(0, 0, _canvas.ActualWidth, _canvas.ActualHeight),
            OverlayLayerKind.Anchor when layer.AnchorStyle == AnchorStyle.LongCross =>
                new Rect(0, 0, _canvas.ActualWidth, _canvas.ActualHeight),
            OverlayLayerKind.Anchor => CenteredBounds(layer, GetAnchorExtent(layer), GetAnchorExtent(layer)),
            OverlayLayerKind.ReferenceLine => GetReferenceBounds(layer),
            OverlayLayerKind.Image => CenteredBounds(layer, Scale(layer.ImageWidth), Scale(layer.ImageHeight)),
            _ => null
        };
    }

    private Rect GetReferenceBounds(OverlayLayer layer)
    {
        var thickness = Math.Max(Math.Max(Scale(layer.Thickness), Scale(layer.EndpointSize)), 8);
        var full = layer.ReferenceStyle == ReferenceStyle.Full;
        var width = layer.Orientation == ReferenceOrientation.Horizontal
            ? (full ? _canvas.ActualWidth : Scale(layer.Length))
            : thickness;
        var height = layer.Orientation == ReferenceOrientation.Vertical
            ? (full ? _canvas.ActualHeight : Scale(layer.Length))
            : thickness;
        if (full && layer.Orientation == ReferenceOrientation.Horizontal)
        {
            return new Rect(0, layer.CenterY * _canvas.ActualHeight - height / 2, width, height);
        }

        if (full)
        {
            return new Rect(layer.CenterX * _canvas.ActualWidth - width / 2, 0, width, height);
        }

        return CenteredBounds(layer, width, height);
    }

    private double GetAnchorExtent(OverlayLayer layer) =>
        layer.AnchorStyle == AnchorStyle.RingDot
            ? Math.Max(Scale(layer.RingDiameter), Scale(layer.DotDiameter))
            : Scale(layer.Size);

    private Rect CenteredBounds(OverlayLayer layer, double width, double height)
    {
        return new Rect(
            layer.CenterX * _canvas.ActualWidth - width / 2,
            layer.CenterY * _canvas.ActualHeight - height / 2,
            width,
            height);
    }

    private void AttachInteraction(FrameworkElement element, OverlayLayer layer, DragAction action)
    {
        if (!IsInteractive)
        {
            element.IsHitTestVisible = false;
            return;
        }

        element.Tag = new ElementContext(layer, layer.IsLocked ? DragAction.None : action);
        element.Cursor = layer.IsLocked ? Cursors.Arrow : GetCursor(action);
        element.MouseLeftButtonDown += BeginDrag;
    }

    private void BeginDrag(object sender, MouseButtonEventArgs eventArgs)
    {
        if (sender is not FrameworkElement { Tag: ElementContext context })
        {
            return;
        }

        SelectedLayerId = context.Layer.Id;
        LayerSelected?.Invoke(this, context.Layer);
        _drag = new DragState(
            context.Layer,
            context.Action,
            eventArgs.GetPosition(_canvas),
            context.Layer.CenterX,
            context.Layer.CenterY,
            context.Layer.ImageWidth,
            context.Layer.ImageHeight);
        _canvas.CaptureMouse();
        eventArgs.Handled = true;
        Render(_profile);
    }

    private void ContinueDrag(object sender, MouseEventArgs eventArgs)
    {
        if (_drag is null || eventArgs.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = eventArgs.GetPosition(_canvas);
        var deltaX = current.X - _drag.Start.X;
        var deltaY = current.Y - _drag.Start.Y;
        if (_drag.Action == DragAction.Move)
        {
            var x = _drag.StartX + deltaX / Math.Max(1, _canvas.ActualWidth);
            var y = _drag.StartY + deltaY / Math.Max(1, _canvas.ActualHeight);
            if (EnableSnapping && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                if (Math.Abs(x - 0.5) * _canvas.ActualWidth <= SnapDistance) x = 0.5;
                if (Math.Abs(y - 0.5) * _canvas.ActualHeight <= SnapDistance) y = 0.5;
            }

            _drag.Layer.CenterX = x;
            _drag.Layer.CenterY = y;
        }
        else if (_drag.Action != DragAction.None && _drag.Layer.Kind == OverlayLayerKind.Image)
        {
            ResizeImage(_drag, deltaX / SafeScale, deltaY / SafeScale);
        }

        LayerChanged?.Invoke(this, _drag.Layer);
        Render(_profile);
    }

    private static void ResizeImage(DragState drag, double deltaX, double deltaY)
    {
        var horizontal = drag.Action is DragAction.ResizeLeft or DragAction.ResizeTopLeft or DragAction.ResizeBottomLeft
            ? -deltaX
            : deltaX;
        var vertical = drag.Action is DragAction.ResizeTop or DragAction.ResizeTopLeft or DragAction.ResizeTopRight
            ? -deltaY
            : deltaY;

        if (drag.Action is DragAction.ResizeLeft or DragAction.ResizeRight)
        {
            drag.Layer.ImageWidth = drag.StartWidth + horizontal * 2;
        }
        else if (drag.Action is DragAction.ResizeTop or DragAction.ResizeBottom)
        {
            drag.Layer.ImageHeight = drag.StartHeight + vertical * 2;
        }
        else
        {
            var ratio = drag.StartWidth / Math.Max(1, drag.StartHeight);
            var change = Math.Abs(horizontal) >= Math.Abs(vertical)
                ? horizontal * 2
                : vertical * 2 * ratio;
            drag.Layer.ImageWidth = drag.StartWidth + change;
            drag.Layer.ImageHeight = drag.Layer.ImageWidth / ratio;
        }
    }

    private void EndDrag(object sender, MouseButtonEventArgs eventArgs)
    {
        if (_drag is not null)
        {
            LayerChanged?.Invoke(this, _drag.Layer);
            InteractionCompleted?.Invoke(this, _drag.Layer);
        }

        _drag = null;
        _canvas.ReleaseMouseCapture();
    }

    private DragAction GetMoveAction(OverlayLayer layer)
    {
        return layer.Kind is OverlayLayerKind.Anchor or OverlayLayerKind.ReferenceLine or OverlayLayerKind.Image
            ? DragAction.Move
            : DragAction.None;
    }

    private static Cursor GetCursor(DragAction action) => action switch
    {
        DragAction.Move => Cursors.SizeAll,
        DragAction.ResizeLeft or DragAction.ResizeRight => Cursors.SizeWE,
        DragAction.ResizeTop or DragAction.ResizeBottom => Cursors.SizeNS,
        DragAction.ResizeTopLeft or DragAction.ResizeBottomRight => Cursors.SizeNWSE,
        DragAction.ResizeTopRight or DragAction.ResizeBottomLeft => Cursors.SizeNESW,
        _ => Cursors.Arrow
    };

    private double Scale(double value) => value * SafeScale;
    private double SafeScale => double.IsFinite(RenderScale) && RenderScale > 0 ? RenderScale : 1;

    private void PositionAtCenter(FrameworkElement element, OverlayLayer layer, double width, double height)
    {
        Canvas.SetLeft(element, layer.CenterX * _canvas.ActualWidth - width / 2);
        Canvas.SetTop(element, layer.CenterY * _canvas.ActualHeight - height / 2);
    }

    private static Rectangle CreateHorizontalLine(Brush brush, double thickness, double width) =>
        new()
        {
            Fill = brush,
            Height = thickness,
            Width = width,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

    private static Rectangle CreateVerticalLine(Brush brush, double thickness, double height) =>
        new()
        {
            Fill = brush,
            Width = thickness,
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

    private static Color ParseColor(string value)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }
        catch
        {
            return Colors.Black;
        }
    }

    private sealed record ElementContext(OverlayLayer Layer, DragAction Action);

    private sealed record DragState(
        OverlayLayer Layer,
        DragAction Action,
        Point Start,
        double StartX,
        double StartY,
        double StartWidth,
        double StartHeight);

    private enum DragAction
    {
        None,
        Move,
        ResizeLeft,
        ResizeRight,
        ResizeTop,
        ResizeBottom,
        ResizeTopLeft,
        ResizeTopRight,
        ResizeBottomLeft,
        ResizeBottomRight
    }
}
