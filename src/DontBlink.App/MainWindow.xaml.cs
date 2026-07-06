using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DontBlink.App.Controls;
using DontBlink.Core.Models;
using DontBlink.Infrastructure.Configuration;
using DontBlink.Infrastructure.Diagnostics;
using DontBlink.Overlay.Windows;
using DontBlink.Platform.Windows.Display;
using DontBlink.Platform.Windows.Input;
using DontBlink.Platform.Windows.Startup;
using DontBlink.Platform.Windows.Windows;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace DontBlink.App;

/// <summary>
/// 组合配置、平台目标、覆盖渲染和桌面应用生命周期。
/// </summary>
public partial class MainWindow : Window
{
    private readonly FileLogger _logger;
    private readonly ProfileStore _profileStore;
    private readonly PngAssetService _pngAssetService = new();
    private readonly ProfileExchangeService _profileExchangeService = new();
    private readonly WindowService _windowService = new();
    private readonly DisplayService _displayService = new();
    private readonly ObservableCollection<OverlayProfile> _profiles = [];
    private readonly DispatcherTimer _targetTimer;
    private readonly DispatcherTimer _saveTimer;
    private ApplicationSettings _settings;
    private OverlayProfile? _profile;
    private OverlayWindow? _overlayWindow;
    private GlobalHotKey? _globalHotKey;
    private HotKeyGesture? _pendingHotKey;
    private string? _hotKeyError;
    private Forms.NotifyIcon? _trayIcon;
    private bool _overlayRequested;
    private bool _overlayActuallyVisible;
    private bool _exitRequested;
    private bool _initializing = true;
    private int _hotKeyIdentifier = 0xDB01;
    private PhysicalRect? _lastOverlayBounds;
    private Panel? _parameterContainer;
    private Point _layerDragStart;
    private OverlayLayer? _draggedLayer;
    private readonly List<string> _recentColors = [];

    public MainWindow()
    {
        InitializeComponent();

        var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
        _logger = new FileLogger(dataDirectory);
        _profileStore = new ProfileStore(dataDirectory, _logger);
        _settings = _profileStore.LoadSettings();
        _targetTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Background, TrackTarget, Dispatcher);
        _saveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, SavePendingChanges, Dispatcher)
        {
            IsEnabled = false
        };

        SourceInitialized += HandleSourceInitialized;
        Loaded += HandleLoaded;
        PreviewControl.LayerSelected += (_, layer) =>
        {
            if (!ReferenceEquals(LayerListBox.SelectedItem, layer))
            {
                LayerListBox.SelectedItem = layer;
                LayerListBox.ScrollIntoView(layer);
            }
        };
        PreviewControl.LayerChanged += (_, _) =>
        {
            ApplyAndSave();
        };
        PreviewControl.InteractionCompleted += (_, _) => BuildParameterPanel();
        ApplyLanguage(_settings.Language);
        Closing += HandleClosing;
    }

    private bool IsEnglish => _settings.Language == "en-US";

    private void HandleLoaded(object sender, RoutedEventArgs eventArgs)
    {
        LoadProfiles();
        PopulateLayerKinds();
        PopulatePreviewBackgrounds();
        RefreshTargets();
        StartupCheckBox.IsChecked = StartupRegistration.IsEnabled();
        HotKeyTextBox.Text = _settings.ToggleHotKey.ToString();
        LanguageComboBox.SelectedIndex = IsEnglish ? 1 : 0;
        PreviewControl.SetBackground(_settings.PreviewBackground, _settings.PreviewBackgroundImagePath);
        CreateTrayIcon();
        _targetTimer.Start();
        _initializing = false;
        UpdateStatus();
        _logger.Info("控制面板已启动。");
    }

    private void HandleSourceInitialized(object? sender, EventArgs eventArgs)
    {
        _globalHotKey = GlobalHotKey.TryRegister(
            this,
            _hotKeyIdentifier,
            _settings.ToggleHotKey,
            ToggleOverlay,
            out var nativeError);
        if (_globalHotKey is null)
        {
            _logger.Error($"全局热键注册失败：{_settings.ToggleHotKey}，Win32 错误码 {nativeError}。");
            _hotKeyError =
                $"{_settings.ToggleHotKey} {L("已被其他程序占用", "is already in use")} ({nativeError})";
            ShowStatus(_hotKeyError, Brushes.Orange);
        }
        else
        {
            _logger.Info($"全局热键注册成功：{_settings.ToggleHotKey}。");
        }
    }

    private void LoadProfiles()
    {
        foreach (var profile in _profileStore.LoadProfiles())
        {
            _profiles.Add(profile);
        }

        ProfileComboBox.ItemsSource = _profiles;
        ProfileComboBox.SelectedItem =
            _profiles.FirstOrDefault(item => item.Id == _settings.LastProfileId) ?? _profiles[0];
    }

    private void SelectProfile(OverlayProfile? profile)
    {
        if (ReferenceEquals(_profile, profile) || profile is null)
        {
            return;
        }

        UnsubscribeProfile(_profile);
        _profile = profile;
        SubscribeProfile(profile);
        LayerListBox.ItemsSource = profile.Layers;
        LayerListBox.SelectedIndex = profile.Layers.Count > 0 ? 0 : -1;
        _settings.LastProfileId = profile.Id;
        ApplyProfile();
        ScheduleSave();
        _logger.Info($"已选择配置：{profile.Name}。");
    }

    private void SubscribeProfile(OverlayProfile profile)
    {
        profile.Layers.CollectionChanged += LayersCollectionChanged;
        foreach (var layer in profile.Layers)
        {
            layer.PropertyChanged += LayerPropertyChanged;
        }
    }

    private void UnsubscribeProfile(OverlayProfile? profile)
    {
        if (profile is null)
        {
            return;
        }

        profile.Layers.CollectionChanged -= LayersCollectionChanged;
        foreach (var layer in profile.Layers)
        {
            layer.PropertyChanged -= LayerPropertyChanged;
        }
    }

    private void LayersCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        if (eventArgs.OldItems is not null)
            foreach (OverlayLayer layer in eventArgs.OldItems) layer.PropertyChanged -= LayerPropertyChanged;
        if (eventArgs.NewItems is not null)
            foreach (OverlayLayer layer in eventArgs.NewItems) layer.PropertyChanged += LayerPropertyChanged;
        ApplyAndSave();
    }

    private void LayerPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        ApplyAndSave();
    }

    private void ApplyAndSave()
    {
        ApplyProfile();
        ScheduleSave();
    }

    private void ApplyProfile()
    {
        if (_profile is not null)
        {
            _overlayWindow?.ApplyProfile(_profile);
            PreviewControl.ApplyProfile(_profile);
        }
    }

    private void ScheduleSave()
    {
        if (_initializing)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SavePendingChanges(object? sender, EventArgs eventArgs)
    {
        _saveTimer.Stop();
        try
        {
            if (_profile is not null)
            {
                _profileStore.SaveProfile(_profile);
            }

            _profileStore.SaveSettings(_settings);
            _logger.Info("配置与应用设置已保存。");
        }
        catch (Exception exception)
        {
            _logger.Error("自动保存失败。", exception);
            ShowStatus(L("自动保存失败，请检查 data 目录", "Auto-save failed; check the data directory"), Brushes.OrangeRed);
        }
    }

    private void RefreshTargets()
    {
        var previous = (TargetComboBox.SelectedItem as TargetOption)?.Value;
        TargetComboBox.DisplayMemberPath = "DisplayName";
        TargetComboBox.ItemsSource = DisplayRadioButton.IsChecked == true
            ? _displayService.EnumerateTargets()
                .Select(item => new TargetOption(
                    item,
                    $"{(item.IsPrimary ? L("主屏", "Primary") : L("副屏", "Secondary"))}"
                    + $" · {item.DeviceName} · {item.Bounds.Width}×{item.Bounds.Height} · {item.ScalingPercent}%"))
                .ToArray()
            : _windowService.EnumerateTargets()
                .Select(item => new TargetOption(item, item.DisplayName))
                .ToArray();
        if (previous is DisplayTargetInfo oldDisplay)
        {
            TargetComboBox.SelectedItem = TargetComboBox.Items.Cast<TargetOption>()
                .FirstOrDefault(item => item.Value is DisplayTargetInfo display
                    && display.DeviceName == oldDisplay.DeviceName);
        }
        else if (previous is WindowTargetInfo oldWindow)
        {
            TargetComboBox.SelectedItem = TargetComboBox.Items.Cast<TargetOption>()
                .FirstOrDefault(item => item.Value is WindowTargetInfo window
                    && window.Handle == oldWindow.Handle);
        }

        if (TargetComboBox.SelectedIndex < 0 && TargetComboBox.Items.Count > 0)
        {
            TargetComboBox.SelectedIndex = 0;
        }

        UpdatePreviewTarget();
    }

    private void UpdatePreviewTarget()
    {
        if (TargetComboBox.SelectedItem is TargetOption { Value: DisplayTargetInfo display })
        {
            PreviewControl.SetTarget(display.Bounds.Width, display.Bounds.Height, display.Dpi);
        }
        else if (TargetComboBox.SelectedItem is TargetOption { Value: WindowTargetInfo window }
                 && _windowService.TryGetClientArea(window.Handle, out var area))
        {
            PreviewControl.SetTarget(area.Width, area.Height, _displayService.GetWindowDpi(window.Handle));
        }
        else
        {
            PreviewControl.SetTarget(1920, 1080, 96);
        }
    }

    private void TrackTarget(object? sender, EventArgs eventArgs)
    {
        UpdatePreviewTarget();
        if (!_overlayRequested || _profile is null)
        {
            SetOverlayVisible(false);
            return;
        }

        var editMode = EditModeCheckBox.IsChecked == true;
        if (TargetComboBox.SelectedItem is TargetOption { Value: DisplayTargetInfo display })
        {
            var panelHandle = new WindowInteropHelper(this).Handle;
            var panelOccludesTarget = !editMode
                && _windowService.ForegroundWindow == panelHandle
                && _displayService.IsWindowOnDisplay(panelHandle, display);
            if (panelOccludesTarget)
            {
                SetOverlayVisible(false);
                return;
            }

            ShowOverlayAt(display.Bounds);
            return;
        }

        if (TargetComboBox.SelectedItem is TargetOption { Value: WindowTargetInfo window })
        {
            var valid = _windowService.Exists(window.Handle)
                && !_windowService.IsMinimized(window.Handle)
                && (editMode || _windowService.IsForeground(window.Handle));
            if (valid && _windowService.TryGetClientArea(window.Handle, out var area))
            {
                ShowOverlayAt(area);
                return;
            }
        }

        SetOverlayVisible(false);
    }

    private void ShowOverlayAt(PhysicalRect area)
    {
        EnsureOverlay();
        var overlay = _overlayWindow!;
        if (_lastOverlayBounds != area)
        {
            overlay.MoveTo(area);
            _lastOverlayBounds = area;
        }

        if (!overlay.IsVisible)
        {
            overlay.Show();
            overlay.MoveTo(area);
        }

        if (!_overlayActuallyVisible)
        {
            _overlayActuallyVisible = true;
            _logger.Info("覆盖层进入可见状态。");
            UpdateStatus();
        }
    }

    private void EnsureOverlay()
    {
        if (_overlayWindow is not null)
        {
            return;
        }

        _overlayWindow = new OverlayWindow();
        _overlayWindow.LayerDragged += (_, _) => ApplyAndSave();
        _overlayWindow.LayerInteractionCompleted += (_, _) => BuildParameterPanel();
        _overlayWindow.ApplyProfile(_profile!);
        _overlayWindow.SetInteractive(EditModeCheckBox.IsChecked == true);
    }

    private void SetOverlayVisible(bool visible)
    {
        if (!visible)
        {
            if (_overlayActuallyVisible)
            {
                _overlayWindow?.Hide();
            }
        }

        if (_overlayActuallyVisible != visible)
        {
            _overlayActuallyVisible = visible;
            _logger.Info(visible ? "覆盖层进入可见状态。" : "覆盖层按目标规则隐藏。");
            UpdateStatus();
        }
    }

    private void ToggleOverlay()
    {
        _overlayRequested = !_overlayRequested;
        _logger.Info(_overlayRequested ? "用户开启覆盖层。" : "用户关闭覆盖层。");
        if (!_overlayRequested)
        {
            SetOverlayVisible(false);
        }
        else
        {
            TrackTarget(this, EventArgs.Empty);
        }

        UpdateStatus();
    }

    private void UpdateStatus()
    {
        OverlayToggleButton.Content = _overlayRequested
            ? ResourceText("StopOverlay")
            : ResourceText("StartOverlay");
        if (_hotKeyError is not null)
        {
            ShowStatus(_hotKeyError, Brushes.Orange);
            return;
        }

        if (!_overlayRequested)
        {
            ShowStatus(ResourceText("OverlayOff"), Brushes.SlateGray);
        }
        else if (_overlayActuallyVisible)
        {
            ShowStatus(ResourceText("OverlayOn"), Brushes.LimeGreen);
        }
        else
        {
            ShowStatus(ResourceText("OverlayPaused"), Brushes.Goldenrod);
        }
    }

    private void ShowStatus(string text, System.Windows.Media.Brush color)
    {
        StatusText.Text = text;
        StatusIndicator.Fill = color;
    }

    private void BuildParameterPanel()
    {
        ParameterPanel.Children.Clear();
        _parameterContainer = ParameterPanel;
        if (LayerListBox.SelectedItem is not OverlayLayer layer)
        {
            ParameterPanel.Children.Add(new TextBlock { Text = ResourceText("NoSelection") });
            return;
        }

        _parameterContainer = AddParameterSection(L("通用", "General"));
        AddTextBox(L("名称", "Name"), layer.Name, value => layer.Name = value);
        AddCheckBox(L("显示图层", "Visible"), layer.IsVisible, value => layer.IsVisible = value);
        AddCheckBox(L("锁定画布编辑", "Lock canvas editing"), layer.IsLocked, value => layer.IsLocked = value);
        AddSlider(L("不透明度", "Opacity"), 0, 1, layer.Opacity, value => layer.Opacity = value, "%", 100);
        AddColorEditor(layer);

        _parameterContainer = AddParameterSection(GetLayerSectionName(layer.Kind));
        switch (layer.Kind)
        {
            case OverlayLayerKind.Vignette:
                AddPosition(layer);
                AddSlider(L("横向范围", "Horizontal range"), 0.05, 1, layer.RangeX, value => layer.RangeX = value, "%", 100);
                AddSlider(L("纵向范围", "Vertical range"), 0.05, 1, layer.RangeY, value => layer.RangeY = value, "%", 100);
                AddSlider(L("羽化", "Feather"), 0.01, 1, layer.Feather, value => layer.Feather = value, "%", 100);
                break;
            case OverlayLayerKind.EdgeMask:
                AddCheckBox(L("统一边宽", "Uniform width"), layer.UseUniformEdgeWidth, value => layer.UseUniformEdgeWidth = value);
                AddCheckBox(L("渐变边缘", "Gradient"), layer.IsGradient, value => layer.IsGradient = value);
                AddEdgeSetting(L("顶部", "Top"), () => layer.TopEnabled, value => layer.TopEnabled = value,
                    () => layer.TopWidth, value => layer.TopWidth = value);
                AddEdgeSetting(L("底部", "Bottom"), () => layer.BottomEnabled, value => layer.BottomEnabled = value,
                    () => layer.BottomWidth, value => layer.BottomWidth = value);
                AddEdgeSetting(L("左侧", "Left"), () => layer.LeftEnabled, value => layer.LeftEnabled = value,
                    () => layer.LeftWidth, value => layer.LeftWidth = value);
                AddEdgeSetting(L("右侧", "Right"), () => layer.RightEnabled, value => layer.RightEnabled = value,
                    () => layer.RightWidth, value => layer.RightWidth = value);
                break;
            case OverlayLayerKind.Anchor:
                AddPosition(layer);
                AddEnumCombo(L("形状", "Shape"), Enum.GetValues<AnchorStyle>(), layer.AnchorStyle,
                    value => layer.AnchorStyle = value, rebuildPanel: true);
                AddAnchorParameters(layer);
                break;
            case OverlayLayerKind.ReferenceLine:
                AddPosition(layer);
                AddEnumCombo(L("方向", "Orientation"), Enum.GetValues<ReferenceOrientation>(), layer.Orientation,
                    value => layer.Orientation = value);
                AddEnumCombo(L("长度模式", "Length mode"), Enum.GetValues<ReferenceStyle>(), layer.ReferenceStyle,
                    value => layer.ReferenceStyle = value, rebuildPanel: true);
                if (layer.ReferenceStyle == ReferenceStyle.Short)
                {
                    AddSlider(L("总长度", "Total length"), 10, 2000, layer.Length, value => layer.Length = value, "DIP");
                }
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                AddSlider(L("中央空白", "Center gap"), 0, 2000, layer.ReferenceCenterGap,
                    value => layer.ReferenceCenterGap = value, "DIP");
                AddSlider(L("端点尺寸", "Endpoint size"), 1, 100, layer.EndpointSize,
                    value => layer.EndpointSize = value, "DIP");
                AddCheckBox(L("联动外侧起点和终点", "Link outer endpoints"), layer.LinkOuterEndpoints, value =>
                {
                    layer.LinkOuterEndpoints = value;
                    if (value) layer.EndEndpoint = layer.StartEndpoint;
                    Dispatcher.BeginInvoke(BuildParameterPanel);
                });
                AddEnumCombo(L("外侧起点", "Outer start"), Enum.GetValues<ReferenceEndpointStyle>(),
                    layer.StartEndpoint, value =>
                    {
                        layer.StartEndpoint = value;
                        if (layer.LinkOuterEndpoints) layer.EndEndpoint = value;
                    }, rebuildPanel: layer.LinkOuterEndpoints);
                AddEnumCombo(L("外侧终点", "Outer end"), Enum.GetValues<ReferenceEndpointStyle>(),
                    layer.EndEndpoint, value => layer.EndEndpoint = value, isEnabled: !layer.LinkOuterEndpoints);
                AddEnumCombo(L("内侧起点", "Inner start"), Enum.GetValues<ReferenceEndpointStyle>(),
                    layer.InnerStartEndpoint, value => layer.InnerStartEndpoint = value);
                AddEnumCombo(L("内侧终点", "Inner end"), Enum.GetValues<ReferenceEndpointStyle>(),
                    layer.InnerEndEndpoint, value => layer.InnerEndEndpoint = value);
                break;
            case OverlayLayerKind.Image:
                AddPosition(layer);
                AddSlider(L("宽度", "Width"), 1, 2000, layer.ImageWidth, value => layer.ImageWidth = value, "DIP");
                AddSlider(L("高度", "Height"), 1, 2000, layer.ImageHeight, value => layer.ImageHeight = value, "DIP");
                _parameterContainer.Children.Add(new TextBlock
                {
                    Text = layer.ImagePath ?? L("未导入图片", "No image imported"),
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Brush)FindResource("SecondaryTextBrush")
                });
                break;
        }
    }

    private void AddAnchorParameters(OverlayLayer layer)
    {
        switch (layer.AnchorStyle)
        {
            case AnchorStyle.Dot:
                AddSlider(L("圆点直径", "Dot diameter"), 2, 500, layer.Size, value => layer.Size = value, "DIP");
                break;
            case AnchorStyle.Ring:
                AddSlider(L("圆环直径", "Ring diameter"), 2, 500, layer.Size, value => layer.Size = value, "DIP");
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                break;
            case AnchorStyle.ShortCross:
                AddSlider(L("尺寸", "Size"), 2, 500, layer.Size, value => layer.Size = value, "DIP");
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                break;
            case AnchorStyle.LongCross:
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                break;
            case AnchorStyle.RingDot:
                AddSlider(L("圆环直径", "Ring diameter"), 2, 500, layer.RingDiameter,
                    value => layer.RingDiameter = value, "DIP");
                AddSlider(L("圆点直径", "Dot diameter"), 1, 200, layer.DotDiameter,
                    value => layer.DotDiameter = value, "DIP");
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                break;
            case AnchorStyle.CornerBracketsHollowCross:
                AddSlider(L("整体尺寸", "Overall size"), 16, 500, layer.Size, value => layer.Size = value, "DIP");
                AddSlider(L("线宽", "Thickness"), 0.5, 30, layer.Thickness, value => layer.Thickness = value, "DIP");
                AddSlider(L("中心空隙", "Center gap"), 0, 160, layer.AnchorCenterGap,
                    value => layer.AnchorCenterGap = value, "DIP");
                AddSlider(L("角标长度", "Corner length"), 1, 200, layer.CornerLength,
                    value => layer.CornerLength = value, "DIP");
                break;
        }
    }

    private void AddPosition(OverlayLayer layer)
    {
        AddSlider(L("中心 X", "Center X"), 0, 1, layer.CenterX, value => layer.CenterX = value, "%", 100);
        AddSlider(L("中心 Y", "Center Y"), 0, 1, layer.CenterY, value => layer.CenterY = value, "%", 100);
    }

    private void AddEdgeSetting(
        string name,
        Func<bool> enabled,
        Action<bool> setEnabled,
        Func<double> width,
        Action<double> setWidth)
    {
        AddCheckBox($"{name} {L("启用", "enabled")}", enabled(), setEnabled);
        AddSlider($"{name} {L("宽度", "width")}", 0, 500, width(), setWidth, "DIP");
    }

    private StackPanel AddParameterSection(string title)
    {
        var content = new StackPanel { Margin = new Thickness(9, 3, 9, 9) };
        var expander = new Expander
        {
            Header = title,
            IsExpanded = true,
            Background = (Brush)FindResource("PanelRaisedBrush"),
            BorderBrush = (Brush)FindResource("BorderBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Content = content
        };
        ParameterPanel.Children.Add(expander);
        return content;
    }

    private string GetLayerSectionName(OverlayLayerKind kind) => kind switch
    {
        OverlayLayerKind.Vignette => L("暗角参数", "Vignette"),
        OverlayLayerKind.EdgeMask => L("边缘参数", "Edge mask"),
        OverlayLayerKind.Anchor => L("锚点参数", "Anchor"),
        OverlayLayerKind.ReferenceLine => L("参考线参数", "Reference line"),
        OverlayLayerKind.Image => L("PNG 参数", "PNG"),
        _ => L("类型参数", "Layer")
    };

    private void AddTextBox(string label, string value, Action<string> setter)
    {
        AddLabel(label);
        var textBox = new TextBox { Text = value };
        textBox.LostFocus += (_, _) =>
        {
            setter(textBox.Text);
            LayerListBox.Items.Refresh();
            ApplyAndSave();
        };
        _parameterContainer!.Children.Add(textBox);
    }

    private void AddCheckBox(string label, bool value, Action<bool> setter)
    {
        var checkBox = new CheckBox { Content = label, IsChecked = value };
        checkBox.Click += (_, _) =>
        {
            setter(checkBox.IsChecked == true);
            ApplyAndSave();
        };
        _parameterContainer!.Children.Add(checkBox);
    }

    private void AddSlider(
        string label,
        double minimum,
        double maximum,
        double value,
        Action<double> setter,
        string unit = "",
        double displayScale = 1)
    {
        var valueBox = new TextBox
        {
            Width = 70,
            TextAlignment = TextAlignment.Right,
            Text = (value * displayScale).ToString("0.##", CultureInfo.CurrentCulture)
        };
        var heading = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        heading.ColumnDefinitions.Add(new ColumnDefinition());
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(valueBox, 1);
        heading.Children.Add(valueBox);
        var unitText = new TextBlock
        {
            Text = unit,
            MinWidth = 30,
            Margin = new Thickness(5, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("SecondaryTextBrush")
        };
        Grid.SetColumn(unitText, 2);
        heading.Children.Add(unitText);
        var slider = new Slider { Minimum = minimum, Maximum = maximum, Value = value };
        var updating = false;
        slider.ValueChanged += (_, _) =>
        {
            if (updating) return;
            valueBox.Text = (slider.Value * displayScale).ToString("0.##", CultureInfo.CurrentCulture);
            setter(slider.Value);
            ApplyAndSave();
        };
        void CommitValue()
        {
            if (double.TryParse(valueBox.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed))
            {
                updating = true;
                slider.Value = Math.Clamp(parsed / displayScale, minimum, maximum);
                updating = false;
                valueBox.BorderBrush = (Brush)FindResource("BorderBrush");
                valueBox.Text = (slider.Value * displayScale).ToString("0.##", CultureInfo.CurrentCulture);
                setter(slider.Value);
                ApplyAndSave();
            }
            else
            {
                valueBox.BorderBrush = (Brush)FindResource("DangerBrush");
            }
        }

        valueBox.LostFocus += (_, _) => CommitValue();
        valueBox.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == Key.Enter)
            {
                CommitValue();
                eventArgs.Handled = true;
            }
        };
        _parameterContainer!.Children.Add(heading);
        _parameterContainer.Children.Add(slider);
    }

    private void AddEnumCombo<T>(
        string label,
        IEnumerable<T> values,
        T current,
        Action<T> setter,
        bool rebuildPanel = false,
        bool isEnabled = true)
        where T : struct, Enum
    {
        AddLabel(label);
        var options = values.Select(value => new EnumOption<T>(value, GetEnumName(value))).ToArray();
        var combo = new ComboBox
        {
            ItemsSource = options,
            DisplayMemberPath = nameof(EnumOption<T>.Name),
            SelectedItem = options.First(item => EqualityComparer<T>.Default.Equals(item.Value, current)),
            IsEnabled = isEnabled
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is EnumOption<T> option)
            {
                combo.ToolTip = option.Name;
                setter(option.Value);
                ApplyAndSave();
                if (rebuildPanel)
                {
                    Dispatcher.BeginInvoke(BuildParameterPanel);
                }
            }
        };
        combo.ToolTip = options.First(item => EqualityComparer<T>.Default.Equals(item.Value, current)).Name;
        _parameterContainer!.Children.Add(combo);
    }

    private void AddColorEditor(OverlayLayer layer)
    {
        AddLabel(L("颜色（ARGB）", "Color (ARGB)"));
        var row = new WrapPanel();
        var colors = new[] { "#FF000000", "#FFFFFFFF", "#FF65D9F1", "#FFFFD166", "#FFFF6B6B" }
            .Concat(_recentColors)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8);
        var text = new TextBox { Width = 118, Text = layer.Color };
        foreach (var color in colors)
        {
            var swatch = new Button
            {
                Width = 27,
                Height = 27,
                Padding = new Thickness(0),
                ToolTip = color,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color))
            };
            swatch.Click += (_, _) =>
            {
                layer.Color = color;
                text.Text = layer.Color;
                RememberColor(layer.Color);
                ApplyAndSave();
            };
            row.Children.Add(swatch);
        }

        void CommitColor()
        {
            var candidate = text.Text.Trim();
            if (!candidate.StartsWith('#')) candidate = $"#{candidate}";
            if (candidate.Length == 7) candidate = $"#FF{candidate[1..]}";
            if (candidate.Length == 9 && candidate[1..].All(Uri.IsHexDigit))
            {
                layer.Color = candidate;
                text.Text = layer.Color;
                text.BorderBrush = (Brush)FindResource("BorderBrush");
                RememberColor(layer.Color);
                ApplyAndSave();
            }
            else
            {
                text.BorderBrush = (Brush)FindResource("DangerBrush");
            }
        }

        text.LostFocus += (_, _) => CommitColor();
        text.KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.Key == Key.Enter)
            {
                CommitColor();
                eventArgs.Handled = true;
            }
        };
        row.Children.Add(text);
        var more = new Button
        {
            Content = L("更多颜色…", "More colors…"),
            MinWidth = 92
        };
        more.Click += (_, _) =>
        {
            var initial = (Color)ColorConverter.ConvertFromString(layer.Color);
            var dialog = new ColorPickerDialog(initial, _recentColors, IsEnglish) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                var selected = dialog.SelectedColor;
                layer.Color = $"#FF{selected.R:X2}{selected.G:X2}{selected.B:X2}";
                text.Text = layer.Color;
                RememberColor(layer.Color);
                ApplyAndSave();
                BuildParameterPanel();
            }
        };
        row.Children.Add(more);
        _parameterContainer!.Children.Add(row);
    }

    private void RememberColor(string color)
    {
        _recentColors.RemoveAll(item => string.Equals(item, color, StringComparison.OrdinalIgnoreCase));
        _recentColors.Insert(0, color);
        if (_recentColors.Count > 5) _recentColors.RemoveAt(_recentColors.Count - 1);
    }

    private string GetEnumName<T>(T value) where T : struct, Enum
    {
        return value switch
        {
            AnchorStyle.Dot => L("单点", "Dot"),
            AnchorStyle.Ring => L("空心圆", "Hollow ring"),
            AnchorStyle.ShortCross => L("短十字", "Short cross"),
            AnchorStyle.LongCross => L("长十字", "Full cross"),
            AnchorStyle.RingDot => L("圆圈套单点", "Ring with dot"),
            AnchorStyle.CornerBracketsHollowCross => L("四角折线包围空心十字", "Corner brackets with hollow cross"),
            ReferenceOrientation.Horizontal => L("水平", "Horizontal"),
            ReferenceOrientation.Vertical => L("垂直", "Vertical"),
            ReferenceStyle.Short => L("短线", "Short"),
            ReferenceStyle.Full => L("全幅", "Full span"),
            ReferenceEndpointStyle.None => L("无 / 平头", "None / flat"),
            ReferenceEndpointStyle.Round => L("圆头", "Round"),
            ReferenceEndpointStyle.Dot => L("实心圆点", "Filled dot"),
            ReferenceEndpointStyle.Ring => L("空心圆", "Hollow ring"),
            ReferenceEndpointStyle.Arrow => L("箭头", "Arrow"),
            ReferenceEndpointStyle.Bar => L("垂直短杠", "Perpendicular bar"),
            ReferenceEndpointStyle.Diamond => L("菱形", "Diamond"),
            _ => value.ToString()
        };
    }

    private void AddLabel(string text)
    {
        _parameterContainer!.Children.Add(new TextBlock
        {
            Text = text,
            Margin = new Thickness(0, 8, 0, 2),
            Foreground = (Brush)FindResource("SecondaryTextBrush")
        });
    }

    private void PopulateLayerKinds()
    {
        AddLayerTypeComboBox.ItemsSource = new[]
        {
            new LayerKindOption(OverlayLayerKind.Vignette, L("暗角", "Vignette")),
            new LayerKindOption(OverlayLayerKind.EdgeMask, L("边缘遮挡", "Edge mask")),
            new LayerKindOption(OverlayLayerKind.Anchor, L("视觉锚点", "Anchor")),
            new LayerKindOption(OverlayLayerKind.ReferenceLine, L("参考线", "Reference line")),
            new LayerKindOption(OverlayLayerKind.Image, "PNG")
        };
        AddLayerTypeComboBox.DisplayMemberPath = nameof(LayerKindOption.Name);
        AddLayerTypeComboBox.SelectedIndex = 0;
        AddLayerTypeComboBox.ToolTip = ((LayerKindOption)AddLayerTypeComboBox.SelectedItem).Name;
        AddLayerTypeComboBox.SelectionChanged += (_, _) =>
            AddLayerTypeComboBox.ToolTip = (AddLayerTypeComboBox.SelectedItem as LayerKindOption)?.Name;
    }

    private void PopulatePreviewBackgrounds()
    {
        var options = new[]
        {
            new BackgroundOption("Scene", L("中性场景", "Neutral scene")),
            new BackgroundOption("Black", L("纯黑", "Black")),
            new BackgroundOption("Gray", L("纯灰", "Gray")),
            new BackgroundOption("Checker", L("棋盘格", "Checkerboard")),
            new BackgroundOption("Image", L("本地截图", "Local screenshot"))
        };
        PreviewBackgroundComboBox.ItemsSource = options;
        PreviewBackgroundComboBox.DisplayMemberPath = nameof(BackgroundOption.Name);
        PreviewBackgroundComboBox.SelectedItem =
            options.FirstOrDefault(item => item.Mode == _settings.PreviewBackground) ?? options[0];
        PreviewBackgroundComboBox.ToolTip = (PreviewBackgroundComboBox.SelectedItem as BackgroundOption)?.Name;
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "DontBlink",
            Icon = Drawing.SystemIcons.Application,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => Dispatcher.Invoke(ShowPanel);
        RebuildTrayMenu();
    }

    private void RebuildTrayMenu()
    {
        if (_trayIcon is null)
        {
            return;
        }

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L("显示控制面板", "Show control panel"), null, (_, _) => Dispatcher.Invoke(ShowPanel));
        menu.Items.Add(L("开关覆盖层", "Toggle overlay"), null, (_, _) => Dispatcher.Invoke(ToggleOverlay));
        menu.Items.Add(L("退出", "Exit"), null, (_, _) => Dispatcher.Invoke(ExitApplication));
        _trayIcon.ContextMenuStrip?.Dispose();
        _trayIcon.ContextMenuStrip = menu;
    }

    private void ShowPanel()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        _saveTimer.Stop();
        SavePendingChanges(this, EventArgs.Empty);
        _globalHotKey?.Dispose();
        _overlayWindow?.Close();
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        Close();
        System.Windows.Application.Current?.Shutdown();
    }

    private void HandleClosing(object? sender, CancelEventArgs eventArgs)
    {
        if (!_exitRequested && IsLoaded)
        {
            eventArgs.Cancel = true;
            Hide();
        }
    }

    private void ApplyLanguage(string language)
    {
        _settings.Language = language == "en-US" ? "en-US" : "zh-CN";
        var dictionaries = System.Windows.Application.Current?.Resources.MergedDictionaries;
        if (dictionaries is not null)
        {
            var languageDictionaries = dictionaries
                .Where(item => item.Source?.OriginalString.Contains("/Strings.", StringComparison.OrdinalIgnoreCase) == true
                    || item.Source?.OriginalString.StartsWith("Localization/Strings.", StringComparison.OrdinalIgnoreCase) == true)
                .ToArray();
            foreach (var dictionary in languageDictionaries)
            {
                dictionaries.Remove(dictionary);
            }

            dictionaries.Add(new ResourceDictionary
            {
                Source = new Uri(
                    $"/DontBlink.App;component/Localization/Strings.{_settings.Language}.xaml",
                    UriKind.Relative)
            });
        }

        if (IsLoaded)
        {
            PopulateLayerKinds();
            PopulatePreviewBackgrounds();
            RefreshTargets();
            BuildParameterPanel();
            RebuildTrayMenu();
            UpdateStatus();
            ScheduleSave();
        }
    }

    private string ResourceText(string key) => TryFindResource(key)?.ToString() ?? key;

    private string L(string chinese, string english) => IsEnglish ? english : chinese;

    private void ProfileSelectionChanged(object sender, SelectionChangedEventArgs eventArgs)
    {
        ProfileComboBox.ToolTip = (ProfileComboBox.SelectedItem as OverlayProfile)?.Name;
        SelectProfile(ProfileComboBox.SelectedItem as OverlayProfile);
    }

    private void LayerSelectionChanged(object sender, SelectionChangedEventArgs eventArgs)
    {
        BuildParameterPanel();
        PreviewControl.SelectLayer((LayerListBox.SelectedItem as OverlayLayer)?.Id);
    }

    private void LayerVisibilityChanged(object sender, RoutedEventArgs eventArgs) => ApplyAndSave();

    private void LayerLockChanged(object sender, RoutedEventArgs eventArgs)
    {
        LayerListBox.Items.Refresh();
        ApplyAndSave();
    }

    private void TargetKindChanged(object sender, RoutedEventArgs eventArgs)
    {
        if (IsLoaded) RefreshTargets();
    }

    private void TargetSelectionChanged(object sender, SelectionChangedEventArgs eventArgs)
    {
        if (TargetComboBox.SelectedItem is TargetOption option)
        {
            TargetComboBox.ToolTip = option.DisplayName;
            _logger.Info($"已选择覆盖目标：{option.DisplayName}。");
        }

        UpdatePreviewTarget();
        TrackTarget(this, EventArgs.Empty);
    }

    private void PreviewBackgroundChanged(object sender, SelectionChangedEventArgs eventArgs)
    {
        if (PreviewBackgroundComboBox.SelectedItem is not BackgroundOption option)
        {
            return;
        }

        _settings.PreviewBackground = option.Mode;
        PreviewBackgroundComboBox.ToolTip = option.Name;
        PreviewControl.SetBackground(option.Mode, _settings.PreviewBackgroundImagePath);
        ScheduleSave();
    }

    private void ImportPreviewBackgroundClicked(object sender, RoutedEventArgs eventArgs)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Image (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var file = new FileInfo(dialog.FileName);
            if (file.Length > 20 * 1024 * 1024)
            {
                throw new InvalidDataException(L("预览图片不能超过 20 MB。", "Preview image cannot exceed 20 MB."));
            }

            using var stream = File.OpenRead(dialog.FileName);
            _ = System.Windows.Media.Imaging.BitmapFrame.Create(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            _settings.PreviewBackgroundImagePath = dialog.FileName;
            _settings.PreviewBackground = "Image";
            PopulatePreviewBackgrounds();
            PreviewControl.SetBackground("Image", dialog.FileName);
            ScheduleSave();
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LayerListMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        _layerDragStart = eventArgs.GetPosition(LayerListBox);
        _draggedLayer = FindLayerAt(eventArgs.OriginalSource as DependencyObject);
    }

    private void LayerListMouseMove(object sender, MouseEventArgs eventArgs)
    {
        if (_draggedLayer is null || eventArgs.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = eventArgs.GetPosition(LayerListBox);
        if (Math.Abs(current.X - _layerDragStart.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(current.Y - _layerDragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        DragDrop.DoDragDrop(LayerListBox, _draggedLayer, DragDropEffects.Move);
    }

    private void LayerListDrop(object sender, DragEventArgs eventArgs)
    {
        if (_profile is null
            || eventArgs.Data.GetData(typeof(OverlayLayer)) is not OverlayLayer source)
        {
            return;
        }

        var target = FindLayerAt(eventArgs.OriginalSource as DependencyObject);
        if (target is null || ReferenceEquals(source, target))
        {
            return;
        }

        var oldIndex = _profile.Layers.IndexOf(source);
        var newIndex = _profile.Layers.IndexOf(target);
        _profile.Layers.Move(oldIndex, newIndex);
        LayerListBox.SelectedItem = source;
        ApplyAndSave();
    }

    private OverlayLayer? FindLayerAt(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ListBoxItem item)
            {
                return item.DataContext as OverlayLayer;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private void RefreshTargetsClicked(object sender, RoutedEventArgs eventArgs) => RefreshTargets();

    private void ToggleOverlayClicked(object sender, RoutedEventArgs eventArgs) => ToggleOverlay();

    private void EditModeChanged(object sender, RoutedEventArgs eventArgs)
    {
        _overlayWindow?.SetInteractive(EditModeCheckBox.IsChecked == true);
        TrackTarget(this, EventArgs.Empty);
    }

    private void AddLayerClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is null || AddLayerTypeComboBox.SelectedItem is not LayerKindOption option)
        {
            return;
        }

        var layer = OverlayLayer.Create(option.Kind);
        if (option.Kind == OverlayLayerKind.Image)
        {
            var dialog = new OpenFileDialog { Filter = "PNG (*.png)|*.png", CheckFileExists = true };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            try
            {
                layer.ImagePath = _pngAssetService.Import(dialog.FileName, _profileStore.GetAssetDirectory(_profile.Id));
            }
            catch (Exception exception)
            {
                _logger.Error("PNG 导入失败。", exception);
                MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        _profile.Layers.Add(layer);
        LayerListBox.SelectedItem = layer;
    }

    private void DeleteLayerClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is not null && LayerListBox.SelectedItem is OverlayLayer layer)
        {
            _profile.Layers.Remove(layer);
        }
    }

    private void DuplicateLayerClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is not null && LayerListBox.SelectedItem is OverlayLayer layer)
        {
            var index = _profile.Layers.IndexOf(layer);
            var clone = layer.Clone();
            _profile.Layers.Insert(index + 1, clone);
            LayerListBox.SelectedItem = clone;
        }
    }

    private void SaveAsClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is null)
        {
            return;
        }

        var dialog = new TextPromptDialog(this, ResourceText("SaveAs"), ResourceText("Profile"), $"{_profile.Name} - 2");
        if (dialog.ShowDialog() == true)
        {
            var clone = _profile.DeepClone(dialog.Value);
            _profileStore.SaveProfile(clone);
            _profiles.Add(clone);
            ProfileComboBox.SelectedItem = clone;
        }
    }

    private void ImportClicked(object sender, RoutedEventArgs eventArgs)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "DontBlink Exchange (*.dontblink.json)|*.dontblink.json|JSON (*.json)|*.json",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var profile = _profileStore.ImportProfile(dialog.FileName);
            _profiles.Add(profile);
            ProfileComboBox.SelectedItem = profile;
        }
        catch (Exception exception)
        {
            _logger.Error("配置导入失败。", exception);
            MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExportClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "DontBlink Exchange (*.dontblink.json)|*.dontblink.json",
            FileName = $"{_profile.Name}.dontblink.json"
        };
        if (dialog.ShowDialog(this) == true)
        {
            _profileStore.ExportProfile(_profile, dialog.FileName);
        }
    }

    private void CopyShareCodeClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(_profileExchangeService.CreateShareCode(_profile));
            ShowStatus(ResourceText("ShareCodeCopied"), (Brush)FindResource("AccentBrush"));
        }
        catch (Exception exception)
        {
            _logger.Error("生成分享码失败。", exception);
            MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ImportShareCodeClicked(object sender, RoutedEventArgs eventArgs)
    {
        var dialog = new ShareCodeDialog(
            this,
            ResourceText("ImportShareCode"),
            ResourceText("PasteShareCode"));
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var profile = _profileExchangeService.ParseShareCode(dialog.Value);
            _profileStore.SaveProfile(profile);
            _profiles.Add(profile);
            ProfileComboBox.SelectedItem = profile;
        }
        catch (Exception exception)
        {
            _logger.Error("导入分享码失败。", exception);
            MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ResetClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_profile is null) return;
        UnsubscribeProfile(_profile);
        var defaults = OverlayProfile.CreateDefault();
        _profile.Layers = defaults.Layers;
        SubscribeProfile(_profile);
        LayerListBox.ItemsSource = _profile.Layers;
        LayerListBox.SelectedIndex = 0;
        ApplyAndSave();
    }

    private void HotKeyPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs eventArgs)
    {
        var key = eventArgs.Key == Key.System ? eventArgs.SystemKey : eventArgs.Key;
        if (key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            eventArgs.Handled = true;
            return;
        }

        var modifiers = (HotKeyModifiers)(int)Keyboard.Modifiers;
        if (modifiers == HotKeyModifiers.None)
        {
            ShowStatus(L("热键必须包含至少一个修饰键", "Hotkey needs at least one modifier"), Brushes.Orange);
            eventArgs.Handled = true;
            return;
        }

        _pendingHotKey = new HotKeyGesture
        {
            Modifiers = modifiers,
            VirtualKey = KeyInterop.VirtualKeyFromKey(key),
            KeyName = key.ToString()
        };
        HotKeyTextBox.Text = _pendingHotKey.ToString();
        eventArgs.Handled = true;
    }

    private void ApplyHotKeyClicked(object sender, RoutedEventArgs eventArgs)
    {
        if (_pendingHotKey is null)
        {
            return;
        }

        if (_pendingHotKey.ToString() == _settings.ToggleHotKey.ToString())
        {
            return;
        }

        var nextIdentifier = ++_hotKeyIdentifier;
        var replacement = GlobalHotKey.TryRegister(
            this,
            nextIdentifier,
            _pendingHotKey,
            ToggleOverlay,
            out var nativeError);
        if (replacement is null)
        {
            HotKeyTextBox.Text = _settings.ToggleHotKey.ToString();
            _hotKeyError =
                $"{L("新热键注册失败，已保留原热键", "New hotkey failed; previous hotkey kept")} ({nativeError})";
            ShowStatus(_hotKeyError, Brushes.Orange);
            return;
        }

        _globalHotKey?.Dispose();
        _globalHotKey = replacement;
        _settings.ToggleHotKey = _pendingHotKey.Clone();
        _pendingHotKey = null;
        _hotKeyError = null;
        ScheduleSave();
        UpdateStatus();
    }

    private void StartupChanged(object sender, RoutedEventArgs eventArgs)
    {
        if (_initializing) return;
        try
        {
            var enabled = StartupCheckBox.IsChecked == true;
            StartupRegistration.SetEnabled(enabled, Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule!.FileName);
            _settings.RunAtStartup = enabled;
            ScheduleSave();
        }
        catch (Exception exception)
        {
            _logger.Error("修改开机启动失败。", exception);
            MessageBox.Show(this, exception.Message, "DontBlink", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LanguageChanged(object sender, SelectionChangedEventArgs eventArgs)
    {
        if (LanguageComboBox.SelectedItem is ComboBoxItem item && item.Tag is string language)
        {
            ApplyLanguage(language);
        }
    }

    private void TitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ClickCount == 2)
        {
            ToggleWindowState();
            return;
        }

        if (eventArgs.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void MinimizeWindowClicked(object sender, RoutedEventArgs eventArgs) =>
        WindowState = WindowState.Minimized;

    private void MaximizeWindowClicked(object sender, RoutedEventArgs eventArgs) => ToggleWindowState();

    private void CloseWindowClicked(object sender, RoutedEventArgs eventArgs) => Close();

    private void ToggleWindowState()
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private sealed record LayerKindOption(OverlayLayerKind Kind, string Name);
    private sealed record TargetOption(object Value, string DisplayName);
    private sealed record EnumOption<T>(T Value, string Name) where T : struct, Enum;
    private sealed record BackgroundOption(string Mode, string Name);
}
