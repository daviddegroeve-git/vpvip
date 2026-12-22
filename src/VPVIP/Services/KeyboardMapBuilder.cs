namespace VPVIP.Services;

public enum KeyVisualKind
{
    Regular,
    Modifier,
    Arrow,
    Space
}

public sealed record ShortcutBindingInfo(
    string ActionId,
    string Section,
    string DisplayName,
    string Gesture,
    string PrimaryKeyToken,
    IReadOnlyList<string> Modifiers,
    bool IsCommon,
    bool IsBuiltIn = false)
{
    public bool HasModifiers => Modifiers.Count > 0;
}

public sealed record KeycapSpec(
    string KeyToken,
    string Legend,
    double X,
    double Y,
    double Width,
    double Height,
    KeyVisualKind Kind,
    IReadOnlyList<ShortcutBindingInfo> Bindings)
{
    public bool HasBindings => Bindings.Count > 0;
    public bool HasDirectBinding => Bindings.Any(b => !b.HasModifiers);
    public bool HasComboBinding => Bindings.Any(b => b.HasModifiers);
    public double CenterX => X + Width / 2.0;
    public double CenterY => Y + Height / 2.0;
}

public enum CalloutSide
{
    Top,
    Bottom,
    Left,
    Right
}

public sealed record CalloutSpec(
    string KeyToken,
    CalloutSide Side,
    double CardX,
    double CardY,
    double CardWidth,
    double CardHeight,
    double AnchorX,
    double AnchorY,
    double TargetX,
    double TargetY,
    IReadOnlyList<ShortcutBindingInfo> Bindings);

public sealed record MouseZoneSpec(
    string ZoneId,
    string Label,
    double X,
    double Y,
    double Width,
    double Height,
    string Description);

public sealed record MouseCalloutSpec(
    string ZoneId,
    string GestureLabel,
    string ActionLabel,
    CalloutSide Side,
    double CardX,
    double CardY,
    double CardWidth,
    double CardHeight,
    double AnchorX,
    double AnchorY,
    double TargetX,
    double TargetY);

public sealed record MouseMapLayout(
    double BodyX,
    double BodyY,
    double BodyWidth,
    double BodyHeight,
    IReadOnlyList<MouseZoneSpec> Zones,
    IReadOnlyList<MouseCalloutSpec> Callouts);

public sealed record KeyboardMapLayout(
    double CanvasWidth,
    double CanvasHeight,
    double ChassisX,
    double ChassisY,
    double ChassisWidth,
    double ChassisHeight,
    IReadOnlyList<KeycapSpec> Keycaps,
    IReadOnlyList<CalloutSpec> Callouts,
    IReadOnlyList<ShortcutBindingInfo> AllBindings,
    MouseMapLayout Mouse);

public static class KeyboardMapBuilder
{
    public const double CanvasWidth = 1420;
    public const double CanvasHeight = 560;

    private const double KeyUnit = 42;
    private const double KeyGap = 4;
    private const double KeyStep = KeyUnit + KeyGap; // 46
    private const double KeyboardX = 148;
    private const double KeyboardY = 118;
    private const double FuncRowGap = 12;

    public static KeyboardMapLayout Build(IReadOnlyDictionary<string, string>? overrides)
    {
        var allBindings = CollectBindings(overrides);
        var byKey = allBindings
            .GroupBy(b => b.PrimaryKeyToken, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<ShortcutBindingInfo>)g.ToList(), StringComparer.OrdinalIgnoreCase);

        var keycaps = BuildKeycaps(byKey);
        var callouts = BuildCallouts(keycaps);
        var mouse = BuildMouseLayout();

        return new KeyboardMapLayout(
            CanvasWidth,
            CanvasHeight,
            KeyboardX - 14,
            KeyboardY - 14,
            842 + 28,
            286 + 28,
            keycaps,
            callouts,
            allBindings,
            mouse);
    }

    public static IReadOnlyList<ShortcutBindingInfo> CollectBindings(IReadOnlyDictionary<string, string>? overrides)
    {
        var result = new List<ShortcutBindingInfo>
        {
            new("BuiltIn.ExitFullscreen", "View", "Exit Fullscreen / Close", "Esc", "Escape", [], true, IsBuiltIn: true)
        };

        foreach (var def in ShortcutService.Catalog)
        {
            var gesture = ShortcutService.GetEffectiveGesture(def.Id, overrides);
            if (string.IsNullOrWhiteSpace(gesture))
                continue;

            var (mods, keyToken) = ParseGesture(gesture);
            if (string.IsNullOrEmpty(keyToken))
                continue;

            result.Add(new ShortcutBindingInfo(
                def.Id,
                def.Section,
                def.DisplayName,
                gesture,
                keyToken,
                mods,
                def.IsCommon));
        }

        return result;
    }

    public static (IReadOnlyList<string> Modifiers, string KeyToken) ParseGesture(string gesture)
    {
        var trimmed = gesture.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return ([], string.Empty);

        // Handle literal "+" key when gesture is "+" or ends with "++" (e.g. "Ctrl++")
        if (trimmed == "+")
            return ([], "=");

        string[] parts;
        string rawKey;
        if (trimmed.EndsWith("++", StringComparison.Ordinal))
        {
            parts = trimmed[..^2].Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            rawKey = "+";
        }
        else
        {
            var split = trimmed.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (split.Length == 0)
                return ([], string.Empty);

            parts = split[..^1];
            rawKey = split[^1];
        }

        var mods = new List<string>();
        foreach (var part in parts)
        {
            if (part.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                part.Equals("Alt", StringComparison.OrdinalIgnoreCase) ||
                part.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                mods.Add(NormalizeModifier(part));
            }
        }

        return (mods, NormalizeKeyToken(rawKey));
    }

    private static string NormalizeModifier(string mod) => mod.ToUpperInvariant() switch
    {
        "CTRL" => "Ctrl",
        "ALT" => "Alt",
        "SHIFT" => "Shift",
        _ => mod
    };

    public static string NormalizeKeyToken(string token) => token.Trim().ToUpperInvariant() switch
    {
        "ESC" or "ESCAPE" => "Escape",
        "SPACE" or "SPACEBAR" => "Space",
        "PGUP" or "PRIOR" or "PAGEUP" => "PageUp",
        "PGDN" or "NEXT" or "PAGEDOWN" => "PageDown",
        "UP" => "Up",
        "DOWN" => "Down",
        "LEFT" => "Left",
        "RIGHT" => "Right",
        "," or "OEMCOMMA" => ",",
        "." or "OEMPERIOD" => ".",
        "/" or "OEMQUESTION" => "/",
        "-" or "OEMMINUS" => "-",
        "+" or "=" or "OEMPLUS" => "=",
        "`" or "OEM3" or "OEMTILDE" => "`",
        "[" or "OEMOPENBRACKETS" => "[",
        "]" or "OEM6" or "OEMCLOSEBRACKETS" => "]",
        "\\" or "OEM5" or "OEMPIPE" => "\\",
        ";" or "OEM1" or "OEMSEMICOLON" => ";",
        "'" or "OEM7" or "OEMQUOTES" => "'",
        _ => token.Trim().Length == 1 ? token.Trim().ToUpperInvariant() : token.Trim()
    };

    private static List<KeycapSpec> BuildKeycaps(IReadOnlyDictionary<string, IReadOnlyList<ShortcutBindingInfo>> byKey)
    {
        var keys = new List<KeycapSpec>();
        IReadOnlyList<ShortcutBindingInfo> Get(string token) =>
            byKey.TryGetValue(token, out var list) ? list : [];

        void AddKey(string token, string legend, double x, double y, double wUnits, KeyVisualKind kind = KeyVisualKind.Regular)
        {
            var width = wUnits * KeyUnit + Math.Max(0, wUnits - 1) * KeyGap;
            keys.Add(new KeycapSpec(token, legend, x, y, width, KeyUnit, kind, Get(token)));
        }

        // Row 0: Function Row
        var y0 = KeyboardY;
        AddKey("Escape", "Esc", KeyboardX, y0, 1);
        var fStart = KeyboardX + KeyStep * 2;
        for (int i = 1; i <= 4; i++)
            AddKey($"F{i}", $"F{i}", fStart + (i - 1) * KeyStep, y0, 1);
        var f5Start = fStart + 4 * KeyStep + 23;
        for (int i = 5; i <= 8; i++)
            AddKey($"F{i}", $"F{i}", f5Start + (i - 5) * KeyStep, y0, 1);
        var f9Start = f5Start + 4 * KeyStep + 23;
        for (int i = 9; i <= 12; i++)
            AddKey($"F{i}", $"F{i}", f9Start + (i - 9) * KeyStep, y0, 1);

        // Row 1: Number Row
        var y1 = KeyboardY + KeyUnit + FuncRowGap;
        var row1 = new (string Token, string Legend, double W)[]
        {
            ("`", "`", 1), ("1", "1", 1), ("2", "2", 1), ("3", "3", 1), ("4", "4", 1), ("5", "5", 1),
            ("6", "6", 1), ("7", "7", 1), ("8", "8", 1), ("9", "9", 1), ("0", "0", 1), ("-", "-", 1),
            ("=", "=", 1), ("Back", "⌫", 2)
        };
        AddRow(row1, KeyboardX, y1, AddKey);

        // Row 2: QWERTY
        var y2 = y1 + KeyStep;
        var row2 = new (string Token, string Legend, double W)[]
        {
            ("Tab", "Tab", 1.5), ("Q", "Q", 1), ("W", "W", 1), ("E", "E", 1), ("R", "R", 1), ("T", "T", 1),
            ("Y", "Y", 1), ("U", "U", 1), ("I", "I", 1), ("O", "O", 1), ("P", "P", 1),
            ("[", "[", 1), ("]", "]", 1), ("\\", "\\", 1.5)
        };
        AddRow(row2, KeyboardX, y2, AddKey);

        // Row 3: Home Row
        var y3 = y2 + KeyStep;
        var row3 = new (string Token, string Legend, double W)[]
        {
            ("CapsLock", "Caps", 1.75), ("A", "A", 1), ("S", "S", 1), ("D", "D", 1), ("F", "F", 1), ("G", "G", 1),
            ("H", "H", 1), ("J", "J", 1), ("K", "K", 1), ("L", "L", 1), (";", ";", 1), ("'", "'", 1),
            ("Return", "Enter", 2.25)
        };
        AddRow(row3, KeyboardX, y3, AddKey);

        // Row 4: Bottom Alpha Row
        var y4 = y3 + KeyStep;
        var row4 = new (string Token, string Legend, double W)[]
        {
            ("Shift", "Shift", 2.25), ("Z", "Z", 1), ("X", "X", 1), ("C", "C", 1), ("V", "V", 1), ("B", "B", 1),
            ("N", "N", 1), ("M", "M", 1), (",", ",", 1), (".", ".", 1), ("/", "/", 1),
            ("RightShift", "Shift", 2.75)
        };
        AddRow(row4, KeyboardX, y4, (t, l, x, y, w, _) =>
            AddKey(t, l, x, y, w, t.Contains("Shift") ? KeyVisualKind.Modifier : KeyVisualKind.Regular));

        // Row 5: Modifier + Space Row
        var y5 = y4 + KeyStep;
        var row5 = new (string Token, string Legend, double W, KeyVisualKind Kind)[]
        {
            ("Ctrl", "Ctrl", 1.25, KeyVisualKind.Modifier),
            ("LWin", "Win", 1.25, KeyVisualKind.Modifier),
            ("Alt", "Alt", 1.25, KeyVisualKind.Modifier),
            ("Space", "Space", 6.25, KeyVisualKind.Space),
            ("RightAlt", "Alt", 1.25, KeyVisualKind.Modifier),
            ("Apps", "Fn", 1.25, KeyVisualKind.Modifier),
            ("RightCtrl", "Ctrl", 1.25, KeyVisualKind.Modifier),
            ("SpacerMod", "", 1.25, KeyVisualKind.Modifier)
        };
        double curX = KeyboardX;
        foreach (var (token, legend, w, kind) in row5)
        {
            if (token == "SpacerMod")
                continue;
            var width = w * KeyUnit + Math.Max(0, w - 1) * KeyGap;
            // Make Space + right mods cleanly span the 15u width
            if (token == "RightCtrl")
                width = KeyboardX + 15 * KeyUnit + 14 * KeyGap - curX;
            keys.Add(new KeycapSpec(token, legend, curX, y5, width, KeyUnit, kind, Get(token)));
            curX += width + KeyGap;
        }

        // Navigation + Arrow Cluster (Right side)
        var navX = KeyboardX + 15 * KeyUnit + 14 * KeyGap + 22;
        AddKey("Insert", "Ins", navX, y1, 1);
        AddKey("Home", "Home", navX + KeyStep, y1, 1);
        AddKey("PageUp", "PgUp", navX + 2 * KeyStep, y1, 1);

        AddKey("Delete", "Del", navX, y2, 1);
        AddKey("End", "End", navX + KeyStep, y2, 1);
        AddKey("PageDown", "PgDn", navX + 2 * KeyStep, y2, 1);

        AddKey("Up", "↑", navX + KeyStep, y4, 1, KeyVisualKind.Arrow);
        AddKey("Left", "←", navX, y5, 1, KeyVisualKind.Arrow);
        AddKey("Down", "↓", navX + KeyStep, y5, 1, KeyVisualKind.Arrow);
        AddKey("Right", "→", navX + 2 * KeyStep, y5, 1, KeyVisualKind.Arrow);

        return keys;
    }

    private static void AddRow(
        (string Token, string Legend, double W)[] items,
        double startX,
        double y,
        Action<string, string, double, double, double, KeyVisualKind> addKey)
    {
        double x = startX;
        foreach (var (token, legend, w) in items)
        {
            var kind = token is "Tab" or "CapsLock" or "Return" or "Back"
                ? KeyVisualKind.Modifier
                : KeyVisualKind.Regular;
            addKey(token, legend, x, y, w, kind);
            var width = w * KeyUnit + Math.Max(0, w - 1) * KeyGap;
            x += width + KeyGap;
        }
    }

    private static List<CalloutSpec> BuildCallouts(IReadOnlyList<KeycapSpec> keycaps)
    {
        var callouts = new List<CalloutSpec>();
        var active = keycaps.Where(k => k.HasBindings).ToList();

        // Partition active keys into Top, Right (Nav/Arrows on right edge), and Bottom zones for clean non-overlapping leader lines
        var topKeys = active.Where(k => k.Y <= KeyboardY + 2).OrderBy(k => k.CenterX).ToList();
        var rightKeys = active.Where(k => k.KeyToken is "PageUp" or "PageDown" or "Up" or "Right")
            .OrderBy(k => k.CenterY)
            .ThenBy(k => k.CenterX)
            .ToList();
        var bottomKeys = active.Except(topKeys).Except(rightKeys).OrderBy(k => k.CenterX).ToList();

        // Top callouts (above keyboard)
        PlaceHorizontalCallouts(topKeys, CalloutSide.Top, yTop: 14, callouts);

        // Right callouts (to the right of Nav/Arrow cluster)
        double rightX = KeyboardX + 842 + 24;
        double rightY = KeyboardY + 24;
        foreach (var key in rightKeys)
        {
            var cardH = 22 + key.Bindings.Count * 15;
            var cardW = 138.0;
            var cardY = Math.Max(rightY, key.CenterY - cardH / 2.0);
            callouts.Add(new CalloutSpec(
                key.KeyToken,
                CalloutSide.Right,
                rightX,
                cardY,
                cardW,
                cardH,
                rightX,
                cardY + cardH / 2.0,
                key.X + key.Width,
                key.CenterY,
                key.Bindings));
            rightY = cardY + cardH + 8;
        }

        // Bottom callouts (below keyboard, arranged cleanly across two staggered tiers if > 5 items)
        PlaceBottomCallouts(bottomKeys, callouts);

        return callouts;
    }

    private static void PlaceHorizontalCallouts(
        List<KeycapSpec> keys,
        CalloutSide side,
        double yTop,
        List<CalloutSpec> callouts)
    {
        if (keys.Count == 0)
            return;

        double minX = 24;
        double maxX = 1140;
        double lastRight = minX;

        foreach (var key in keys)
        {
            var cardW = 165.0;
            var cardH = 22 + key.Bindings.Count * 16;
            var desiredX = Math.Clamp(key.CenterX - cardW / 2.0, lastRight, maxX - cardW);
            var anchorY = side == CalloutSide.Top ? yTop + cardH : yTop;
            var targetY = side == CalloutSide.Top ? key.Y : key.Y + key.Height;

            callouts.Add(new CalloutSpec(
                key.KeyToken,
                side,
                desiredX,
                yTop,
                cardW,
                cardH,
                desiredX + cardW / 2.0,
                anchorY,
                key.CenterX,
                targetY,
                key.Bindings));

            lastRight = desiredX + cardW + 14;
        }
    }

    private static void PlaceBottomCallouts(List<KeycapSpec> keys, List<CalloutSpec> callouts)
    {
        if (keys.Count == 0)
            return;

        double tier1Y = 434;
        double tier2Y = 496;
        double lastRight1 = 18;
        double lastRight2 = 18;

        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            var cardW = Math.Clamp(key.Bindings.Max(b => b.DisplayName.Length) * 6.4 + 62, 138, 210);
            var cardH = 20 + Math.Min(key.Bindings.Count, 3) * 14;

            bool useTier1 = i % 2 == 0;
            double y = useTier1 ? tier1Y : tier2Y;
            ref double lastRight = ref (useTier1 ? ref lastRight1 : ref lastRight2);

            var cardX = Math.Max(lastRight, key.CenterX - cardW / 2.0);
            if (cardX + cardW > 1130)
                cardX = 1130 - cardW;

            callouts.Add(new CalloutSpec(
                key.KeyToken,
                CalloutSide.Bottom,
                cardX,
                y,
                cardW,
                cardH,
                cardX + cardW / 2.0,
                y,
                key.CenterX,
                key.Y + key.Height,
                key.Bindings));

            lastRight = cardX + cardW + 10;
        }
    }

    private static MouseMapLayout BuildMouseLayout()
    {
        const double bodyX = 1236;
        const double bodyY = 174;
        const double bodyW = 104;
        const double bodyH = 166;

        var leftBtn = new MouseZoneSpec(
            "Mouse.Left",
            "Left",
            bodyX + 6,
            bodyY + 6,
            43,
            66,
            "Left Click (Seek ±10s zones)  •  Double-Click (Fullscreen)  •  Drag (Move Video Frame)");

        var rightBtn = new MouseZoneSpec(
            "Mouse.Right",
            "Right",
            bodyX + 55,
            bodyY + 6,
            43,
            66,
            "Right Click — Context Menu (View, Skin, Subtitles, Playback)");

        var wheel = new MouseZoneSpec(
            "Mouse.Wheel",
            "⇅",
            bodyX + 45,
            bodyY + 20,
            14,
            34,
            "Scroll Wheel — Volume Up / Down (±5%)");

        var palm = new MouseZoneSpec(
            "Mouse.DragDrop",
            "Drop",
            bodyX + 10,
            bodyY + 80,
            84,
            78,
            "Drag & Drop — Open Video or .srt / .ass / .vtt Subtitle File");

        var callouts = new List<MouseCalloutSpec>
        {
            new("Mouse.Left",
                "Left / 2× Click",
                "Seek ±10s • Fullscreen • Drag Frame",
                CalloutSide.Top,
                1174, 24, 224, 44,
                1258, 68,
                leftBtn.X + leftBtn.Width / 2.0, leftBtn.Y),

            new("Mouse.Right",
                "Right Click",
                "Context Menu (View, Skin, Subs)",
                CalloutSide.Top,
                1186, 82, 212, 42,
                1306, 124,
                rightBtn.X + rightBtn.Width / 2.0, rightBtn.Y),

            new("Mouse.Wheel",
                "Scroll Wheel",
                "Volume Up / Down (±5%)",
                CalloutSide.Bottom,
                1184, 376, 214, 42,
                1288, 376,
                wheel.X + wheel.Width / 2.0, wheel.Y + wheel.Height),

            new("Mouse.DragDrop",
                "Drag & Drop",
                "Open Video or Subtitle File",
                CalloutSide.Bottom,
                1184, 434, 214, 42,
                1288, 434,
                palm.X + palm.Width / 2.0, palm.Y + palm.Height)
        };

        return new MouseMapLayout(
            bodyX,
            bodyY,
            bodyW,
            bodyH,
            [leftBtn, rightBtn, palm, wheel], // wheel last so it sits on top of buttons
            callouts);
    }
}
