using System;
using System.Globalization;
using System.Windows.Data;
using DontBlink.Core.Models;

namespace DontBlink.App.Controls;

internal sealed class LayerKindIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            OverlayLayerKind.Vignette => "◒",
            OverlayLayerKind.EdgeMask => "▣",
            OverlayLayerKind.Anchor => "⊕",
            OverlayLayerKind.ReferenceLine => "╋",
            OverlayLayerKind.Image => "▧",
            _ => "◆"
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
