using System;
using System.Windows;
using System.Windows.Controls;

namespace DontBlink.App.Controls;

internal sealed class TextPromptDialog : Window
{
    private readonly System.Windows.Controls.TextBox _textBox;

    public TextPromptDialog(Window owner, string title, string prompt, string initialValue)
    {
        Owner = owner;
        Title = title;
        Width = 380;
        Height = 170;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (System.Windows.Media.Brush)FindResource("WindowBrush");

        _textBox = new System.Windows.Controls.TextBox { Text = initialValue, Margin = new Thickness(0, 8, 0, 12) };
        var confirm = new Button
        {
            Content = owner.TryFindResource("Confirm")?.ToString() ?? "确定",
            IsDefault = true,
            MinWidth = 80
        };
        confirm.Click += (_, _) =>
        {
            if (!string.IsNullOrWhiteSpace(_textBox.Text))
            {
                DialogResult = true;
            }
        };
        var cancel = new Button
        {
            Content = owner.TryFindResource("Cancel")?.ToString() ?? "取消",
            IsCancel = true,
            MinWidth = 80
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { confirm, cancel }
        };
        Content = new StackPanel
        {
            Margin = new Thickness(18),
            Children = { new TextBlock { Text = prompt }, _textBox, buttons }
        };
    }

    public string Value => _textBox.Text.Trim();
}
