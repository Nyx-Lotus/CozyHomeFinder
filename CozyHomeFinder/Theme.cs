using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// The "Ledger &amp; Seal" look: espresso browns, cream type in Zen Maru Gothic (the cozyatelier.moe face), caramel accents.
/// ImGui still owns input, IDs and focus; this class owns colours, fonts and every custom-drawn surface.
/// Motion here is its own set: rules that ink in left to right, a stamp ring when Go is pressed,
/// a seal ring that drains with the time left, and a cycle-bar marker that glides into place.
/// </summary>
public static class Theme
{
    // ── palette ──
    public static readonly Vector4 Base = Hex(0x17110C);
    public static readonly Vector4 HeaderBg = Hex(0x1D1610);
    public static readonly Vector4 Panel = Hex(0x211810);
    public static readonly Vector4 Line = Hex(0x3A2B1E);
    public static readonly Vector4 Rule = Hex(0x5A4230);
    public static readonly Vector4 Dash = Hex(0x33261A);
    public static readonly Vector4 RowHover = Hex(0x221911);
    public static readonly Vector4 RowSelected = Hex(0x2A1E14);
    public static readonly Vector4 Text = Hex(0xF1E4CD);
    public static readonly Vector4 Numeral = Hex(0xE7C9A0);
    public static readonly Vector4 Muted = Hex(0xB39C7E);
    public static readonly Vector4 Faint = Hex(0x8E7962);
    public static readonly Vector4 Accent = Hex(0xD9A86C);
    public static readonly Vector4 AccentHover = Hex(0xE6B984);
    public static readonly Vector4 AccentPressed = Hex(0xC39256);
    public static readonly Vector4 Ink = Hex(0x1A120B);
    public static readonly Vector4 Paper = Hex(0xEADBC2);
    public static readonly Vector4 PaperInk = Hex(0x3A2A1C);
    public static readonly Vector4 Warn = Hex(0xE8B85C);
    public static readonly Vector4 Live = Hex(0xA8C99A);

    public static readonly Vector4 Small = Hex(0xA9CF9A);
    public static readonly Vector4 Medium = Hex(0x8FB6E0);
    public static readonly Vector4 Large = Hex(0xD7A7E6);

    // Seal colours: clay while bidding, moss while claiming.
    public static readonly Vector4 ClayFill = Hex(0x7A3B26), ClayTrack = Hex(0x3A2116), ClayRing = Hex(0xE7B77A), ClayText = Hex(0xF6E3C4), ClaySub = Hex(0xC9B193), ClayBg = Hex(0x241A12), ClayEdge = Hex(0x5A4230);
    public static readonly Vector4 MossFill = Hex(0x4E6136), MossTrack = Hex(0x263019), MossRing = Hex(0xC9DDA0), MossText = Hex(0xEEF5DC), MossSub = Hex(0xB8C79C), MossBg = Hex(0x1C2016), MossEdge = Hex(0x4E5A3A);

    public static Vector4 SizeColor(int size) => size switch { 0 => Small, 1 => Medium, 2 => Large, _ => Muted };

    public static Vector4 Hex(uint rgb, float a = 1f) =>
        new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);

    public static uint U(Vector4 c) => ImGui.GetColorU32(c);
    public static uint U(Vector4 c, float alpha) => ImGui.GetColorU32(c with { W = c.W * alpha });

    // ── fonts ──
    public static IFontHandle Title { get; private set; } = null!;     // Black 28: the wordmark
    public static IFontHandle Heading { get; private set; } = null!;   // Bold 17: seal title, map caption
    public static IFontHandle Body { get; private set; } = null!;      // Medium 15: everything else
    public static IFontHandle Numerals { get; private set; } = null!;  // Bold 18: ward and plot numbers
    public static IFontHandle Label { get; private set; } = null!;     // Bold 12: tracked uppercase labels
    public static IFontHandle Button { get; private set; } = null!;    // Bold 17: Go and pill buttons
    public static IFontHandle TabFont { get; private set; } = null!;   // Medium 17: filter tabs
    private static readonly List<IFontHandle> Handles = new();

    public static void LoadFonts()
    {
        // Zen Maru Gothic sets small for its pixel size, so these run a little larger than a Latin face would.
        Title = MakeFont("ZenMaruGothic-Black", 32);
        Heading = MakeFont("ZenMaruGothic-Bold", 20);
        Body = MakeFont("ZenMaruGothic-Medium", 19);
        Numerals = MakeFont("ZenMaruGothic-Bold", 22);
        Label = MakeFont("ZenMaruGothic-Bold", 13);
        Button = MakeFont("ZenMaruGothic-Bold", 17);
        TabFont = MakeFont("ZenMaruGothic-Medium", 17);
    }

    public static void DisposeFonts()
    {
        foreach (var h in Handles) h.Dispose();
        Handles.Clear();
    }

    private static IFontHandle MakeFont(string file, float size)
    {
        byte[] bytes = [];
        using (var stream = typeof(Theme).Assembly.GetManifestResourceStream($"CozyHomeFinder.Assets.Fonts.{file}.ttf"))
        {
            if (stream != null) { using var buffer = new MemoryStream(); stream.CopyTo(buffer); bytes = buffer.ToArray(); }
        }
        var handle = Plugin.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            if (bytes.Length == 0) { tk.AddDalamudDefaultFont(size); return; }
            var config = new SafeFontConfig { SizePx = size, GlyphRanges = [0x0020, 0x00FF, 0x2010, 0x203A, 0x2190, 0x2199, 0x25A0, 0x25FF, 0] };
            config.MergeFont = tk.AddFontFromMemory(bytes, config, file);
            tk.AddGameSymbol(config);
            tk.AttachExtraGlyphsForDalamudLanguage(config);
            tk.Font = config.MergeFont;
        }));
        Handles.Add(handle);
        return handle;
    }

    // ── style for stock widgets (tooltips, inputs, checkboxes, scrollbars) ──
    private static readonly (ImGuiCol, Vector4)[] Colors =
    {
        (ImGuiCol.WindowBg, Base), (ImGuiCol.ChildBg, new Vector4(0, 0, 0, 0)), (ImGuiCol.PopupBg, Panel),
        (ImGuiCol.Border, Line), (ImGuiCol.Text, Text), (ImGuiCol.TextDisabled, Faint),
        (ImGuiCol.FrameBg, Hex(0x120D09)), (ImGuiCol.FrameBgHovered, Hex(0x1C1510)), (ImGuiCol.FrameBgActive, Hex(0x241A12)),
        (ImGuiCol.TitleBg, HeaderBg), (ImGuiCol.TitleBgActive, HeaderBg), (ImGuiCol.TitleBgCollapsed, HeaderBg),
        (ImGuiCol.CheckMark, Accent), (ImGuiCol.SliderGrab, Accent), (ImGuiCol.SliderGrabActive, AccentPressed),
        (ImGuiCol.Button, RowSelected), (ImGuiCol.ButtonHovered, Hex(0x33261A)), (ImGuiCol.ButtonActive, Hex(0x3D2D20)),
        (ImGuiCol.Header, RowSelected), (ImGuiCol.HeaderHovered, RowHover), (ImGuiCol.HeaderActive, RowSelected),
        (ImGuiCol.Separator, Line), (ImGuiCol.SeparatorHovered, Rule), (ImGuiCol.SeparatorActive, Accent),
        (ImGuiCol.ScrollbarBg, new Vector4(0, 0, 0, 0)), (ImGuiCol.ScrollbarGrab, Hex(0x3A2B1E)),
        (ImGuiCol.ScrollbarGrabHovered, Hex(0x4A3828)), (ImGuiCol.ScrollbarGrabActive, Rule),
        (ImGuiCol.ResizeGrip, Hex(0x3A2B1E, 0.6f)), (ImGuiCol.ResizeGripHovered, Rule), (ImGuiCol.ResizeGripActive, Accent),
        (ImGuiCol.TextSelectedBg, Hex(0xD9A86C, 0.35f)), (ImGuiCol.NavHighlight, Accent),
    };

    private static readonly (ImGuiStyleVar, float)[] FloatVars =
    {
        (ImGuiStyleVar.WindowRounding, 14f), (ImGuiStyleVar.ChildRounding, 10f), (ImGuiStyleVar.FrameRounding, 8f),
        (ImGuiStyleVar.PopupRounding, 10f), (ImGuiStyleVar.ScrollbarRounding, 6f), (ImGuiStyleVar.GrabRounding, 6f),
        (ImGuiStyleVar.WindowBorderSize, 1f), (ImGuiStyleVar.ScrollbarSize, 8f),
    };

    public static void PushStyle(bool fullBleed)
    {
        foreach (var (key, color) in Colors) ImGui.PushStyleColor(key, color);
        foreach (var (key, value) in FloatVars) ImGui.PushStyleVar(key, value);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, fullBleed ? Vector2.Zero : new Vector2(20, 18) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10, 6) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 8) * ImGuiHelpers.GlobalScale);
    }

    public static void PopStyle()
    {
        ImGui.PopStyleVar(FloatVars.Length + 3);
        ImGui.PopStyleColor(Colors.Length);
    }

    // ── cards ──

    /// <summary>
    /// A child window drawn as a card: a raised espresso panel with a fine edge and a faint highlight along its top.
    /// Size works like BeginChild (0 = fill). Always pair with <see cref="EndCard"/>.
    /// </summary>
    public static bool BeginCard(string id, Vector2 size, bool scroll = false)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(20, 18) * S);
        var open = ImGui.BeginChild(id, size, false,
            ImGuiWindowFlags.AlwaysUseWindowPadding | (scroll ? ImGuiWindowFlags.None : ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse));
        ImGui.PopStyleVar();
        var min = ImGui.GetWindowPos();
        var max = min + ImGui.GetWindowSize();
        var d = ImGui.GetWindowDrawList();
        d.PushClipRect(min, max, false);
        var r = 14f * S;
        d.AddRectFilled(min, max, U(Panel), r);
        d.AddRect(min, max, U(Line), r, ImDrawFlags.None, S);
        d.AddLine(min + new Vector2(r, 1), new Vector2(max.X - r, min.Y + 1), U(Text, 0.07f), S);
        d.PopClipRect();
        return open;
    }

    public static void EndCard() => ImGui.EndChild();

    // ── motion ──
    public static float Now => (float)ImGui.GetTime();

    /// <summary>0→1 over <paramref name="duration"/> seconds after <paramref name="start"/>, eased out.</summary>
    public static float Progress(float start, float duration, float delay = 0f)
    {
        var t = Math.Clamp((Now - start - delay) / duration, 0f, 1f);
        return 1f - MathF.Pow(1f - t, 3f);
    }

    // ── drawing helpers ──
    public static float S => ImGuiHelpers.GlobalScale;

    /// <summary>Text drawn at a screen position in the given font.</summary>
    public static Vector2 TextAt(IFontHandle font, Vector2 pos, Vector4 color, string text)
    {
        using (font.Push())
        {
            ImGui.GetWindowDrawList().AddText(pos, U(color), text);
            return ImGui.CalcTextSize(text);
        }
    }

    public static Vector2 Measure(IFontHandle font, string text)
    {
        using (font.Push()) return ImGui.CalcTextSize(text);
    }

    /// <summary>Uppercase label with letter spacing.</summary>
    public static float Tracked(Vector2 pos, string text, Vector4 color, float tracking = 1.6f)
    {
        var d = ImGui.GetWindowDrawList();
        var x = pos.X;
        using (Label.Push())
        {
            foreach (var ch in text.ToUpperInvariant())
            {
                var s = ch.ToString();
                d.AddText(new Vector2(x, pos.Y), U(color), s);
                x += ImGui.CalcTextSize(s).X + tracking * S;
            }
        }
        return x - pos.X;
    }

    /// <summary>A horizontal rule that inks in from the left.</summary>
    public static void InkRule(Vector2 a, float width, Vector4 color, float start, float delay = 0f, float thickness = 1f)
    {
        var p = Progress(start, 0.9f, delay);
        if (p <= 0) return;
        ImGui.GetWindowDrawList().AddLine(a, a + new Vector2(width * p, 0), U(color), thickness * S);
    }

    /// <summary>A dashed rule that inks in from the left.</summary>
    public static void InkDashes(Vector2 a, float width, Vector4 color, float start, float delay = 0f)
    {
        var p = Progress(start, 0.9f, delay);
        if (p <= 0) return;
        var d = ImGui.GetWindowDrawList();
        var end = a.X + width * p;
        var dash = 5f * S;
        var gap = 4f * S;
        for (var x = a.X; x < end; x += dash + gap)
            d.AddLine(new Vector2(x, a.Y), new Vector2(Math.Min(x + dash, end), a.Y), U(color), S);
    }

    // Stamps keyed by an ID: when Go is pressed, a ring presses out from the button and fades.
    private static readonly Dictionary<string, float> Stamps = new();

    /// <summary>
    /// Caramel pill button. Returns true when clicked. Pressing it plays the stamp: the pill dips, and an ink ring
    /// spreads from it and fades.
    /// </summary>
    public static bool Pill(string id, string text, Vector2 size)
    {
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var held = ImGui.IsItemActive();
        if (clicked) Stamps[id] = Now;

        var d = ImGui.GetWindowDrawList();
        var center = pos + size / 2f;
        var stamp = Stamps.TryGetValue(id, out var at) ? Now - at : 99f;
        var dip = stamp < 0.18f ? 1f - 0.06f * MathF.Sin(stamp / 0.18f * MathF.PI) : 1f;
        var half = size / 2f * dip;
        var fill = held ? AccentPressed : hovered ? AccentHover : Accent;
        d.AddRectFilled(center - half, center + half, U(fill), half.Y);

        if (stamp < 0.55f)
        {
            var k = stamp / 0.55f;
            var grow = 1f + 0.5f * (1f - MathF.Pow(1f - k, 3f));
            var r = half * grow;
            d.AddRect(center - r, center + r, U(Accent, 1f - k), r.Y, ImDrawFlags.None, 2f * S);
        }

        using (Button.Push())
        {
            var ts = ImGui.CalcTextSize(text);
            d.AddText(center - ts / 2f, U(Ink), text);
        }
        return clicked;
    }

    /// <summary>
    /// Starts the next item on the same line, or wraps to a new line when it wouldn't fit in the window.
    /// Pass first = true for the first item of a flow.
    /// </summary>
    public static void Flow(float width, float gap, bool first)
    {
        if (first) return;
        ImGui.SameLine(0, gap);
        var right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        if (ImGui.GetCursorScreenPos().X + width > right) ImGui.NewLine();
    }

    public static float TabWidth(string text) => Measure(TabFont, text).X;

    /// <summary>Text toggle with an underline when on, like a ledger tab.</summary>
    public static bool Tab(string text, bool on, string id)
    {
        var pos = ImGui.GetCursorScreenPos();
        var size = Measure(TabFont, text);
        var hit = size + new Vector2(0, 6 * S);
        var clicked = ImGui.InvisibleButton(id, hit);
        var hovered = ImGui.IsItemHovered();
        TextAt(TabFont, pos, on ? Text : hovered ? Numeral : Muted, text);
        if (on)
            ImGui.GetWindowDrawList().AddLine(pos + new Vector2(0, size.Y + 3 * S), pos + new Vector2(size.X, size.Y + 3 * S), U(Accent), 2f * S);
        if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        return clicked;
    }

    /// <summary>Small round icon button in the Dalamud icon font.</summary>
    public static bool IconButton(string icon, string id, string tooltip)
    {
        var size = new Vector2(34, 34) * S;
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var d = ImGui.GetWindowDrawList();
        if (hovered) d.AddCircleFilled(pos + size / 2f, size.X / 2f, U(RowSelected));
        using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
        {
            var ts = ImGui.CalcTextSize(icon);
            d.AddText(pos + (size - ts) / 2f, U(hovered ? Text : Muted), icon);
        }
        if (hovered) ImGui.SetTooltip(tooltip);
        return clicked;
    }

    // ── phase indicators ──

    private const float EntryDays = 5f, ResultsDays = 4f;

    /// <summary>Option A: a wax seal whose ring drains with the time left, in a pill with the period's name.</summary>
    public static Vector2 SealSize(LotteryStatus? status) => new Vector2(60 + 14 + 22, 66) * S + new Vector2(SealTextWidth(status), 0);

    private static float SealTextWidth(LotteryStatus? status)
    {
        var (title, sub) = SealText(status);
        return Math.Max(Measure(Heading, title).X, Measure(Label, sub).X);
    }

    private static (string Title, string Sub) SealText(LotteryStatus? status) => status switch
    {
        { Phase: LottoPhase.Entry } s => ("Bidding open", $"Entry period ends in {Left(s.UntilUnix)}"),
        { } s => ("Claiming", $"Winners claim at the placard · {Left(s.UntilUnix)} left"),
        null => ("Period unknown", "No recent plot data"),
    };

    public static void Seal(Vector2 pos, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList();
        var claiming = status is { Phase: LottoPhase.Results };
        var known = status != null;
        var (fill, track, ring, text, sub, bg, edge) = claiming
            ? (MossFill, MossTrack, MossRing, MossText, MossSub, MossBg, MossEdge)
            : (ClayFill, ClayTrack, ClayRing, ClayText, ClaySub, ClayBg, ClayEdge);
        if (!known) (fill, ring) = (Hex(0x4A3B2E), Faint);

        var size = SealSize(status);
        d.AddRectFilled(pos, pos + size, U(bg), size.Y / 2f);
        d.AddRect(pos, pos + size, U(edge), size.Y / 2f, ImDrawFlags.None, S);

        var r = 23f * S;
        var c = pos + new Vector2(8 * S + r + 2 * S, size.Y / 2f);
        d.AddCircleFilled(c, r, U(fill), 40);
        d.AddCircle(c, r, U(track), 40, 4f * S);
        if (status is { } st)
        {
            var total = (st.Phase == LottoPhase.Entry ? EntryDays : ResultsDays) * 86400f;
            var left = Math.Clamp((st.UntilUnix - DateTimeOffset.UtcNow.ToUnixTimeSeconds()) / total, 0f, 1f);
            var shown = left * Progress(OpenedAt, 1.2f); // fills to the time left when the window opens
            if (shown > 0.001f)
            {
                var a0 = -MathF.PI / 2f;
                d.PathArcTo(c, r, a0, a0 + shown * MathF.PI * 2f, 48);
                d.PathStroke(U(ring), ImDrawFlags.None, 4f * S);
            }
        }
        var letter = claiming ? "C" : known ? "B" : "?";
        using (Heading.Push())
        {
            var ls = ImGui.CalcTextSize(letter);
            d.AddText(c - ls / 2f, U(text), letter);
        }

        var (title, subText) = SealText(status);
        var tx = c.X + r + 14 * S;
        var th = Measure(Heading, title).Y;
        var sh = Measure(Label, subText).Y;
        var ty = pos.Y + (size.Y - th - sh - 2 * S) / 2f;
        TextAt(Heading, new Vector2(tx, ty), text, title);
        TextAt(Label, new Vector2(tx, ty + th + 2 * S), sub, subText);
    }

    /// <summary>Option B: the whole 9-day cycle as a bar (5 days bidding, 4 claiming) with a marker for now.</summary>
    public static Vector2 CycleSize => new Vector2(340, 44) * S;

    public static void CycleBar(Vector2 pos, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList();
        var size = CycleSize;
        var claiming = status is { Phase: LottoPhase.Results };
        var bidColor = Accent;
        var claimColor = MossRing;

        string leftLabel = "Bidding", rightLabel = "Claiming";
        if (status is { } st)
        {
            if (claiming) rightLabel = $"Claiming · ends in {Left(st.UntilUnix)}";
            else leftLabel = $"Bidding · ends in {Left(st.UntilUnix)}";
        }
        else leftLabel = "Period unknown";

        Tracked(pos, leftLabel, claiming || status == null ? Faint : bidColor, 1.2f);
        var rw = MeasureTracked(rightLabel, 1.2f);
        Tracked(new Vector2(pos.X + size.X - rw, pos.Y), rightLabel, claiming ? claimColor : Faint, 1.2f);

        var barY = pos.Y + 26 * S;
        var barH = 10f * S;
        var gap = 4f * S;
        var bidW = (size.X - gap) * 5f / 9f;
        var claimX = pos.X + bidW + gap;
        d.AddRectFilled(new Vector2(pos.X, barY), new Vector2(pos.X + bidW, barY + barH), U(claiming ? Hex(0x3A2C20) : Hex(0x5C3F25)), 2f * S);
        d.AddRectFilled(new Vector2(claimX, barY), new Vector2(pos.X + size.X, barY + barH), U(claiming ? Hex(0x3E4A2A) : Hex(0x2B2119)), 2f * S);
        if (!claiming) d.AddRect(new Vector2(claimX, barY), new Vector2(pos.X + size.X, barY + barH), U(Hex(0x4A3828)), 2f * S);

        if (status is not { } s) return;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var day = 86400f;
        var elapsedInCycle = claiming
            ? EntryDays * day + (ResultsDays * day - (s.UntilUnix - now))
            : EntryDays * day - (s.UntilUnix - now);
        var frac = Math.Clamp(elapsedInCycle / (9f * day), 0f, 1f) * Progress(OpenedAt, 1.1f);
        var markerX = pos.X + frac * size.X + (claiming ? gap * 0.5f : 0f);

        if (claiming)
            d.AddRectFilled(new Vector2(claimX, barY), new Vector2(Math.Max(claimX, markerX), barY + barH), U(claimColor), 2f * S);
        else
            d.AddRectFilled(new Vector2(pos.X, barY), new Vector2(markerX, barY + barH), U(bidColor), 2f * S);
        d.AddRectFilled(new Vector2(markerX - 1.5f * S, barY - 4 * S), new Vector2(markerX + 1.5f * S, barY + barH + 4 * S), U(Text), S);
    }

    public static float MeasureTracked(string text, float tracking = 1.6f)
    {
        var w = 0f;
        using (Label.Push())
            foreach (var ch in text.ToUpperInvariant()) w += ImGui.CalcTextSize(ch.ToString()).X + tracking * S;
        return w;
    }

    /// <summary>When the main window last opened; the seal and the cycle bar animate in from this.</summary>
    public static float OpenedAt { get; set; }

    public static string Left(long unix)
    {
        var span = DateTimeOffset.FromUnixTimeSeconds(unix) - DateTimeOffset.UtcNow;
        if (span.TotalHours < 1) return $"{Math.Max(0, (int)span.TotalMinutes)}m";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h {span.Minutes}m";
        return $"{(int)span.TotalDays}d {span.Hours}h";
    }
}
