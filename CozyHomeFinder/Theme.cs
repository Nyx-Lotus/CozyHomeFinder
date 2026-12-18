using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// The "Ledger &amp; Seal" look in Zen Maru Gothic (the cozyatelier.moe face), coloured by one of CozyMarket's six themes.
/// ImGui still owns input, IDs and focus; this class owns colours, fonts and every custom-drawn surface.
/// Motion here is its own set: rules that ink in left to right, a stamp ring when Go is pressed,
/// a seal ring that drains with the time left, and a cycle-bar marker that glides into place.
/// </summary>
public static class Theme
{
    // ── palette ──
    // Every colour below is set by Apply() from the chosen theme. The defaults are the Espresso set.
    public static Palette Current { get; private set; } = Palette.Espresso;
    public static Vector4 Base { get; private set; }
    public static Vector4 HeaderBg { get; private set; }
    public static Vector4 Panel { get; private set; }
    /// <summary>The translucent card colour the effects versions use, so the backdrop glows show through.</summary>
    public static Vector4 Surface { get; private set; }
    public static Vector4 Line { get; private set; }
    public static Vector4 Rule { get; private set; }
    public static Vector4 Dash { get; private set; }
    public static Vector4 RowHover { get; private set; }
    public static Vector4 RowSelected { get; private set; }
    public static Vector4 Text { get; private set; }
    public static Vector4 Numeral { get; private set; }
    public static Vector4 Muted { get; private set; }
    public static Vector4 Faint { get; private set; }
    public static Vector4 Accent { get; private set; }
    public static Vector4 AccentHover { get; private set; }
    public static Vector4 AccentPressed { get; private set; }
    public static Vector4 Ink { get; private set; }
    public static Vector4 Paper { get; private set; }
    public static Vector4 PaperInk { get; private set; }
    public static Vector4 MapBg { get; private set; }
    public static Vector4 MapTint { get; private set; }
    public static Vector4 PinHole { get; private set; }
    public static Vector4 Warn { get; private set; }
    public static Vector4 Live { get; private set; }
    public static Vector4 FrameBg { get; private set; }
    public static Vector4 FrameHover { get; private set; }
    public static Vector4 FrameActive { get; private set; }
    public static Vector4 ButtonHover { get; private set; }
    public static Vector4 ButtonActive { get; private set; }

    // Plot sizes keep fixed colours in every theme, so S/M/L always read the same.
    public static readonly Vector4 Small = Hex(0xA9CF9A);
    public static readonly Vector4 Medium = Hex(0x8FB6E0);
    public static readonly Vector4 Large = Hex(0xD7A7E6);

    /// <summary>The seal and cycle-bar colours for one lottery period.</summary>
    public readonly record struct PeriodColors(Vector4 Fill, Vector4 Track, Vector4 Ring, Vector4 Text, Vector4 Sub, Vector4 Bg, Vector4 Edge, Vector4 BarActive, Vector4 BarIdle);
    public static PeriodColors Bidding { get; private set; }
    public static PeriodColors Claiming { get; private set; }

    static Theme() => Apply(Palette.Espresso);

    private static Vector4 Mix(Vector4 a, Vector4 b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, 1f);
    private static Vector4 Opaque(Vector4 c, Vector4 under) => Mix(under, c with { W = 1f }, c.W);
    private static readonly Vector4 White = new(1, 1, 1, 1), Black = new(0, 0, 0, 1);

    /// <summary>Switches every colour to a theme. Safe to call any time; the next frame draws in it.</summary>
    public static void Apply(Palette p)
    {
        Current = p;
        if (p == Palette.Espresso) { ApplyEspresso(); return; }

        var panel = Opaque(p.Surface, p.Base);
        Base = p.Base;
        HeaderBg = p.Rail;
        Panel = panel;
        Surface = p.Surface;
        Line = p.Line;
        Rule = Mix(p.Line, p.Text, 0.18f);
        Dash = Mix(p.Line, panel, 0.35f);
        RowHover = Mix(panel, p.Raised, 0.5f);
        RowSelected = p.Raised;
        Text = p.Text;
        Numeral = p.Secondary;
        Muted = p.Muted;
        // CozyMarket's faint tone is a little dim for 13px labels on these panels; lift it partway to muted.
        Faint = Mix(p.Faint, p.Muted, 0.5f);
        Accent = p.Accent;
        AccentHover = Mix(p.Accent, White, 0.14f);
        AccentPressed = Mix(p.Accent, Black, 0.12f);
        Ink = p.AccentInk;
        // The map's mat: a pale print stock tinted toward the theme's second colour.
        Paper = Mix(p.Text, p.Secondary, 0.22f);
        PaperInk = Mix(p.Base, p.AccentInk, 0.3f);
        MapBg = Mix(p.Base, p.Line, 0.6f);
        MapTint = p.Base with { W = 0.28f };
        PinHole = p.Base with { W = 0.7f };
        Warn = p.Warn;
        Live = p.Live;
        FrameBg = Mix(p.Base, Black, 0.3f);
        FrameHover = Mix(p.Base, p.Raised, 0.5f);
        FrameActive = p.Raised;
        ButtonHover = Mix(p.Raised, p.Line, 0.5f);
        ButtonActive = p.Line;

        Bidding = Period(p, p.Accent);
        Claiming = Period(p, p.Live);
    }

    /// <summary>A seal and bar set built around one colour: the accent while bidding, the live colour while claiming.</summary>
    private static PeriodColors Period(Palette p, Vector4 c) => new(
        Fill: Mix(c, p.Base, 0.55f), Track: Mix(c, p.Base, 0.82f), Ring: Mix(c, White, 0.1f),
        Text: p.Text, Sub: p.Muted, Bg: Mix(p.Rail, p.Raised, 0.6f), Edge: Mix(p.Line, c, 0.3f),
        BarActive: Mix(c, p.Base, 0.6f), BarIdle: Mix(p.Line, p.Base, 0.35f));

    /// <summary>The hand-tuned espresso set from the Ledger &amp; Seal mockup: clay seal while bidding, moss while claiming.</summary>
    private static void ApplyEspresso()
    {
        Base = Hex(0x17110C); HeaderBg = Hex(0x1D1610); Panel = Hex(0x211810); Surface = Hex(0x211810, 0.84f); Line = Hex(0x3A2B1E);
        Rule = Hex(0x5A4230); Dash = Hex(0x33261A); RowHover = Hex(0x221911); RowSelected = Hex(0x2A1E14);
        Text = Hex(0xF1E4CD); Numeral = Hex(0xE7C9A0); Muted = Hex(0xB39C7E); Faint = Hex(0x8E7962);
        Accent = Hex(0xD9A86C); AccentHover = Hex(0xE6B984); AccentPressed = Hex(0xC39256); Ink = Hex(0x1A120B);
        Paper = Hex(0xEADBC2); PaperInk = Hex(0x3A2A1C); MapBg = Hex(0x3A2C1F); MapTint = Hex(0x2A1A0E, 0.28f); PinHole = Hex(0x1A120B, 0.7f);
        Warn = Hex(0xE8B85C); Live = Hex(0xA8C99A);
        FrameBg = Hex(0x120D09); FrameHover = Hex(0x1C1510); FrameActive = Hex(0x241A12);
        ButtonHover = Hex(0x33261A); ButtonActive = Hex(0x3D2D20);
        Bidding = new(Hex(0x7A3B26), Hex(0x3A2116), Hex(0xE7B77A), Hex(0xF6E3C4), Hex(0xC9B193), Hex(0x241A12), Hex(0x5A4230), Hex(0x5C3F25), Hex(0x2B2119));
        Claiming = new(Hex(0x4E6136), Hex(0x263019), Hex(0xC9DDA0), Hex(0xEEF5DC), Hex(0xB8C79C), Hex(0x1C2016), Hex(0x4E5A3A), Hex(0x3E4A2A), Hex(0x3A2C20));
    }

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
    private static (ImGuiCol, Vector4)[] Colors() =>
    [
        (ImGuiCol.WindowBg, Base), (ImGuiCol.ChildBg, new Vector4(0, 0, 0, 0)), (ImGuiCol.PopupBg, Panel),
        (ImGuiCol.Border, Line), (ImGuiCol.Text, Text), (ImGuiCol.TextDisabled, Faint),
        (ImGuiCol.FrameBg, FrameBg), (ImGuiCol.FrameBgHovered, FrameHover), (ImGuiCol.FrameBgActive, FrameActive),
        (ImGuiCol.TitleBg, HeaderBg), (ImGuiCol.TitleBgActive, HeaderBg), (ImGuiCol.TitleBgCollapsed, HeaderBg),
        (ImGuiCol.CheckMark, Accent), (ImGuiCol.SliderGrab, Accent), (ImGuiCol.SliderGrabActive, AccentPressed),
        (ImGuiCol.Button, RowSelected), (ImGuiCol.ButtonHovered, ButtonHover), (ImGuiCol.ButtonActive, ButtonActive),
        (ImGuiCol.Header, RowSelected), (ImGuiCol.HeaderHovered, RowHover), (ImGuiCol.HeaderActive, RowSelected),
        (ImGuiCol.Separator, Line), (ImGuiCol.SeparatorHovered, Rule), (ImGuiCol.SeparatorActive, Accent),
        (ImGuiCol.ScrollbarBg, new Vector4(0, 0, 0, 0)), (ImGuiCol.ScrollbarGrab, Line),
        (ImGuiCol.ScrollbarGrabHovered, Rule), (ImGuiCol.ScrollbarGrabActive, Accent),
        (ImGuiCol.ResizeGrip, Line with { W = 0.6f }), (ImGuiCol.ResizeGripHovered, Rule), (ImGuiCol.ResizeGripActive, Accent),
        (ImGuiCol.TextSelectedBg, Accent with { W = 0.35f }), (ImGuiCol.NavHighlight, Accent),
    ];

    private static int pushedColors;

    private static readonly (ImGuiStyleVar, float)[] FloatVars =
    {
        (ImGuiStyleVar.WindowRounding, 14f), (ImGuiStyleVar.ChildRounding, 10f), (ImGuiStyleVar.FrameRounding, 8f),
        (ImGuiStyleVar.PopupRounding, 10f), (ImGuiStyleVar.ScrollbarRounding, 6f), (ImGuiStyleVar.GrabRounding, 6f),
        (ImGuiStyleVar.WindowBorderSize, 1f), (ImGuiStyleVar.ScrollbarSize, 8f),
    };

    public static void PushStyle(bool fullBleed)
    {
        var colors = Colors();
        foreach (var (key, color) in colors) ImGui.PushStyleColor(key, color);
        pushedColors = colors.Length;
        foreach (var (key, value) in FloatVars) ImGui.PushStyleVar(key, value);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, fullBleed ? Vector2.Zero : new Vector2(20, 18) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(10, 6) * ImGuiHelpers.GlobalScale);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 8) * ImGuiHelpers.GlobalScale);
    }

    public static void PopStyle()
    {
        ImGui.PopStyleVar(FloatVars.Length + 3);
        ImGui.PopStyleColor(pushedColors);
    }

    // ── tooltips ──

    /// <summary>
    /// A themed tooltip. ImGui gives a tooltip the window padding in effect where it's opened, and the main and
    /// settings windows draw full-bleed (zero padding), so plain SetTooltip put the text right on the border. This
    /// sets its own padding, and wraps long text instead of letting the tooltip grow as wide as the line.
    /// </summary>
    public static void Tooltip(string text)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 8) * S);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(8, 4) * S);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 26);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar(3);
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
        var r = 14f * S;
        if (Effects.Enabled) { Effects.Panel(min, max, r); return open; }
        var d = ImGui.GetWindowDrawList();
        d.PushClipRect(min, max, false);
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
        if (Effects.Enabled)
        {
            // CozyMarket's finish: halo, gloss, hover sheen and press tint, eased.
            var state = Effects.Animate(ImGui.GetID(id), hovered, null, held);
            Effects.PrimaryFinish(state, center - half, center + half, half.Y, hovered);
        }
        else
        {
            var fill = held ? AccentPressed : hovered ? AccentHover : Accent;
            d.AddRectFilled(center - half, center + half, U(fill), half.Y);
        }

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
    public static bool IconButton(string icon, string id, string tooltip, bool active = false)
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
            d.AddText(pos + (size - ts) / 2f, U(active ? Accent : hovered ? Text : Muted), icon);
        }
        if (hovered) Tooltip(tooltip);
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
        var pc = claiming ? Claiming : Bidding;
        var (fill, track, ring, text, sub, bg, edge) = (pc.Fill, pc.Track, pc.Ring, pc.Text, pc.Sub, pc.Bg, pc.Edge);
        if (!known) (fill, ring) = (Line, Faint);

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
        var claimColor = Claiming.Ring;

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
        d.AddRectFilled(new Vector2(pos.X, barY), new Vector2(pos.X + bidW, barY + barH), U(claiming ? Claiming.BarIdle : Bidding.BarActive), 2f * S);
        d.AddRectFilled(new Vector2(claimX, barY), new Vector2(pos.X + size.X, barY + barH), U(claiming ? Claiming.BarActive : Bidding.BarIdle), 2f * S);
        if (!claiming) d.AddRect(new Vector2(claimX, barY), new Vector2(pos.X + size.X, barY + barH), U(Line), 2f * S);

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

    /// <summary>
    /// Option 3: the cycle as a mini calendar row. One dot per day with its date inside and the weekday above. Days already
    /// past (and today) fill with the period's colour, caramel for bidding and moss for claiming; days to come are hollow;
    /// today gets a ring. With effects on, the dots fill in one after another when the window opens.
    /// </summary>
    public static Vector2 CalendarSize => new Vector2(9 * 40, 70) * S;

    public static void Calendar(Vector2 pos, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList();
        var size = CalendarSize;
        var claiming = status is { Phase: LottoPhase.Results };
        var bid = Accent;
        var claim = Claiming.Ring;

        string leftLabel = "Bidding", rightLabel = "Claiming";
        if (status is { } st)
        {
            var until = DateTimeOffset.FromUnixTimeSeconds(st.UntilUnix).ToLocalTime();
            if (claiming) rightLabel = $"Claiming · {Left(st.UntilUnix)} left";
            else { leftLabel = $"Bidding · {Left(st.UntilUnix)} left"; rightLabel = $"Results {until:ddd}"; }
        }
        else leftLabel = "Period unknown";
        Tracked(pos, leftLabel, claiming || status == null ? Faint : bid, 1.2f);
        var rw = MeasureTracked(rightLabel, 1.2f);
        Tracked(new Vector2(pos.X + size.X - rw, pos.Y), rightLabel, claiming ? claim : Faint, 1.2f);

        // The cycle starts five days before bidding ends (nine before claiming ends); without data, show an empty week.
        var now = DateTimeOffset.Now;
        DateTimeOffset start;
        if (status is { } s2)
        {
            var until = DateTimeOffset.FromUnixTimeSeconds(s2.UntilUnix).ToLocalTime();
            start = until.AddDays(claiming ? -9 : -5);
        }
        else start = now.Date;
        var today = status == null ? -1 : (int)Math.Floor((now - start).TotalDays);

        var cell = size.X / 9f;
        var r = 13f * S;
        var dayY = pos.Y + 22 * S;
        var dotY = dayY + 18 * S + r;
        for (var i = 0; i < 9; i++)
        {
            var date = start.AddDays(i);
            var cx = pos.X + cell * i + cell / 2f;
            var bidding = i < 5;
            var color = bidding ? bid : claim;
            var isToday = i == today;
            var filled = status != null && i <= today;
            // Fill the dots in one after another when the window opens.
            var fill = filled ? Progress(OpenedAt, 0.35f, i * 0.06f) : 0f;

            var day = date.ToString("ddd", System.Globalization.CultureInfo.InvariantCulture);
            using (Label.Push())
            {
                var ds = ImGui.CalcTextSize(day);
                d.AddText(new Vector2(cx - ds.X / 2f, dayY), U(isToday ? Text : Faint), day);
            }

            var center = new Vector2(cx, dotY);
            var dim = bidding ? Bidding.BarActive : Claiming.BarActive;
            d.AddCircle(center, r - 0.75f * S, U(dim), 32, 1.5f * S);
            if (fill > 0) d.AddCircleFilled(center, r * fill, U(color), 32);
            if (isToday)
            {
                d.AddCircle(center, r + 3.5f * S, U(HeaderBg), 32, 2.5f * S);
                d.AddCircle(center, r + 5.5f * S, U(Text), 32, 2f * S);
            }
            var label = date.Day.ToString();
            using (Label.Push())
            {
                var ls = ImGui.CalcTextSize(label);
                d.AddText(center - ls / 2f, U(fill > 0.6f ? Ink : Faint), label);
            }
        }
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
