using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DontBlink.Core.Models;
using DontBlink.Overlay.Windows.Rendering;

namespace DontBlink.App.Tests;

public sealed class OverlayRendererTests
{
    public static TheoryData<AnchorStyle> AnchorStyles =>
        new(Enum.GetValues<AnchorStyle>());

    [Fact]
    public void Render_WhenPreviewUsesScale_MapsDipAndSelectionToCanvas()
    {
        Exception? observedException = null;
        double renderedWidth = 0;
        double renderedLeft = 0;
        var childCount = 0;
        var cursor = Cursors.Arrow;
        var thread = new Thread(() =>
        {
            try
            {
                var canvas = new Canvas { Width = 800, Height = 450 };
                canvas.Measure(new Size(800, 450));
                canvas.Arrange(new Rect(0, 0, 800, 450));
                var layer = OverlayLayer.Create(OverlayLayerKind.Anchor);
                layer.Size = 100;
                var profile = new OverlayProfile { Layers = [layer] };
                var renderer = new OverlayRenderer(canvas)
                {
                    IsInteractive = true,
                    ShowSelection = true,
                    SelectedLayerId = layer.Id,
                    RenderScale = 0.5
                };

                renderer.Render(profile);

                var visual = Assert.IsType<Grid>(canvas.Children[0]);
                renderedWidth = visual.Width;
                renderedLeft = Canvas.GetLeft(visual);
                childCount = canvas.Children.Count;
                cursor = visual.Cursor;
            }
            catch (Exception exception)
            {
                observedException = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(observedException);
        Assert.Equal(50, renderedWidth);
        Assert.Equal(375, renderedLeft);
        Assert.True(childCount >= 5);
        Assert.Equal(Cursors.SizeAll, cursor);
    }

    [Fact]
    public void DefaultHotKey_IsAltY()
    {
        var gesture = HotKeyGesture.Default;

        Assert.Equal(HotKeyModifiers.Alt, gesture.Modifiers);
        Assert.Equal(0x59, gesture.VirtualKey);
        Assert.Equal("Alt+Y", gesture.ToString());
    }

    [Theory]
    [MemberData(nameof(AnchorStyles))]
    public void Render_WhenUsingEveryAnchorPreset_CreatesFiniteVisual(AnchorStyle style)
    {
        RunInSta(() =>
        {
            var canvas = ArrangeCanvas();
            var layer = OverlayLayer.Create(OverlayLayerKind.Anchor);
            layer.AnchorStyle = style;
            layer.Size = 96;
            layer.RingDiameter = 80;
            layer.DotDiameter = 10;
            var renderer = new OverlayRenderer(canvas);

            renderer.Render(new OverlayProfile { Layers = [layer] });

            var visual = Assert.IsAssignableFrom<FrameworkElement>(canvas.Children[0]);
            Assert.True(double.IsFinite(visual.Width));
            Assert.True(double.IsFinite(visual.Height));
            Assert.True(visual.Width > 0);
            Assert.True(visual.Height > 0);
        });
    }

    [Fact]
    public void Render_WhenReferenceGapExceedsTotalLength_DoesNotCreateNegativeGeometry()
    {
        RunInSta(() =>
        {
            var canvas = ArrangeCanvas();
            var layer = OverlayLayer.Create(OverlayLayerKind.ReferenceLine);
            layer.Length = 40;
            layer.ReferenceCenterGap = 500;
            layer.StartEndpoint = ReferenceEndpointStyle.Arrow;
            layer.EndEndpoint = ReferenceEndpointStyle.Diamond;
            layer.InnerStartEndpoint = ReferenceEndpointStyle.Ring;
            layer.InnerEndEndpoint = ReferenceEndpointStyle.Bar;
            var renderer = new OverlayRenderer(canvas);

            renderer.Render(new OverlayProfile { Layers = [layer] });

            var visual = Assert.IsType<Canvas>(canvas.Children[0]);
            Assert.Equal(40, visual.Width);
            Assert.All(
                visual.Children.OfType<FrameworkElement>(),
                child =>
                {
                    Assert.True(double.IsFinite(child.Width));
                    Assert.True(double.IsFinite(child.Height));
                    Assert.True(child.Width >= 0);
                    Assert.True(child.Height >= 0);
                });
        });
    }

    [Fact]
    public void Render_WhenReferenceUsesFourIndependentEndpoints_RendersAllEndpoints()
    {
        RunInSta(() =>
        {
            var canvas = ArrangeCanvas();
            var layer = OverlayLayer.Create(OverlayLayerKind.ReferenceLine);
            layer.ReferenceCenterGap = 60;
            layer.StartEndpoint = ReferenceEndpointStyle.Dot;
            layer.EndEndpoint = ReferenceEndpointStyle.Diamond;
            layer.InnerStartEndpoint = ReferenceEndpointStyle.Arrow;
            layer.InnerEndEndpoint = ReferenceEndpointStyle.Ring;
            var renderer = new OverlayRenderer(canvas);

            renderer.Render(new OverlayProfile { Layers = [layer] });

            var visual = Assert.IsType<Canvas>(canvas.Children[0]);
            Assert.Equal(6, visual.Children.Count);
        });
    }

    private static Canvas ArrangeCanvas()
    {
        var canvas = new Canvas { Width = 800, Height = 450 };
        canvas.Measure(new Size(800, 450));
        canvas.Arrange(new Rect(0, 0, 800, 450));
        return canvas;
    }

    private static void RunInSta(Action action)
    {
        Exception? observedException = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                observedException = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(observedException);
    }
}
