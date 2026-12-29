using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// The window's fonts, and the few controls only this plugin needs. The rest of the look (<see cref="Palette"/>, <see cref="Theme"/>,
/// <see cref="Backdrop"/>, <see cref="Chassis"/>, <see cref="Tables"/>, <see cref="TextWrap"/>) is copied from CozyCrafter, so the plugins match.
/// </summary>
internal static class Look
{
    private static float S => ImGuiHelpers.GlobalScale;
    private static Palette P => Chassis.P;
    public static Vector4 Mix(Vector4 a, Vector4 b, float much) => Vector4.Lerp(a, b, much);
    public static uint U(Vector4 color) => ImGui.GetColorU32(color);
    public static uint U(Vector4 color, float alpha) => ImGui.GetColorU32(color with { W = color.W * alpha });

    // ───────────────────────────── fonts ─────────────────────────────
    private static IFontHandle body = null!, strong = null!, small = null!, smallStrong = null!, title = null!, figure = null!;

    public static void LoadFonts()
    {
        body = MakeFont(false, 17); strong = MakeFont(true, 17); small = MakeFont(false, 16); smallStrong = MakeFont(true, 16);
        title = MakeFont(true, 21); figure = MakeFont(true, 24);
    }
    public static void DisposeFonts() { foreach (var font in new[] { body, strong, small, smallStrong, title, figure }) font.Dispose(); }

    /// <summary>Outfit, which comes with the plugin in two weights.</summary>
    private static IFontHandle MakeFont(bool bold, float size) => Plugin.PluginInterface.UiBuilder.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
    {
        var config = new SafeFontConfig { SizePx = size, GlyphRanges = [0x0020, 0x00FF, 0x2000, 0x206F, 0x2190, 0x21FF, 0x2500, 0x25FF, 0] };
        if (typeof(Plugin).Assembly.GetManifestResourceStream($"CozyHomeFinder.Assets.Fonts.Outfit-{(bold ? "SemiBold" : "Regular")}.ttf") is { } outfit)
            using (outfit) config.MergeFont = tk.AddFontFromStream(outfit, config, false, "Outfit");
        else { tk.AddDalamudDefaultFont(size); return; }
        tk.AddGameSymbol(config);
        tk.AttachExtraGlyphsForDalamudLanguage(config);
        tk.Font = config.MergeFont;
    }));
    private static ImFontPtr Font(IFontHandle handle) { using (handle.Push()) return ImGui.GetFont(); }

    /// <summary>Sets the theme's colours, sizes and fonts until it's disposed. Everything this plugin draws goes inside one.</summary>
    public static IDisposable Use(Configuration config)
    {
        var theme = new Theme(Palette.Find(config.ThemeName, !config.ThemeEffects), config.ReduceMotion);
        var font = body.Push();
        (Chassis.Body, Chassis.Strong, Chassis.Small, Chassis.SmallStrong) = (Font(body), Font(strong), Font(small), Font(smallStrong));
        (Chassis.Title, Chassis.Figure, Chassis.Icons) = (Font(title), Font(figure), Font(Plugin.PluginInterface.UiBuilder.IconFontHandle));
        return new Scope(theme, font);
    }
    private sealed class Scope(Theme theme, IDisposable font) : IDisposable { public void Dispose() { font.Dispose(); theme.Dispose(); } }

    // ───────────────────────────── plot sizes ─────────────────────────────
    private static readonly Vector4 smallPlot = Rgb(0xA9CF9A), mediumPlot = Rgb(0x8FB6E0), largePlot = Rgb(0xD7A7E6);
    private static Vector4 Rgb(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1);
    /// <summary>Plot sizes have the same colours in every theme, so they always read the same.</summary>
    public static Vector4 SizeColor(int size) => size switch { 0 => smallPlot, 1 => mediumPlot, 2 => largePlot, _ => P.Muted };

    // ───────────────────────────── controls ─────────────────────────────
    /// <summary>A square button with only an icon, which has a background while the mouse is on it. <paramref name="on"/> puts it in the accent colour.</summary>
    public static bool IconButton(string id, string icon, string tip, bool on = false, float size = 26, bool quiet = false)
    {
        var clicked = ImGui.InvisibleButton(id, new Vector2(size * S));
        var hovered = ImGui.IsItemHovered(); var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList();
        if (hovered) { d.AddRectFilled(min, max, U(P.Field), Chassis.Corner * S); ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); }
        if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible) d.AddRect(min, max, U(P.Accent, 0.8f), Chassis.Corner * S, ImDrawFlags.None, 1.5f * S);
        var ink = on ? P.Accent : hovered ? P.Text : quiet ? P.Muted with { W = 0.6f } : P.Muted;
        Chassis.DrawIcon(d, (min + max) / 2, size * 0.52f * S, ink, icon);
        if (hovered) Chassis.Tip(tip);
        return clicked;
    }

    /// <summary>Grey words in the middle of an area.</summary>
    public static void Centered(Vector2 min, Vector2 max, string text)
    {
        var wrapped = TextWrap.Wrap(text, Math.Max(40 * S, max.X - min.X - 32 * S), x => Chassis.Measure(Chassis.Body, x).X).Split('\n');
        var line = Chassis.Measure(Chassis.Body, "A").Y; var y = (min.Y + max.Y - line * (wrapped.Length - 1)) / 2;
        foreach (var words in wrapped)
        {
            Chassis.DrawText(ImGui.GetWindowDrawList(), Chassis.Body, (min.X + max.X - Chassis.Measure(Chassis.Body, words).X) / 2, y, P.PageMuted, words);
            y += line;
        }
    }
}
