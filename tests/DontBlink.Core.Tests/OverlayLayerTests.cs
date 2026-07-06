using DontBlink.Core.Models;

namespace DontBlink.Core.Tests;

public sealed class OverlayLayerTests
{
    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0.4, 0.4)]
    [InlineData(2, 1)]
    public void Opacity_WhenValueIsOutsideRange_IsClamped(double input, double expected)
    {
        var layer = OverlayLayer.Create(OverlayLayerKind.Anchor);

        layer.Opacity = input;

        Assert.Equal(expected, layer.Opacity);
    }

    [Fact]
    public void NumericParameters_WhenValueIsNotFinite_UseSafeFallback()
    {
        var layer = OverlayLayer.Create(OverlayLayerKind.Vignette);

        layer.CenterX = double.NaN;
        layer.Thickness = double.PositiveInfinity;

        Assert.Equal(0.5, layer.CenterX);
        Assert.Equal(2, layer.Thickness);
    }

    [Theory]
    [InlineData("65d9f1", "#FF65D9F1")]
    [InlineData("#8065d9f1", "#8065D9F1")]
    [InlineData("不是颜色", "#FF000000")]
    public void Color_WhenInputVaries_IsNormalized(string input, string expected)
    {
        var layer = OverlayLayer.Create(OverlayLayerKind.Anchor);

        layer.Color = input;

        Assert.Equal(expected, layer.Color);
    }

    [Fact]
    public void NewGeometryParameters_WhenValuesAreHostile_AreClampedToSafeRanges()
    {
        var layer = OverlayLayer.Create(OverlayLayerKind.ReferenceLine);

        layer.ReferenceCenterGap = double.PositiveInfinity;
        layer.EndpointSize = -20;
        layer.RingDiameter = double.NaN;
        layer.DotDiameter = 99999;
        layer.CornerLength = -1;

        Assert.Equal(0, layer.ReferenceCenterGap);
        Assert.Equal(1, layer.EndpointSize);
        Assert.Equal(72, layer.RingDiameter);
        Assert.Equal(1000, layer.DotDiameter);
        Assert.Equal(1, layer.CornerLength);
    }

    [Fact]
    public void Clone_PreservesNewPresetAndEndpointParameters()
    {
        var source = OverlayLayer.Create(OverlayLayerKind.ReferenceLine);
        source.ReferenceCenterGap = 48;
        source.EndpointSize = 18;
        source.StartEndpoint = ReferenceEndpointStyle.Arrow;
        source.EndEndpoint = ReferenceEndpointStyle.Diamond;
        source.InnerStartEndpoint = ReferenceEndpointStyle.Ring;
        source.InnerEndEndpoint = ReferenceEndpointStyle.Bar;

        var clone = source.Clone();

        Assert.Equal(source.ReferenceCenterGap, clone.ReferenceCenterGap);
        Assert.Equal(source.EndpointSize, clone.EndpointSize);
        Assert.Equal(source.StartEndpoint, clone.StartEndpoint);
        Assert.Equal(source.EndEndpoint, clone.EndEndpoint);
        Assert.Equal(source.InnerStartEndpoint, clone.InnerStartEndpoint);
        Assert.Equal(source.InnerEndEndpoint, clone.InnerEndEndpoint);
    }
}
