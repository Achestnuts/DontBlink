using DontBlink.Core.Models;

namespace DontBlink.Core.Tests;

public sealed class OverlayProfileTests
{
    [Fact]
    public void CreateDefault_ContainsEveryStaticCoreLayer()
    {
        var profile = OverlayProfile.CreateDefault();

        Assert.Equal(4, profile.Layers.Count);
        Assert.Contains(profile.Layers, layer => layer.Kind == OverlayLayerKind.Vignette);
        Assert.Contains(profile.Layers, layer => layer.Kind == OverlayLayerKind.EdgeMask);
        Assert.Contains(profile.Layers, layer => layer.Kind == OverlayLayerKind.Anchor);
        Assert.Contains(profile.Layers, layer => layer.Kind == OverlayLayerKind.ReferenceLine);
    }

    [Fact]
    public void DeepClone_WhenLayerChanges_DoesNotModifySource()
    {
        var source = OverlayProfile.CreateDefault();

        var clone = source.DeepClone("副本");
        clone.Layers[0].Opacity = 0.1;

        Assert.NotEqual(source.Id, clone.Id);
        Assert.NotEqual(source.Layers[0].Id, clone.Layers[0].Id);
        Assert.NotEqual(source.Layers[0].Opacity, clone.Layers[0].Opacity);
    }
}
