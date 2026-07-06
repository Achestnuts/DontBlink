using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DontBlink.App.Controls;

/// <summary>
/// 提供不依赖系统主题的 RGB 调色界面，透明度仍由图层参数独立控制。
/// </summary>
public sealed class ColorPickerDialog : Window
{
    private readonly bool _isEnglish;
    private readonly Canvas _colorArea = new() { Width = 260, Height = 170, Cursor = Cursors.Cross };
    private readonly Border _hueBase = new();
    private readonly Ellipse _marker = new()
    {
        Width = 12,
        Height = 12,
        Stroke = Brushes.White,
        StrokeThickness = 2,
        IsHitTestVisible = false
    };
    private readonly Slider _hueSlider = new() { Minimum = 0, Maximum = 360 };
    private readonly TextBox _hexBox = new() { Width = 110 };
    private readonly Border _preview = new() { Width = 54, Height = 31, BorderThickness = new Thickness(1) };
    private bool _updating;
    private double _hue;
    private double _saturation;
    private double _value;

    public ColorPickerDialog(Color initial, IEnumerable<string> recentColors, bool isEnglish)
    {
        _isEnglish = isEnglish;
        Title = T("选择颜色", "Choose color");
        Width = 350;
        Height = 490;
        MinWidth = 350;
        MinHeight = 490;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("WindowBrush");
        Foreground = (Brush)Application.Current.FindResource("PrimaryTextBrush");

        RgbToHsv(initial, out _hue, out _saturation, out _value);
        Content = BuildContent(recentColors);
        Loaded += (_, _) => RefreshVisuals();
    }

    public Color SelectedColor { get; private set; }

    private UIElement BuildContent(IEnumerable<string> recentColors)
    {
        var root = new Grid { Margin = new Thickness(18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        _hueBase.Width = _colorArea.Width;
        _hueBase.Height = _colorArea.Height;
        _colorArea.Children.Add(_hueBase);
        _colorArea.Children.Add(new Border
        {
            Width = _colorArea.Width,
            Height = _colorArea.Height,
            Background = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0)
        });
        _colorArea.Children.Add(new Border
        {
            Width = _colorArea.Width,
            Height = _colorArea.Height,
            Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90)
        });
        _colorArea.Children.Add(_marker);
        _colorArea.MouseLeftButtonDown += PickFromArea;
        _colorArea.MouseMove += PickFromArea;
        root.Children.Add(_colorArea);

        var huePanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        huePanel.Children.Add(new TextBlock
        {
            Text = T("色相", "Hue"),
            Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush")
        });
        _hueSlider.Background = CreateHueBrush();
        _hueSlider.Value = _hue;
        _hueSlider.ValueChanged += (_, _) =>
        {
            if (_updating) return;
            _hue = _hueSlider.Value;
            RefreshVisuals();
        };
        huePanel.Children.Add(_hueSlider);
        Grid.SetRow(huePanel, 1);
        root.Children.Add(huePanel);

        var valueRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        valueRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        valueRow.ColumnDefinitions.Add(new ColumnDefinition());
        valueRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _preview.BorderBrush = (Brush)Application.Current.FindResource("BorderStrongBrush");
        valueRow.Children.Add(_preview);
        _hexBox.Margin = new Thickness(8, 0, 0, 0);
        _hexBox.VerticalContentAlignment = VerticalAlignment.Center;
        _hexBox.LostFocus += (_, _) => CommitHex();
        _hexBox.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == Key.Enter)
            {
                CommitHex();
                eventArgs.Handled = true;
            }
        };
        Grid.SetColumn(_hexBox, 1);
        valueRow.Children.Add(_hexBox);
        var hint = new TextBlock
        {
            Text = "RGB",
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush")
        };
        Grid.SetColumn(hint, 2);
        valueRow.Children.Add(hint);
        Grid.SetRow(valueRow, 2);
        root.Children.Add(valueRow);

        var recent = recentColors
            .Select(TryParseColor)
            .Where(color => color is not null)
            .Select(color => color!.Value)
            .Distinct()
            .Take(8)
            .ToArray();
        if (recent.Length > 0)
        {
            var recentPanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            recentPanel.Children.Add(new TextBlock
            {
                Text = T("最近使用", "Recent"),
                Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush")
            });
            var swatches = new WrapPanel();
            foreach (var color in recent)
            {
                var button = new Button
                {
                    Width = 30,
                    Height = 30,
                    Padding = new Thickness(0),
                    ToolTip = $"#{color.R:X2}{color.G:X2}{color.B:X2}",
                    Background = new SolidColorBrush(color)
                };
                button.Click += (_, _) => SetFromColor(color);
                swatches.Children.Add(button);
            }
            recentPanel.Children.Add(swatches);
            Grid.SetRow(recentPanel, 3);
            root.Children.Add(recentPanel);
        }

        var note = new TextBlock
        {
            Margin = new Thickness(0, 12, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Text = T("透明度由图层的“不透明度”参数控制。", "Transparency is controlled by the layer opacity setting."),
            Foreground = (Brush)Application.Current.FindResource("SecondaryTextBrush")
        };
        Grid.SetRow(note, 4);
        root.Children.Add(note);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var cancel = new Button { Content = T("取消", "Cancel"), MinWidth = 74 };
        cancel.Click += (_, _) => DialogResult = false;
        var confirm = new Button { Content = T("确定", "OK"), MinWidth = 74 };
        confirm.Click += (_, _) =>
        {
            CommitHex();
            DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(confirm);
        Grid.SetRow(buttons, 5);
        root.Children.Add(buttons);
        return root;
    }

    private void PickFromArea(object sender, MouseEventArgs eventArgs)
    {
        if (eventArgs.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var point = eventArgs.GetPosition(_colorArea);
        _saturation = Math.Clamp(point.X / _colorArea.Width, 0, 1);
        _value = 1 - Math.Clamp(point.Y / _colorArea.Height, 0, 1);
        RefreshVisuals();
    }

    private void CommitHex()
    {
        var text = _hexBox.Text.Trim().TrimStart('#');
        if (text.Length == 8)
        {
            text = text[2..];
        }

        if (text.Length == 6 && int.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
        {
            SetFromColor(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            _hexBox.BorderBrush = (Brush)Application.Current.FindResource("BorderBrush");
        }
        else
        {
            _hexBox.BorderBrush = (Brush)Application.Current.FindResource("DangerBrush");
        }
    }

    private void SetFromColor(Color color)
    {
        RgbToHsv(color, out _hue, out _saturation, out _value);
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        SelectedColor = HsvToRgb(_hue, _saturation, _value);
        _hueBase.Background = new SolidColorBrush(HsvToRgb(_hue, 1, 1));
        _preview.Background = new SolidColorBrush(SelectedColor);
        _hexBox.Text = $"#{SelectedColor.R:X2}{SelectedColor.G:X2}{SelectedColor.B:X2}";
        Canvas.SetLeft(_marker, _saturation * _colorArea.Width - _marker.Width / 2);
        Canvas.SetTop(_marker, (1 - _value) * _colorArea.Height - _marker.Height / 2);
        _updating = true;
        _hueSlider.Value = _hue;
        _updating = false;
    }

    private static LinearGradientBrush CreateHueBrush()
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        for (var step = 0; step <= 6; step++)
        {
            brush.GradientStops.Add(new GradientStop(HsvToRgb(step * 60, 1, 1), step / 6d));
        }
        return brush;
    }

    private static Color HsvToRgb(double hue, double saturation, double value)
    {
        hue = (hue % 360 + 360) % 360;
        var chroma = value * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var (r, g, b) = hue switch
        {
            < 60 => (chroma, x, 0.0),
            < 120 => (x, chroma, 0.0),
            < 180 => (0.0, chroma, x),
            < 240 => (0.0, x, chroma),
            < 300 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x)
        };
        var m = value - chroma;
        return Color.FromRgb(
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }

    private static void RgbToHsv(Color color, out double hue, out double saturation, out double value)
    {
        var r = color.R / 255d;
        var g = color.G / 255d;
        var b = color.B / 255d;
        var maximum = Math.Max(r, Math.Max(g, b));
        var minimum = Math.Min(r, Math.Min(g, b));
        var delta = maximum - minimum;
        hue = delta == 0 ? 0
            : maximum == r ? 60 * (((g - b) / delta) % 6)
            : maximum == g ? 60 * ((b - r) / delta + 2)
            : 60 * ((r - g) / delta + 4);
        if (hue < 0) hue += 360;
        saturation = maximum == 0 ? 0 : delta / maximum;
        value = maximum;
    }

    private static Color? TryParseColor(string text)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(text);
        }
        catch
        {
            return null;
        }
    }

    private string T(string chinese, string english) => _isEnglish ? english : chinese;
}
