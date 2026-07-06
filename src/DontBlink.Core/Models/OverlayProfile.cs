using System.Collections.ObjectModel;

namespace DontBlink.Core.Models;

/// <summary>
/// 与目标程序无关、可跨分辨率复用的视觉配置。
/// </summary>
public sealed class OverlayProfile
{
    public const int CurrentFormatVersion = 2;

    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "默认配置";
    public ObservableCollection<OverlayLayer> Layers { get; set; } = [];

    public static OverlayProfile CreateDefault()
    {
        return new OverlayProfile
        {
            Layers =
            [
                OverlayLayer.Create(OverlayLayerKind.Vignette),
                OverlayLayer.Create(OverlayLayerKind.EdgeMask),
                OverlayLayer.Create(OverlayLayerKind.Anchor),
                OverlayLayer.Create(OverlayLayerKind.ReferenceLine)
            ]
        };
    }

    public OverlayProfile DeepClone(string name)
    {
        var layers = new ObservableCollection<OverlayLayer>();
        foreach (var source in Layers)
        {
            var clone = source.Clone();
            clone.Name = source.Name;
            layers.Add(clone);
        }

        return new OverlayProfile
        {
            FormatVersion = CurrentFormatVersion,
            Id = Guid.NewGuid(),
            Name = name,
            Layers = layers
        };
    }
}
