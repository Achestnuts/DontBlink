using System;
using System.Windows;
using System.Windows.Controls;

namespace DontBlink.App.Controls;

internal sealed class ShareCodeDialog : Window
{
    private readonly TextBox _textBox;

    public ShareCodeDialog(Window owner, string title, string prompt)
    {
        Owner = owner;
        Title = title;
        Width = 620;
        Height = 360;
        MinWidth = 480;
        MinHeight = 260;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (System.Windows.Media.Brush)FindResource("WindowBrush");

        _textBox = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var confirm = new Button
        {
            Content = owner.TryFindResource("Confirm")?.ToString() ?? "确定",
            IsDefault = true,
            MinWidth = 90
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
            MinWidth = 90
        };
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children = { confirm, cancel }
        };
        var grid = new Grid { Margin = new Thickness(18) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.Children.Add(new TextBlock { Text = prompt, Margin = new Thickness(0, 0, 0, 8) });
        Grid.SetRow(_textBox, 1);
        grid.Children.Add(_textBox);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(buttons);
        Content = grid;
    }

    public string Value => _textBox.Text.Trim();
}
