using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using VPVIP.Services;

namespace VPVIP.Views;

public partial class ShortcutsWindow : Window
{
    private sealed record ActionItem(string? ActionId, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly Dictionary<string, string> _workingShortcuts;
    private KeyboardMapLayout _layout;
    private readonly Dictionary<string, Border> _keyBorders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _calloutBorders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (Polyline Line, Polygon Arrow)> _leaders = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _mouseZoneBorders = new(StringComparer.OrdinalIgnoreCase);

    private string? _selectedActionId;
    private IReadOnlySet<string> _occupiedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private string? _selectedActionKeyToken;
    private (string ConflictingActionId, string TargetGesture)? _pendingOverride;
    private bool _suppressSelectionEvents;

    public Dictionary<string, string> UpdatedShortcuts { get; private set; } = new(StringComparer.Ordinal);

    public ShortcutsWindow() : this(null) { }

    public ShortcutsWindow(IReadOnlyDictionary<string, string>? shortcutOverrides)
    {
        InitializeComponent();
        _workingShortcuts = shortcutOverrides is not null
            ? new Dictionary<string, string>(shortcutOverrides, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);

        _layout = KeyboardMapBuilder.Build(_workingShortcuts);
        PopulateActionComboBox(preserveSelection: false);
        UpdateModifierToolbarState();
        RenderKeyboardMap();
    }

    private ModifierKeys ActiveModifiers
    {
        get
        {
            var mods = ModifierKeys.None;
            if (CtrlToggle.IsChecked == true) mods |= ModifierKeys.Control;
            if (AltToggle.IsChecked == true) mods |= ModifierKeys.Alt;
            if (ShiftToggle.IsChecked == true) mods |= ModifierKeys.Shift;
            return mods;
        }
    }

    private void PopulateActionComboBox(bool preserveSelection)
    {
        var currentId = preserveSelection ? _selectedActionId : null;
        _suppressSelectionEvents = true;

        var items = new List<ActionItem>
        {
            new(null, "View Only (Inspect Mode — select a function to edit)")
        };

        foreach (var def in ShortcutService.Catalog)
        {
            var gesture = ShortcutService.GetEffectiveGesture(def.Id, _workingShortcuts);
            var gestureDisplay = string.IsNullOrWhiteSpace(gesture) ? "Unassigned" : gesture;
            items.Add(new ActionItem(def.Id, $"[{def.Section}] {def.DisplayName}  —  {gestureDisplay}"));
        }

        ActionComboBox.ItemsSource = items;
        var idx = currentId is null ? 0 : items.FindIndex(i => i.ActionId == currentId);
        ActionComboBox.SelectedIndex = idx >= 0 ? idx : 0;
        _suppressSelectionEvents = false;
    }

    private void ActionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
            return;

        var selected = ActionComboBox.SelectedItem as ActionItem;
        _selectedActionId = selected?.ActionId;
        DismissConflictBanner();

        if (_selectedActionId is not null)
        {
            var gesture = ShortcutService.GetEffectiveGesture(_selectedActionId, _workingShortcuts);
            var (mods, _) = KeyboardMapBuilder.ParseGesture(gesture);
            var parsedMods = ShortcutConflictHelper.ParseModifiers(mods);
            CtrlToggle.IsChecked = parsedMods.HasFlag(ModifierKeys.Control);
            AltToggle.IsChecked = parsedMods.HasFlag(ModifierKeys.Alt);
            ShiftToggle.IsChecked = parsedMods.HasFlag(ModifierKeys.Shift);
        }

        UpdateModifierToolbarState();
        RefreshOccupancyState();
        ApplyAllKeycapStyles();
        UpdateDefaultInspectorText();
    }

    private void ModifierToggle_Click(object sender, RoutedEventArgs e)
    {
        DismissConflictBanner();
        RefreshOccupancyState();
        ApplyAllKeycapStyles();
        UpdateDefaultInspectorText();
    }

    private void ClearBinding_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActionId is null)
            return;

        _workingShortcuts[_selectedActionId] = string.Empty;
        DismissConflictBanner();
        RebuildMapAndRefresh("Cleared shortcut binding.");
    }

    private void DoneEditing_Click(object sender, RoutedEventArgs e)
    {
        ActionComboBox.SelectedIndex = 0;
    }

    private void UpdateModifierToolbarState()
    {
        var isEditing = _selectedActionId is not null;
        CtrlToggle.IsEnabled = isEditing;
        AltToggle.IsEnabled = isEditing;
        ShiftToggle.IsEnabled = isEditing;
        ClearBindingBtn.IsEnabled = isEditing;
        DoneEditingBtn.IsEnabled = isEditing;
    }

    private void RefreshOccupancyState()
    {
        if (_selectedActionId is null)
        {
            _occupiedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _selectedActionKeyToken = null;
            return;
        }

        _occupiedKeys = ShortcutConflictHelper.GetOccupiedKeys(_workingShortcuts, ActiveModifiers, _selectedActionId);

        var currentGesture = ShortcutService.GetEffectiveGesture(_selectedActionId, _workingShortcuts);
        var (mods, token) = KeyboardMapBuilder.ParseGesture(currentGesture);
        _selectedActionKeyToken = !string.IsNullOrEmpty(token) && ShortcutConflictHelper.ParseModifiers(mods) == ActiveModifiers
            ? token
            : null;
    }

    private void RebuildMapAndRefresh(string? inspectorMessage = null)
    {
        _layout = KeyboardMapBuilder.Build(_workingShortcuts);
        PopulateActionComboBox(preserveSelection: true);
        RefreshOccupancyState();
        RenderKeyboardMap();
        UpdateDefaultInspectorText(inspectorMessage);
    }

    private void UpdateDefaultInspectorText(string? overrideMessage = null)
    {
        if (!string.IsNullOrWhiteSpace(overrideMessage))
        {
            InspectorText.Text = overrideMessage;
            return;
        }

        if (_selectedActionId is null)
        {
            InspectorText.Text = "Hover any highlighted key, mouse zone, or callout card to view all assigned actions.";
            return;
        }

        var def = ShortcutService.Catalog.FirstOrDefault(c => c.Id == _selectedActionId);
        var current = ShortcutService.GetEffectiveGesture(_selectedActionId, _workingShortcuts);
        var display = string.IsNullOrWhiteSpace(current) ? "Unassigned" : current;
        InspectorText.Text = $"Editing '{def?.DisplayName}' (current: {display}). Click any free key on the map or press a key combination. Red keys are occupied.";
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_selectedActionId is null || ActionComboBox.IsDropDownOpen)
            return;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            if (ConflictBanner.Visibility == Visibility.Visible)
                DismissConflictBanner();
            else
                ActionComboBox.SelectedIndex = 0;

            e.Handled = true;
            return;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.System or Key.None)
        {
            return;
        }

        var mods = Keyboard.Modifiers;
        var formatted = ShortcutService.FormatGesture(key, mods);
        if (string.IsNullOrEmpty(formatted))
            return;

        var (_, keyToken) = KeyboardMapBuilder.ParseGesture(formatted);
        if (string.IsNullOrEmpty(keyToken))
            return;

        CtrlToggle.IsChecked = mods.HasFlag(ModifierKeys.Control);
        AltToggle.IsChecked = mods.HasFlag(ModifierKeys.Alt);
        ShiftToggle.IsChecked = mods.HasFlag(ModifierKeys.Shift);
        RefreshOccupancyState();
        ApplyAllKeycapStyles();

        TryAssignKey(keyToken, mods);
        e.Handled = true;
    }

    private void OnKeycapClicked(KeycapSpec key)
    {
        if (_selectedActionId is null)
            return;

        if (ShortcutConflictHelper.IsModifierKey(key.KeyToken))
        {
            if (key.KeyToken is "Ctrl" or "LeftCtrl" or "RightCtrl")
                CtrlToggle.IsChecked = CtrlToggle.IsChecked != true;
            else if (key.KeyToken is "Alt" or "LeftAlt" or "RightAlt")
                AltToggle.IsChecked = AltToggle.IsChecked != true;
            else if (key.KeyToken is "Shift" or "LeftShift" or "RightShift")
                ShiftToggle.IsChecked = ShiftToggle.IsChecked != true;

            DismissConflictBanner();
            RefreshOccupancyState();
            ApplyAllKeycapStyles();
            UpdateDefaultInspectorText();
            return;
        }

        TryAssignKey(key.KeyToken, ActiveModifiers);
    }

    private void TryAssignKey(string keyToken, ModifierKeys mods)
    {
        if (_selectedActionId is null)
            return;

        var gesture = ShortcutConflictHelper.FormatGesture(mods, keyToken);
        var conflict = ShortcutConflictHelper.FindConflict(_workingShortcuts, gesture, _selectedActionId);

        if (conflict is null)
        {
            _workingShortcuts[_selectedActionId] = gesture;
            DismissConflictBanner();
            RebuildMapAndRefresh($"Assigned {gesture} to '{ShortcutService.Catalog.FirstOrDefault(c => c.Id == _selectedActionId)?.DisplayName}'.");
            return;
        }

        ShowConflictBanner(conflict, gesture, mods);
    }

    private void ShowConflictBanner(ShortcutConflict conflict, string targetGesture, ModifierKeys mods)
    {
        if (conflict.IsLocked)
        {
            ConflictMessageText.Text = $"{targetGesture} is a locked system key ({conflict.DisplayName}) and cannot be reassigned.";
            OverrideBtn.Visibility = Visibility.Collapsed;
            _pendingOverride = null;
        }
        else
        {
            ConflictMessageText.Text = $"{targetGesture} is already assigned to '{conflict.DisplayName}'. Pick a suggested free key or override it:";
            OverrideBtn.Visibility = Visibility.Visible;
            _pendingOverride = (conflict.ActionId, targetGesture);
        }

        SuggestionsPanel.Children.Clear();
        var suggestions = ShortcutConflictHelper.SuggestFreeKeys(_workingShortcuts, mods, maxCount: 6, _selectedActionId);
        foreach (var freeKey in suggestions)
        {
            var suggestedGesture = ShortcutConflictHelper.FormatGesture(mods, freeKey);
            var chip = new Button
            {
                Content = $"Use {suggestedGesture}",
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 4),
                FontSize = 11.5,
                Cursor = System.Windows.Input.Cursors.Hand
            };
            chip.SetResourceReference(StyleProperty, "TransportButtonStyle");
            chip.Click += (_, _) => TryAssignKey(freeKey, mods);
            SuggestionsPanel.Children.Add(chip);
        }

        ConflictBanner.Visibility = Visibility.Visible;
    }

    private void DismissConflictBanner()
    {
        ConflictBanner.Visibility = Visibility.Collapsed;
        SuggestionsPanel.Children.Clear();
        _pendingOverride = null;
    }

    private void Override_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedActionId is null || _pendingOverride is null)
            return;

        var (conflictingActionId, targetGesture) = _pendingOverride.Value;
        _workingShortcuts[conflictingActionId] = string.Empty;
        _workingShortcuts[_selectedActionId] = targetGesture;
        DismissConflictBanner();
        RebuildMapAndRefresh($"Overrode previous binding and assigned {targetGesture}.");
    }

    private void DismissConflict_Click(object sender, RoutedEventArgs e) => DismissConflictBanner();

    private void RenderKeyboardMap()
    {
        MapCanvas.Children.Clear();
        _keyBorders.Clear();
        _calloutBorders.Clear();
        _leaders.Clear();
        _mouseZoneBorders.Clear();

        MapCanvas.Width = _layout.CanvasWidth;
        MapCanvas.Height = _layout.CanvasHeight;

        // Keyboard Chassis
        var chassis = new Border
        {
            Width = _layout.ChassisWidth,
            Height = _layout.ChassisHeight,
            BorderThickness = new Thickness(1)
        };
        chassis.SetResourceReference(Border.BackgroundProperty, "BgPrimary");
        chassis.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        chassis.SetResourceReference(Border.CornerRadiusProperty, "PanelCornerRadius");
        Canvas.SetLeft(chassis, _layout.ChassisX);
        Canvas.SetTop(chassis, _layout.ChassisY);
        MapCanvas.Children.Add(chassis);

        // Render Leader Lines + Arrowheads first (behind callout cards)
        foreach (var callout in _layout.Callouts)
            AddLeader(callout);

        foreach (var mouseCallout in _layout.Mouse.Callouts)
            AddMouseLeader(mouseCallout);

        // Render Keycaps
        foreach (var key in _layout.Keycaps)
            AddKeycap(key);

        // Render Mouse Diagram
        RenderMouseDiagram(_layout.Mouse);

        // Render Callout Cards
        foreach (var callout in _layout.Callouts)
            AddCalloutCard(callout);

        foreach (var mouseCallout in _layout.Mouse.Callouts)
            AddMouseCalloutCard(mouseCallout);
    }

    private void AddKeycap(KeycapSpec key)
    {
        var isEditing = _selectedActionId is not null;
        var border = new Border
        {
            Width = key.Width,
            Height = key.Height,
            BorderThickness = new Thickness(key.HasBindings ? 1.5 : 1),
            Cursor = (isEditing || key.HasBindings) ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow
        };

        ApplyKeycapModeStyle(border, key);
        border.SetResourceReference(Border.CornerRadiusProperty, "KeycapCornerRadius");

        var contentGrid = new Grid { Margin = new Thickness(4, 3, 4, 3) };
        var legendText = new TextBlock
        {
            Text = key.Legend,
            FontSize = key.Kind == KeyVisualKind.Arrow ? 14 : (key.Legend.Length > 3 ? 10 : 11.5),
            FontWeight = key.HasBindings ? FontWeights.Bold : FontWeights.Normal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        legendText.SetResourceReference(TextBlock.ForegroundProperty, key.HasBindings ? "TextPrimary" : "TextMuted");
        contentGrid.Children.Add(legendText);

        if (key.HasBindings)
        {
            var dot = new Ellipse
            {
                Width = 5,
                Height = 5,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 1, 1, 0)
            };
            dot.SetResourceReference(Shape.FillProperty, key.HasDirectBinding ? "AccentBrush" : "KeycapComboBorderBrush");
            contentGrid.Children.Add(dot);
        }

        border.MouseEnter += (_, _) => HighlightKey(key.KeyToken);
        border.MouseLeave += (_, _) => ClearHighlight();
        border.MouseLeftButtonDown += (_, e) =>
        {
            if (_selectedActionId is not null)
            {
                OnKeycapClicked(key);
                e.Handled = true;
            }
        };

        border.Child = contentGrid;
        Canvas.SetLeft(border, key.X);
        Canvas.SetTop(border, key.Y);
        MapCanvas.Children.Add(border);
        _keyBorders[key.KeyToken] = border;
    }

    private void ApplyAllKeycapStyles()
    {
        var isEditing = _selectedActionId is not null;
        foreach (var key in _layout.Keycaps)
        {
            if (!_keyBorders.TryGetValue(key.KeyToken, out var border))
                continue;

            border.Cursor = (isEditing || key.HasBindings) ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow;
            ApplyKeycapModeStyle(border, key);
            border.Opacity = 1.0;
        }
    }

    private void ApplyKeycapModeStyle(Border border, KeycapSpec key)
    {
        if (_selectedActionId is not null)
        {
            if (!string.IsNullOrEmpty(_selectedActionKeyToken) &&
                key.KeyToken.Equals(_selectedActionKeyToken, StringComparison.OrdinalIgnoreCase))
            {
                border.SetResourceReference(Border.BackgroundProperty, "KeycapActiveBgBrush");
                border.SetResourceReference(Border.BorderBrushProperty, "KeycapSelectedBorderBrush");
                border.BorderThickness = new Thickness(2.2);
                return;
            }

            if (_occupiedKeys.Contains(key.KeyToken))
            {
                border.SetResourceReference(Border.BackgroundProperty, "KeycapOccupiedBgBrush");
                border.SetResourceReference(Border.BorderBrushProperty, "KeycapOccupiedBorderBrush");
                border.BorderThickness = new Thickness(1.5);
                return;
            }

            if (ShortcutConflictHelper.IsModifierKey(key.KeyToken) && IsModifierKeyActive(key.KeyToken))
            {
                border.SetResourceReference(Border.BackgroundProperty, "KeycapActiveBgBrush");
                border.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
                border.BorderThickness = new Thickness(1.8);
                return;
            }

            border.SetResourceReference(Border.BackgroundProperty,
                key.Kind == KeyVisualKind.Modifier ? "KeycapModifierBgBrush" : "KeycapBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "KeycapBorderBrush");
            border.BorderThickness = new Thickness(1);
            return;
        }

        ApplyDefaultKeyStyle(border, key);
        border.BorderThickness = new Thickness(key.HasBindings ? 1.5 : 1);
    }

    private bool IsModifierKeyActive(string keyToken) => keyToken switch
    {
        "Ctrl" or "LeftCtrl" or "RightCtrl" => CtrlToggle.IsChecked == true,
        "Alt" or "LeftAlt" or "RightAlt" => AltToggle.IsChecked == true,
        "Shift" or "LeftShift" or "RightShift" => ShiftToggle.IsChecked == true,
        _ => false
    };

    private void AddLeader(CalloutSpec callout)
    {
        var points = new PointCollection { new Point(callout.AnchorX, callout.AnchorY) };

        if (callout.Side is CalloutSide.Top or CalloutSide.Bottom)
        {
            var midY = (callout.AnchorY + callout.TargetY) / 2.0;
            points.Add(new Point(callout.AnchorX, midY));
            points.Add(new Point(callout.TargetX, midY));
        }
        else
        {
            var midX = (callout.AnchorX + callout.TargetX) / 2.0;
            points.Add(new Point(midX, callout.AnchorY));
            points.Add(new Point(midX, callout.TargetY));
        }

        points.Add(new Point(callout.TargetX, callout.TargetY));

        var isDirect = callout.Bindings.Any(b => !b.HasModifiers);
        var brushKey = isDirect ? "CalloutLeaderBrush" : "CalloutComboLeaderBrush";

        var line = new Polyline
        {
            Points = points,
            StrokeThickness = 1.5,
            Opacity = 0.85,
            IsHitTestVisible = false
        };
        line.SetResourceReference(Shape.StrokeProperty, brushKey);

        var arrow = CreateArrowhead(callout.Side, callout.TargetX, callout.TargetY);
        arrow.SetResourceReference(Shape.FillProperty, brushKey);

        MapCanvas.Children.Add(line);
        MapCanvas.Children.Add(arrow);
        _leaders[callout.KeyToken] = (line, arrow);
    }

    private static Polygon CreateArrowhead(CalloutSide side, double tx, double ty)
    {
        const double size = 5;
        var pts = side switch
        {
            CalloutSide.Top => new PointCollection { new(tx, ty), new(tx - size, ty - size - 1), new(tx + size, ty - size - 1) },
            CalloutSide.Bottom => new PointCollection { new(tx, ty), new(tx - size, ty + size + 1), new(tx + size, ty + size + 1) },
            CalloutSide.Right => new PointCollection { new(tx, ty), new(tx + size + 1, ty - size), new(tx + size + 1, ty + size) },
            _ => new PointCollection { new(tx, ty), new(tx - size - 1, ty - size), new(tx - size - 1, ty + size) }
        };

        return new Polygon { Points = pts, IsHitTestVisible = false };
    }

    private void AddCalloutCard(CalloutSpec callout)
    {
        var isDirect = callout.Bindings.Any(b => !b.HasModifiers);
        var card = new Border
        {
            Width = callout.CardWidth,
            MinHeight = callout.CardHeight,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 4, 7, 4),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        card.SetResourceReference(Border.BackgroundProperty, "CalloutBadgeBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, isDirect ? "KeycapActiveBorderBrush" : "KeycapComboBorderBrush");
        card.SetResourceReference(Border.CornerRadiusProperty, "CalloutCornerRadius");

        var stack = new StackPanel();
        foreach (var binding in callout.Bindings.Take(3))
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };

            var gestureBadge = new TextBlock
            {
                Text = binding.Gesture,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            gestureBadge.SetResourceReference(TextBlock.ForegroundProperty, binding.HasModifiers ? "KeycapComboBorderBrush" : "AccentBrush");
            DockPanel.SetDock(gestureBadge, Dock.Left);

            var label = new TextBlock
            {
                Text = ShortenActionName(binding.DisplayName),
                FontSize = 10.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

            row.Children.Add(gestureBadge);
            row.Children.Add(label);
            stack.Children.Add(row);
        }

        card.Child = stack;
        card.MouseEnter += (_, _) => HighlightKey(callout.KeyToken);
        card.MouseLeave += (_, _) => ClearHighlight();

        Canvas.SetLeft(card, callout.CardX);
        Canvas.SetTop(card, callout.CardY);
        MapCanvas.Children.Add(card);
        _calloutBorders[callout.KeyToken] = card;
    }

    private void RenderMouseDiagram(MouseMapLayout mouse)
    {
        var body = new Border
        {
            Width = mouse.BodyWidth,
            Height = mouse.BodyHeight,
            CornerRadius = new CornerRadius(46, 46, 52, 52),
            BorderThickness = new Thickness(1.5)
        };
        body.SetResourceReference(Border.BackgroundProperty, "BgPrimary");
        body.SetResourceReference(Border.BorderBrushProperty, "BorderSubtle");
        Canvas.SetLeft(body, mouse.BodyX);
        Canvas.SetTop(body, mouse.BodyY);
        MapCanvas.Children.Add(body);

        var seam = new Border
        {
            Width = 1,
            Height = 68,
            IsHitTestVisible = false
        };
        seam.SetResourceReference(Border.BackgroundProperty, "BorderSubtle");
        Canvas.SetLeft(seam, mouse.BodyX + mouse.BodyWidth / 2.0);
        Canvas.SetTop(seam, mouse.BodyY + 6);
        MapCanvas.Children.Add(seam);

        foreach (var zone in mouse.Zones)
        {
            var isWheel = zone.ZoneId == "Mouse.Wheel";
            var isPalm = zone.ZoneId == "Mouse.DragDrop";

            var zoneBorder = new Border
            {
                Width = zone.Width,
                Height = zone.Height,
                BorderThickness = new Thickness(1.2),
                Cursor = System.Windows.Input.Cursors.Hand,
                CornerRadius = isWheel
                    ? new CornerRadius(7)
                    : isPalm
                        ? new CornerRadius(8, 8, 42, 42)
                        : zone.ZoneId == "Mouse.Left"
                            ? new CornerRadius(38, 4, 4, 4)
                            : new CornerRadius(4, 38, 4, 4)
            };
            zoneBorder.SetResourceReference(Border.BackgroundProperty, isWheel ? "KeycapComboBgBrush" : "KeycapActiveBgBrush");
            zoneBorder.SetResourceReference(Border.BorderBrushProperty, isWheel ? "KeycapComboBorderBrush" : "KeycapActiveBorderBrush");

            var label = new TextBlock
            {
                Text = zone.Label,
                FontSize = isWheel ? 11 : 10.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            zoneBorder.Child = label;

            zoneBorder.MouseEnter += (_, _) => HighlightMouseZone(zone.ZoneId);
            zoneBorder.MouseLeave += (_, _) => ClearHighlight();

            Canvas.SetLeft(zoneBorder, zone.X);
            Canvas.SetTop(zoneBorder, zone.Y);
            MapCanvas.Children.Add(zoneBorder);
            _mouseZoneBorders[zone.ZoneId] = zoneBorder;
        }
    }

    private void AddMouseLeader(MouseCalloutSpec callout)
    {
        var midY = (callout.AnchorY + callout.TargetY) / 2.0;
        var points = new PointCollection
        {
            new Point(callout.AnchorX, callout.AnchorY),
            new Point(callout.AnchorX, midY),
            new Point(callout.TargetX, midY),
            new Point(callout.TargetX, callout.TargetY)
        };

        var isWheel = callout.ZoneId == "Mouse.Wheel";
        var brushKey = isWheel ? "CalloutComboLeaderBrush" : "CalloutLeaderBrush";

        var line = new Polyline
        {
            Points = points,
            StrokeThickness = 1.5,
            Opacity = 0.85,
            IsHitTestVisible = false
        };
        line.SetResourceReference(Shape.StrokeProperty, brushKey);

        var arrow = CreateArrowhead(callout.Side, callout.TargetX, callout.TargetY);
        arrow.SetResourceReference(Shape.FillProperty, brushKey);

        MapCanvas.Children.Add(line);
        MapCanvas.Children.Add(arrow);
        _leaders[callout.ZoneId] = (line, arrow);
    }

    private void AddMouseCalloutCard(MouseCalloutSpec callout)
    {
        var isWheel = callout.ZoneId == "Mouse.Wheel";
        var card = new Border
        {
            Width = callout.CardWidth,
            MinHeight = callout.CardHeight,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        card.SetResourceReference(Border.BackgroundProperty, "CalloutBadgeBgBrush");
        card.SetResourceReference(Border.BorderBrushProperty, isWheel ? "KeycapComboBorderBrush" : "KeycapActiveBorderBrush");
        card.SetResourceReference(Border.CornerRadiusProperty, "CalloutCornerRadius");

        var stack = new StackPanel();
        var gestureText = new TextBlock
        {
            Text = callout.GestureLabel,
            FontSize = 10,
            FontWeight = FontWeights.Bold
        };
        gestureText.SetResourceReference(TextBlock.ForegroundProperty, isWheel ? "KeycapComboBorderBrush" : "AccentBrush");

        var actionText = new TextBlock
        {
            Text = callout.ActionLabel,
            FontSize = 10.5,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        actionText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");

        stack.Children.Add(gestureText);
        stack.Children.Add(actionText);
        card.Child = stack;

        card.MouseEnter += (_, _) => HighlightMouseZone(callout.ZoneId);
        card.MouseLeave += (_, _) => ClearHighlight();

        Canvas.SetLeft(card, callout.CardX);
        Canvas.SetTop(card, callout.CardY);
        MapCanvas.Children.Add(card);
        _calloutBorders[callout.ZoneId] = card;
    }

    private void HighlightMouseZone(string zoneId)
    {
        var zone = _layout.Mouse.Zones.FirstOrDefault(z => z.ZoneId.Equals(zoneId, StringComparison.OrdinalIgnoreCase));
        if (zone is null)
            return;

        foreach (var (id, border) in _mouseZoneBorders)
        {
            bool match = id.Equals(zoneId, StringComparison.OrdinalIgnoreCase);
            border.Opacity = match ? 1.0 : 0.45;
            border.BorderThickness = new Thickness(match ? 2.0 : 1.2);
            if (match)
                border.SetResourceReference(Border.BorderBrushProperty, "AccentHoverBrush");
        }

        foreach (var (token, card) in _calloutBorders)
        {
            bool match = token.Equals(zoneId, StringComparison.OrdinalIgnoreCase);
            card.Opacity = match ? 1.0 : 0.4;
            card.BorderThickness = new Thickness(match ? 1.8 : 1);
        }

        foreach (var (token, (line, arrow)) in _leaders)
        {
            bool match = token.Equals(zoneId, StringComparison.OrdinalIgnoreCase);
            line.Opacity = match ? 1.0 : 0.25;
            line.StrokeThickness = match ? 2.4 : 1.5;
            arrow.Opacity = match ? 1.0 : 0.25;
        }

        InspectorText.Text = zone.Description;
    }

    private void HighlightKey(string keyToken)
    {
        var spec = _layout.Keycaps.FirstOrDefault(k => k.KeyToken.Equals(keyToken, StringComparison.OrdinalIgnoreCase));
        if (spec is null)
            return;

        if (_selectedActionId is not null)
        {
            var candidateGesture = ShortcutConflictHelper.FormatGesture(ActiveModifiers, spec.KeyToken);
            var conflict = ShortcutConflictHelper.FindConflict(_workingShortcuts, candidateGesture, _selectedActionId);
            if (ShortcutConflictHelper.IsModifierKey(spec.KeyToken))
                InspectorText.Text = $"Click to toggle {spec.Legend} modifier.";
            else if (conflict is not null)
                InspectorText.Text = $"{candidateGesture} — Occupied by '{conflict.DisplayName}'. Click to see suggestions or override.";
            else
                InspectorText.Text = $"{candidateGesture} — Free! Click to assign to selected function.";
            return;
        }

        var requiredMods = spec.Bindings
            .SelectMany(b => b.Modifiers)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var key in _layout.Keycaps)
        {
            if (!_keyBorders.TryGetValue(key.KeyToken, out var border))
                continue;

            bool isTarget = key.KeyToken.Equals(keyToken, StringComparison.OrdinalIgnoreCase);
            bool isRequiredMod = requiredMods.Contains(key.KeyToken) ||
                                 (key.KeyToken == "RightCtrl" && requiredMods.Contains("Ctrl")) ||
                                 (key.KeyToken == "RightShift" && requiredMods.Contains("Shift")) ||
                                 (key.KeyToken == "RightAlt" && requiredMods.Contains("Alt"));

            if (isTarget || isRequiredMod)
            {
                border.SetResourceReference(Border.BackgroundProperty, isTarget ? "KeycapActiveBgBrush" : "KeycapComboBgBrush");
                border.SetResourceReference(Border.BorderBrushProperty, "AccentHoverBrush");
                border.BorderThickness = new Thickness(2);
                border.Opacity = 1.0;
            }
            else
            {
                border.Opacity = key.HasBindings ? 0.55 : 0.45;
            }
        }

        foreach (var (token, card) in _calloutBorders)
        {
            bool match = token.Equals(keyToken, StringComparison.OrdinalIgnoreCase);
            card.Opacity = match ? 1.0 : 0.4;
            card.BorderThickness = new Thickness(match ? 1.8 : 1);
        }

        foreach (var (token, (line, arrow)) in _leaders)
        {
            bool match = token.Equals(keyToken, StringComparison.OrdinalIgnoreCase);
            line.Opacity = match ? 1.0 : 0.25;
            line.StrokeThickness = match ? 2.4 : 1.5;
            arrow.Opacity = match ? 1.0 : 0.25;
        }

        InspectorText.Text = string.Join("   •   ",
            spec.Bindings.Select(b => $"{b.Gesture} — {b.DisplayName} ({b.Section})"));
    }

    private void ClearHighlight()
    {
        ApplyAllKeycapStyles();

        foreach (var callout in _layout.Callouts)
        {
            if (_calloutBorders.TryGetValue(callout.KeyToken, out var card))
            {
                card.Opacity = 1.0;
                card.BorderThickness = new Thickness(1);
            }
            if (_leaders.TryGetValue(callout.KeyToken, out var leader))
            {
                leader.Line.Opacity = 0.85;
                leader.Line.StrokeThickness = 1.5;
                leader.Arrow.Opacity = 1.0;
            }
        }

        foreach (var mouseCallout in _layout.Mouse.Callouts)
        {
            if (_calloutBorders.TryGetValue(mouseCallout.ZoneId, out var card))
            {
                card.Opacity = 1.0;
                card.BorderThickness = new Thickness(1);
            }
            if (_leaders.TryGetValue(mouseCallout.ZoneId, out var leader))
            {
                leader.Line.Opacity = 0.85;
                leader.Line.StrokeThickness = 1.5;
                leader.Arrow.Opacity = 1.0;
            }
        }

        foreach (var (id, border) in _mouseZoneBorders)
        {
            var isWheel = id == "Mouse.Wheel";
            border.Opacity = 1.0;
            border.BorderThickness = new Thickness(1.2);
            border.SetResourceReference(Border.BorderBrushProperty, isWheel ? "KeycapComboBorderBrush" : "KeycapActiveBorderBrush");
        }

        UpdateDefaultInspectorText();
    }

    private static void ApplyDefaultKeyStyle(Border border, KeycapSpec key)
    {
        if (key.HasDirectBinding)
        {
            border.SetResourceReference(Border.BackgroundProperty, "KeycapActiveBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "KeycapActiveBorderBrush");
        }
        else if (key.HasComboBinding)
        {
            border.SetResourceReference(Border.BackgroundProperty, "KeycapComboBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "KeycapComboBorderBrush");
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty,
                key.Kind == KeyVisualKind.Modifier ? "KeycapModifierBgBrush" : "KeycapBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "KeycapBorderBrush");
        }
    }

    private static string ShortenActionName(string name) => name switch
    {
        "Minimal Mode (Hide Menu)" => "Minimal Mode",
        "Search & Download Subtitles..." => "Search Subtitles",
        "Load Subtitle File..." => "Load Subtitle",
        "Copy Current Timestamp" => "Copy Timestamp",
        "Previous File in Folder" => "Prev File",
        "Next File in Folder" => "Next File",
        "Rewind (Seek Back)" => "Rewind",
        "Forward (Seek Ahead)" => "Forward",
        "Toggle Fullscreen" => "Fullscreen",
        "Exit Fullscreen / Close" => "Exit Fullscreen",
        "Show / Hide Playlist" => "Toggle Playlist",
        "Resume Last Position" => "Resume Position",
        _ => name.TrimEnd('.')
    };

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        _workingShortcuts.Clear();
        DismissConflictBanner();
        RebuildMapAndRefresh("Reset all shortcuts to defaults. Click Save to apply.");
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export Personal Shortcuts",
            Filter = "VPVIP Shortcuts Profile (*.json)|*.json|All Files (*.*)|*.*",
            DefaultExt = ".json",
            FileName = "vpvip-shortcuts.json"
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var json = ShortcutProfileService.ExportToJson(_workingShortcuts);
            File.WriteAllText(dlg.FileName, json);
            InspectorText.Text = $"Exported shortcuts to {System.IO.Path.GetFileName(dlg.FileName)}.";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Could not export shortcuts:\n{ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import Personal Shortcuts",
            Filter = "VPVIP Shortcuts Profile (*.json)|*.json|All Files (*.*)|*.*",
            DefaultExt = ".json"
        };

        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            var json = File.ReadAllText(dlg.FileName);
            var result = ShortcutProfileService.ImportAndMerge(json, _workingShortcuts);
            if (!result.Success)
            {
                System.Windows.MessageBox.Show(this, result.ErrorMessage ?? "Invalid shortcut profile.", "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DismissConflictBanner();
            var summary = $"Imported {result.AppliedCount} shortcut(s) from {System.IO.Path.GetFileName(dlg.FileName)}.";
            if (result.Warnings.Count > 0)
            {
                summary += $" ({result.Warnings.Count} skipped)";
                System.Windows.MessageBox.Show(
                    this,
                    $"{summary}\n\nSkipped entries:\n• " + string.Join("\n• ", result.Warnings.Take(10)),
                    "Import Completed with Warnings",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            RebuildMapAndRefresh(summary);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"Could not import shortcuts:\n{ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        UpdatedShortcuts = new Dictionary<string, string>(_workingShortcuts, StringComparer.Ordinal);
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
