using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// Draws the controls in the active <see cref="Palette"/>'s colours: thin outlines, small corners, and one even colour each. ImGui
/// keeps the clicking, focus and keyboard, this only paints. What's behind them is in <see cref="Backdrop"/>. Sizes are for a scale of 1 and get multiplied by Dalamud's font scale.
/// </summary>
internal static class Chassis
{
    public const float ButtonHeight = 28, Corner = 6;
    public static Palette P { get; private set; } = Palette.Nyx;
    /// <summary>Text, the same in bold, smaller text (tables, buttons, hints), that in bold, a list's name, the big total, and icons.</summary>
    public static ImFontPtr Body, Strong, Small, SmallStrong, Title, Figure, Icons;

    private static bool reduce;
    public static bool Reduce => reduce;
    private static float S => ImGuiHelpers.GlobalScale;
    private static uint C(Vector4 c) => ImGui.GetColorU32(c);
    private static uint C(Vector4 c, float alpha) => ImGui.GetColorU32(c with { W = c.W * alpha });
    private static Vector4 Mix(Vector4 a, Vector4 b, float much) => Vector4.Lerp(a, b, much);
    private static Vector2 Round(Vector2 v) => new(MathF.Round(v.X), MathF.Round(v.Y));

    // How far each control is into its hover and its on/off change, so those ease instead of jumping.
    private sealed class Motion { public float Hover, On; public bool Seen; public int Frame; }
    private static readonly Dictionary<uint, Motion> states = [];

    public static void BeginFrame(Palette palette, bool reduceMotion)
    {
        P = palette; reduce = reduceMotion;
        var frame = ImGui.GetFrameCount();
        if (frame % 600 == 0)
            foreach (var id in states.Where(x => frame - x.Value.Frame > 600).Select(x => x.Key).ToArray()) states.Remove(id);
    }
    private static Motion Animate(uint id, bool hovered, bool on = false)
    {
        if (!states.TryGetValue(id, out var s)) states[id] = s = new();
        if (!s.Seen) { s.On = on ? 1 : 0; s.Seen = true; }
        s.Frame = ImGui.GetFrameCount();
        var step = reduce ? 1 : 1 - MathF.Exp(-18 * Math.Min(ImGui.GetIO().DeltaTime, 0.1f));
        s.Hover += ((hovered ? 1 : 0) - s.Hover) * step;
        s.On += ((on ? 1 : 0) - s.On) * step;
        return s;
    }
    private static string Caption(string label) { var end = label.IndexOf("##", StringComparison.Ordinal); return end < 0 ? label : label[..end]; }
    private static bool Faded => ImGui.GetStyle().Alpha < 0.99f; // inside BeginDisabled
    private static void FocusRing(Vector2 min, Vector2 max)
    {
        // For keyboard and gamepad. A mouse click focuses the control too, and shouldn't leave a ring behind.
        if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible)
            ImGui.GetWindowDrawList().AddRect(min - new Vector2(2) * S, max + new Vector2(2) * S, C(P.Accent, 0.8f), (Corner + 2) * S, ImDrawFlags.None, 1.5f * S);
    }

    // ───────────────────────────── text ─────────────────────────────
    public readonly struct FontScope : IDisposable { public void Dispose() => ImGui.PopFont(); }
    /// <summary>Uses a font until it's disposed: <c>using (Chassis.In(Chassis.Small)) …</c></summary>
    public static FontScope In(ImFontPtr font) { ImGui.PushFont(font); return default; }
    public static Vector2 Measure(ImFontPtr font, string text) { using (In(font)) return ImGui.CalcTextSize(text); }

    /// <summary>Draws text at a place, its height centred on <paramref name="centerY"/>, in a colour that can be read (<see cref="Palette.Ink"/>). Returns where it ends.</summary>
    public static float DrawText(ImDrawListPtr d, ImFontPtr font, float x, float centerY, Vector4 color, string text)
    {
        using (In(font))
        {
            var size = ImGui.CalcTextSize(text);
            d.AddText(Round(new(x, centerY - size.Y / 2)), C(P.Ink(color)), text);
            return x + size.X;
        }
    }
    /// <summary>Draws an icon with its middle on a point.</summary>
    public static void DrawIcon(ImDrawListPtr d, Vector2 center, float size, Vector4 color, string icon)
    {
        if (Icons.IsNull || icon.Length == 0) return;
        var wide = Measure(Icons, icon) * (size / Icons.FontSize);
        d.AddText(Icons, size, Round(center - wide / 2), C(color), icon);
    }
    /// <summary>Grey text in the small font, wrapped to the space there is.</summary>
    public static void Hint(string text, Vector4? color = null)
    {
        using (In(Small))
        {
            ImGui.PushStyleColor(ImGuiCol.Text, P.Ink(color ?? P.Muted)); ImGui.PushTextWrapPos();
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos(); ImGui.PopStyleColor();
        }
    }
    /// <summary>The heading of a pop-up.</summary>
    public static void Heading(string text, string help = "")
    {
        using (In(Strong)) ImGui.TextUnformatted(text);
        Help(help);
    }
    public static float LinkWidth(string label) => Measure(Small, Caption(label)).X + (P.PinkOnTeal ? 16 * S : 0);
    /// <summary>Words that can be clicked, in the accent colour (a small button on Miku). As tall as its text either way, so it fits in a line.</summary>
    public static bool Link(string label)
    {
        using var small = In(Small);
        var text = Caption(label);
        var clicked = ImGui.InvisibleButton(label, new Vector2(LinkWidth(label), ImGui.CalcTextSize(text).Y));
        var hovered = ImGui.IsItemHovered(); var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList();
        if (P.PinkOnTeal)
        {
            var edge = new Vector2(0, 2 * S);
            d.AddRectFilled(min - edge, max + edge, C(hovered ? P.Chosen : P.Field), 5 * S); d.AddRect(min - edge, max + edge, C(P.Line), 5 * S);
            d.AddText(Round(min + new Vector2(8 * S, 0)), C(P.Text), text);
        }
        else
        {
            d.AddText(Round(min), C(P.Accent), text);
            if (hovered) d.AddLine(new(min.X, max.Y), max, C(P.Accent));
        }
        if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        FocusRing(min, max);
        return clicked;
    }

    // ───────────────────────────── tooltips ─────────────────────────────
    private static (string Text, float Width, float Size, string Wrapped) lastTip = ("", 0, 0, "");
    /// <summary>
    /// The tooltip every page uses, wrapped to a readable width. ImGui's SetTooltip never wraps, so long ones ran off the screen.
    /// The wrapped text is kept while the same tooltip stays up, instead of being measured again every frame.
    /// </summary>
    public static void Tip(string text)
    {
        if (text.Length == 0) return;
        using (In(Body))
        {
            var width = 380 * S; var size = ImGui.GetFontSize();
            if (lastTip.Text != text || lastTip.Width != width || lastTip.Size != size)
                lastTip = (text, width, size, TextWrap.Wrap(text, width, x => ImGui.CalcTextSize(x).X));
            ImGui.SetTooltip(lastTip.Wrapped);
        }
    }
    /// <summary>A small "?" after the last item, for the exceptions a setting's hint leaves out.</summary>
    public static void Help(string text)
    {
        if (text.Length == 0) return;
        var height = ImGui.GetItemRectSize().Y;
        ImGui.SameLine(0, 6 * S);
        var r = 7.5f * S; var center = ImGui.GetCursorScreenPos() + new Vector2(r, height / 2);
        ImGui.Dummy(new Vector2(r * 2, height));
        var over = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        var d = ImGui.GetWindowDrawList(); var ink = over ? P.Accent : P.Muted; var font = 12.5f * S;
        d.AddCircle(center, r, C(ink, over ? 1f : 0.7f), 20, 1.1f * S);
        var mark = Measure(Small, "?") * (font / Small.FontSize);
        d.AddText(Small, font, Round(center - mark / 2), C(ink), "?");
        if (over) Tip(text);
    }

    // ───────────────────────────── controls ─────────────────────────────
    public static float ButtonWidth(string label, string icon = "")
        => Measure(Small, Caption(label)).X + (Caption(label).Length > 0 ? 24 : 16) * S + (icon.Length > 0 ? (Caption(label).Length > 0 ? 20 : 14) * S : 0);

    /// <summary>A button. A <paramref name="width"/> of 0 fits the words, -1 fills the line. The bright style is only used when it can be clicked.</summary>
    public static bool Button(string label, float width = 0, bool primary = false, string icon = "", float height = ButtonHeight, bool on = false)
    {
        var text = Caption(label);
        var size = new Vector2(width == 0 ? ButtonWidth(label, icon) : width < 0 ? Math.Max(1, ImGui.GetContentRegionAvail().X) : width, height * S);
        var clicked = ImGui.InvisibleButton(label, size); var faded = Faded;
        var hovered = ImGui.IsItemHovered(); var held = ImGui.IsItemActive() && hovered;
        var s = Animate(ImGui.GetID(label), hovered && !faded);
        var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList(); var r = Corner * S;
        var bright = primary && !faded;
        // A flat theme's buttons have no outline, so on a tinted panel they're lighter to stand out.
        var plain = P.Flat && tinted ? P.Chosen : P.Field;
        var fill = bright ? Mix(P.Accent, Vector4.One, 0.16f * s.Hover) : on ? Mix(plain, P.Accent, 0.28f) : Mix(plain, P.Text, 0.10f * s.Hover);
        if (held) fill = Mix(fill, P.Base, 0.18f);
        d.AddRectFilled(min, max, C(fill), r);
        if (!P.Flat) d.AddRect(min, max, bright ? C(Vector4.One, 0.16f) : C(P.Line), r);
        FocusRing(min, max);
        var ink = bright ? P.AccentInk : P.Text; var font = height > ButtonHeight ? Body : Small; var middle = (min.Y + max.Y) / 2;
        var wide = Measure(font, text).X; var iconRoom = icon.Length == 0 ? 0 : text.Length > 0 ? 20 * S : 14 * S;
        var x = min.X + (size.X - wide - iconRoom) / 2;
        if (icon.Length > 0) DrawIcon(d, new(x + 7 * S, middle), 13 * S, ink, icon);
        d.PushClipRect(min, max, true); DrawText(d, font, x + iconRoom, middle, ink, text); d.PopClipRect();
        return clicked && !faded;
    }

    // Measured in bold, so a tab doesn't change size when you open it.
    public static float TabWidth(string label) => Measure(Strong, Caption(label)).X + 42 * S;
    /// <summary>A page in the strip at the top. The strip itself is already drawn around the open one (<see cref="Backdrop.Bar"/>).</summary>
    public static bool Tab(string label, string icon, bool selected)
    {
        var text = Caption(label); var size = new Vector2(TabWidth(label), 30 * S);
        var clicked = ImGui.InvisibleButton(label, size); var s = Animate(ImGui.GetID(label), ImGui.IsItemHovered(), selected);
        var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList(); var middle = (min.Y + max.Y) / 2;
        if (!selected && s.Hover > 0.01f) d.AddRectFilled(min, max, C(P.Field, 0.6f * s.Hover), Corner * S);
        FocusRing(min, max);
        var ink = Mix(P.Muted, P.Text, Math.Max(s.On, s.Hover));
        DrawIcon(d, new(min.X + 18 * S, middle), 14 * S, selected ? P.Accent : ink, icon);
        DrawText(d, selected ? Strong : Body, min.X + 32 * S, middle, ink, text);
        return clicked;
    }

    public const float PanelTabHeight = 34;
    public static float PanelTabWidth(string name) => Measure(Strong, name).X + 24 * S;
    /// <summary>
    /// A tab standing on a panel or table whose top is at <paramref name="bottom"/>. The open one is a little taller and has the
    /// panel's colours; the others are only their words until the mouse is on them. Draw the panel (<see cref="Backdrop.Glass"/>) with
    /// the <paramref name="open"/> one, so the line runs around both.
    /// </summary>
    public static bool PanelTab(string id, string name, float x, float bottom, bool selected, bool header, ref Backdrop.TabShape? open)
    {
        var min = new Vector2(x, bottom - (selected ? PanelTabHeight : 31) * S); var max = new Vector2(x + PanelTabWidth(name), bottom); var d = ImGui.GetWindowDrawList();
        ImGui.SetCursorScreenPos(min);
        var clicked = ImGui.InvisibleButton(id, max - min); var hovered = ImGui.IsItemHovered();
        if (selected) { var shape = Backdrop.TabShape.Of(min.X, max.X, min.Y, bottom); Backdrop.FillTab(d, shape, header); open = shape; }
        else if (hovered) d.AddRectFilled(min, max, C(P.Field, 0.45f), 7 * S, ImDrawFlags.RoundCornersTop);
        FocusRing(min, max);
        var font = selected ? Strong : Body;
        DrawText(d, font, (min.X + max.X - Measure(font, name).X) / 2, bottom - 15.5f * S, selected || hovered ? P.Text : P.PageMuted, name);
        return clicked;
    }

    public static float FilterWidth(string label, string count, bool icon) => Measure(SmallStrong, Caption(label)).X + (icon ? 32 : 16) * S + (count.Length > 0 ? Measure(Small, count).X + 18 * S : 0);
    /// <summary>One of the filters above the items: an icon, a name, and how many in a small bubble.</summary>
    public static bool Filter(string label, string count, string icon, bool selected)
    {
        var text = Caption(label); var size = new Vector2(FilterWidth(label, count, icon.Length > 0), ButtonHeight * S);
        var clicked = ImGui.InvisibleButton(label, size); var s = Animate(ImGui.GetID(label), ImGui.IsItemHovered(), selected);
        var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList(); var middle = (min.Y + max.Y) / 2;
        if (selected) d.AddRectFilled(min, max, C(P.Chosen), Corner * S); else if (s.Hover > 0.01f) d.AddRectFilled(min, max, C(P.Field, 0.6f * s.Hover), Corner * S);
        FocusRing(min, max);
        var ink = Mix(P.Muted, P.Text, Math.Max(s.On, s.Hover)); var x = min.X + 8 * S;
        if (icon.Length > 0) { DrawIcon(d, new(x + 7 * S, middle), 12.5f * S, ink, icon); x += 18 * S; }
        x = DrawText(d, selected ? SmallStrong : Small, x, middle, ink, text);
        if (count.Length > 0)
        {
            var wide = Measure(Small, count).X + 12 * S; var left = x + 6 * S;
            d.AddRectFilled(new(left, middle - 9 * S), new(left + wide, middle + 9 * S), C(P.Text, 0.17f), 9 * S);
            DrawText(d, Small, left + 6 * S, middle, P.Text, count);
        }
        if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        return clicked;
    }

    /// <summary>A row of choices in one frame, the chosen one as a filled box. Returns true when another was clicked.</summary>
    public static bool Segments(string id, ref int selected, params string[] names)
    {
        ImGui.PushID(id);
        var d = ImGui.GetWindowDrawList(); var height = ButtonHeight * S;
        // Measured in bold, so nothing moves when another one is chosen. Closer together when there's little room.
        var words = names.Select(x => Measure(Strong, x).X).ToArray(); var pad = 13f; var room = ImGui.GetContentRegionAvail().X;
        while (pad > 6 && words.Sum() + names.Length * pad * 2 * S > room) pad--;
        var widths = words.Select(x => x + pad * 2 * S).ToArray();
        var min = ImGui.GetCursorScreenPos(); var max = min + new Vector2(widths.Sum(), height); var changed = false;
        d.AddRectFilled(min, max, C(P.Well), Corner * S); if (!P.Flat) d.AddRect(min, max, C(P.Line), Corner * S);
        var x = min.X;
        for (var i = 0; i < names.Length; i++)
        {
            ImGui.SetCursorScreenPos(new(x, min.Y));
            if (ImGui.InvisibleButton($"##{i}", new(widths[i], height)) && selected != i) { selected = i; changed = true; }
            var s = Animate(ImGui.GetID($"##{i}"), ImGui.IsItemHovered(), selected == i);
            if (s.On > 0.01f) d.AddRectFilled(new(x, min.Y), new(x + widths[i], max.Y), C(P.Chosen, s.On), Corner * S);
            FocusRing(new(x, min.Y), new(x + widths[i], max.Y));
            var font = selected == i ? Strong : Body;
            DrawText(d, font, x + (widths[i] - Measure(font, names[i]).X) / 2, min.Y + height / 2, Mix(P.Muted, P.Text, Math.Max(s.On, s.Hover)), names[i]);
            x += widths[i];
        }
        ImGui.PopID();
        ImGui.SetCursorScreenPos(min); ImGui.Dummy(max - min);
        return changed;
    }

    /// <summary>A tick box with its name. True when it was just clicked.</summary>
    public static bool Check(string label, ref bool on)
    {
        var text = Caption(label); var tall = 24 * S;
        var clicked = ImGui.InvisibleButton(label, new Vector2(22 * S + ImGui.CalcTextSize(text).X, tall));
        if (clicked) on = !on;
        var over = ImGui.IsItemHovered(); var min = ImGui.GetItemRectMin(); var d = ImGui.GetWindowDrawList(); var y = min.Y + tall / 2;
        var box = Round(new(min.X, y - 7.5f * S)); var end = box + new Vector2(15 * S);
        d.AddRectFilled(box, end, C(on ? P.Accent : P.Well), 3 * S);
        if (on) DrawIcon(d, (box + end) / 2, 10 * S, P.AccentInk, "\uf00c"); else d.AddRect(box, end, C(Mix(P.Line, P.Muted, over ? 1 : 0.5f)), 3 * S);
        FocusRing(min, ImGui.GetItemRectMax());
        DrawText(d, ImGui.GetFont(), min.X + 22 * S, y, on || over ? P.Text : P.Muted, text);
        return clicked;
    }

    /// <summary>An on/off switch (a round one on a flat theme), with its name after it if the label has one.</summary>
    public static bool Toggle(string label, ref bool value)
    {
        var text = Caption(label); var track = new Vector2(34, 19) * S;
        var size = new Vector2(track.X + (text.Length > 0 ? 9 * S + ImGui.CalcTextSize(text).X : 0), Math.Max(track.Y, ImGui.GetFrameHeight()));
        var changed = ImGui.InvisibleButton(label, size);
        if (changed) value = !value;
        var s = Animate(ImGui.GetID(label), ImGui.IsItemHovered(), value); var d = ImGui.GetWindowDrawList();
        var min = Round(ImGui.GetItemRectMin() + new Vector2(0, (size.Y - track.Y) / 2)); var max = min + track; var r = (P.Flat ? 9.5f : 5) * S;
        d.AddRectFilled(min, max, C(Mix(P.Well, P.Accent, s.On)), r);
        if (!P.Flat || s.Hover > 0.01f && !value) d.AddRect(min, max, C(Mix(Mix(P.Line, P.Muted, s.Hover), P.Accent, s.On)), r);
        var knob = min + new Vector2(2 + 15 * s.On, 2) * S; var end = knob + new Vector2(15) * S;
        d.AddRectFilled(knob, end, C(Mix(Mix(P.Field, P.Muted, 0.6f), P.Flat ? P.Base : Vector4.One with { W = 0.95f }, s.On)), (P.Flat ? 7.5f : 4) * S);
        FocusRing(min, max);
        if (text.Length > 0) DrawText(d, ImGui.GetFont(), max.X + 9 * S, ImGui.GetItemRectMin().Y + size.Y / 2, P.Text, text);
        return changed;
    }

    public static bool Combo(string id, ref int selected, string[] options, float width)
    {
        selected = Math.Clamp(selected, 0, options.Length - 1); var changed = false;
        ImGui.SetNextItemWidth(width);
        if (!ImGui.BeginCombo(id, options[selected])) return false;
        for (var i = 0; i < options.Length; i++)
        {
            if (ImGui.Selectable(options[i], selected == i)) { selected = i; changed = true; }
            if (selected == i) ImGui.SetItemDefaultFocus();
        }
        ImGui.EndCombo();
        return changed;
    }

    public static float TagWidth(string text, bool caret = false) => Measure(Small, text).X + (caret ? 29 : 16) * S;
    /// <summary>A small outlined label in a colour. With <paramref name="caret"/> it has a triangle, for one that opens a menu.</summary>
    public static void Tag(string text, Vector4 color, bool caret = false)
    {
        var size = new Vector2(TagWidth(text, caret), 20 * S);
        ImGui.Dummy(size);
        var hovered = caret && ImGui.IsItemHovered(); var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList();
        if (hovered) d.AddRectFilled(min, max, C(color, 0.16f), size.Y / 2);
        d.AddRect(min, max, C(color, hovered ? 0.9f : 0.5f), size.Y / 2);
        DrawText(d, Small, min.X + 8 * S, (min.Y + max.Y) / 2, color, text);
        if (caret) Caret(new(max.X - 12 * S, (min.Y + max.Y) / 2), P.Ink(color));
    }
    /// <summary>A name in a tinted pill, its colour in the dot and the edge.</summary>
    public static void Pill(string text, Vector4 color, Vector4 ink)
    {
        ImGui.Dummy(new Vector2(Measure(Small, text).X + 32 * S, 22 * S));
        var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax(); var d = ImGui.GetWindowDrawList(); var middle = (min.Y + max.Y) / 2;
        d.AddRectFilled(min, max, C(color, 0.14f), 11 * S); d.AddRect(min, max, C(color, 0.48f), 11 * S);
        d.AddCircleFilled(new(min.X + 13 * S, middle), 3.2f * S, C(color), 16);
        DrawText(d, Small, min.X + 22 * S, middle, ink, text);
    }
    public static void Caret(Vector2 center, Vector4 color, bool right = false)
    {
        var d = ImGui.GetWindowDrawList();
        if (right) d.AddTriangleFilled(center + new Vector2(-2, -4) * S, center + new Vector2(-2, 4) * S, center + new Vector2(3, 0) * S, C(color));
        else d.AddTriangleFilled(center + new Vector2(-4, -2) * S, center + new Vector2(4, -2) * S, center + new Vector2(0, 3) * S, C(color));
    }

    public static void Meter(float fraction, Vector4 color)
    {
        var width = ImGui.GetContentRegionAvail().X; var height = 8 * S; var min = ImGui.GetCursorScreenPos(); var d = ImGui.GetWindowDrawList();
        fraction = Math.Clamp(fraction, 0, 1);
        d.AddRectFilled(min, min + new Vector2(width, height), C(P.Line), height / 2);
        if (fraction > 0) d.AddRectFilled(min, min + new Vector2(Math.Max(height, width * fraction), height), C(color), height / 2);
        ImGui.Dummy(new(width, height));
    }
    /// <summary>A dot that breathes, for something that's going on.</summary>
    public static void Pulse(ImDrawListPtr d, Vector2 center, Vector4 color)
    {
        var wave = reduce ? 1 : 0.5f + 0.5f * MathF.Sin((float)(ImGui.GetTime() % 1000) * 2.4f);
        d.AddCircleFilled(center, (3.5f + 3 * wave) * S, C(color, 0.25f * (1 - wave)), 20);
        d.AddCircleFilled(center, 3.5f * S, C(color), 16);
    }

    // ───────────────────────────── panels ─────────────────────────────
    private static bool tinted; // drawing in a tinted panel
    // A child window can't size itself to what's in it, so each panel is as tall as its content was last frame.
    private static readonly Dictionary<uint, float> heights = [];

    /// <summary>A panel with a heading strip. The settings in it draw their own lines (see <see cref="SettingRow"/>).</summary>
    public static void Box(string title, float width, Action content)
    {
        var head = 30 * S; var side = 12 * S; var d = ImGui.GetWindowDrawList(); var r = 7 * S;
        var id = ImGui.GetID(title); var min = ImGui.GetCursorScreenPos(); var max = min + new Vector2(width, heights.GetValueOrDefault(id, 160 * S));
        d.AddRectFilled(min, max, C(P.Surface, 0.9f), r);
        d.AddRectFilled(min, new(max.X, min.Y + head), C(P.HeaderBar), r, ImDrawFlags.RoundCornersTop);
        d.AddLine(new(min.X, min.Y + head), new(max.X, min.Y + head), C(P.HeaderLine));
        if (!P.Flat) d.AddRect(min, max, C(P.Line, 0.9f), r);
        DrawText(d, Strong, min.X + side, min.Y + head / 2, P.Text, title);
        Inside(title, id, min + new Vector2(side, head + S), max - new Vector2(side, 0), head + 4 * S + ImGui.GetStyle().ItemSpacing.Y, content);
        ImGui.SetCursorScreenPos(min); ImGui.Dummy(max - min);
    }
    /// <summary>A panel in a colour, for the job: what it's doing decides the colour.</summary>
    public static void Tinted(string name, Vector4 color, Action content)
    {
        var pad = new Vector2(10, 7) * S; var d = ImGui.GetWindowDrawList();
        var id = ImGui.GetID(name); var min = ImGui.GetCursorScreenPos(); var max = min + new Vector2(ImGui.GetContentRegionAvail().X, heights.GetValueOrDefault(id, 44 * S));
        // Solid, so the glows behind the window don't shine through what it asks you.
        d.AddRectFilled(min, max, C(Mix(P.Surface, color, 0.10f)), Corner * S);
        if (!P.Flat) d.AddRect(min, max, C(color, 0.45f), Corner * S);
        tinted = true; Inside(name, id, min + pad, max - pad with { Y = 0 }, pad.Y * 2, content); tinted = false;
        ImGui.SetCursorScreenPos(min); ImGui.Dummy(max - min);
    }
    private static void Inside(string name, uint id, Vector2 min, Vector2 max, float extra, Action content)
    {
        ImGui.SetCursorScreenPos(min); lineAbove = false;
        ImGui.BeginChild(name, Vector2.Max(max - min, Vector2.One), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground);
        content();
        // The cursor is one spacing below the last thing drawn.
        heights[id] = MathF.Ceiling(ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y + extra);
        ImGui.EndChild();
    }

    // ───────────────────────────── settings ─────────────────────────────
    private static bool lineAbove; // the first row of a panel has no line over it
    /// <summary>
    /// One setting: its name, the control at the right, and an optional grey line under both. <paramref name="hint"/> is the one
    /// fact you need to choose; keep it to one line (about 65 characters). <paramref name="more"/> goes behind a "?", for
    /// exceptions the hint leaves out. Leave both empty when the name says it all.
    /// </summary>
    /// <param name="width">How much room the control takes, at a scale of 1.</param>
    /// <param name="pill">Puts the name in a pill of this colour, for something that has a state.</param>
    public static void SettingRow(string title, string hint, string more, float width, Action control, Vector4? pill = null)
    {
        ImGui.PushID(title);
        var name = Caption(title); var start = ImGui.GetCursorScreenPos(); var room = ImGui.GetContentRegionAvail().X; var frame = ImGui.GetFrameHeight();
        if (lineAbove) ImGui.GetWindowDrawList().AddLine(start, start + new Vector2(room, 0), C(P.Line, 0.7f));
        lineAbove = true;
        var words = Math.Max(60 * S, room - (width + 8) * S - (more.Length > 0 ? 22 * S : 0));
        var tall = pill != null ? 22 * S : ImGui.CalcTextSize(name, false, words).Y; var row = Math.Max(frame, tall) + 7 * S;
        ImGui.SetCursorScreenPos(new(start.X, start.Y + (row - tall) / 2));
        if (pill is { } color) Pill(name, color, color == P.Muted ? P.Muted : P.Text);
        else { ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + words); ImGui.TextUnformatted(name); ImGui.PopTextWrapPos(); }
        Help(more);
        ImGui.SetCursorScreenPos(new(start.X + room - width * S, start.Y + (row - frame) / 2));
        control();
        var bottom = start.Y + row;
        if (hint.Length > 0) { ImGui.SetCursorScreenPos(new(start.X, bottom - 4 * S)); Hint(hint); bottom = ImGui.GetItemRectMax().Y + 5 * S; }
        // Leaves the next row right below, whatever the spacing between items is.
        ImGui.SetCursorScreenPos(new(start.X, bottom - ImGui.GetStyle().ItemSpacing.Y)); ImGui.Dummy(Vector2.Zero);
        ImGui.PopID();
    }
    public static bool SettingToggle(string title, string hint, bool value, Action<bool> set, string more = "")
    {
        var next = value; var changed = false;
        SettingRow(title, hint, more, 34, () => changed = Toggle("##on", ref next));
        if (changed) set(next);
        return changed;
    }
    public static bool SettingCombo(string title, string hint, int value, string[] options, Action<int> set, string more = "", float width = 176)
    {
        var next = value; var changed = false;
        SettingRow(title, hint, more, width, () => changed = Combo("##pick", ref next, options, width * S));
        if (changed) set(next);
        return changed;
    }
    /// <summary>A number with its unit after it.</summary>
    public static bool SettingNumber(string title, string hint, int value, int minimum, int maximum, string unit, Action<int> set, string more = "")
    {
        var next = value; var changed = false;
        SettingRow(title, hint, more, LimitWidth - 41, () => changed = Number("##number", ref next, minimum, maximum, unit));
        if (changed) set(next);
        return changed;
    }
    public const float LimitWidth = 72 + 7 + 54 + 7 + 34;
    /// <summary>A number with its unit and a switch: the number only counts while the switch is on.</summary>
    public static bool Limit(ref bool on, ref int value, int minimum, int maximum, string unit)
    {
        ImGui.BeginDisabled(!on); var changed = Number("##number", ref value, minimum, maximum, unit); ImGui.EndDisabled();
        ImGui.SameLine(0, 7 * S);
        return Toggle("##on", ref on) || changed;
    }
    private static bool Number(string id, ref int value, int minimum, int maximum, string unit)
    {
        var left = ImGui.GetCursorPosX(); var next = value;
        ImGui.SetNextItemWidth(72 * S);
        var changed = ImGui.InputInt(id, ref next, 0, 0);
        // The unit's space is always kept, so the numbers line up down the page.
        ImGui.SameLine(left + 79 * S); ImGui.AlignTextToFramePadding(); ImGui.TextColored(P.Muted, unit);
        ImGui.SameLine(left + 79 * S, 0); ImGui.Dummy(new(54 * S, 1));
        next = Math.Clamp(next, minimum, maximum);
        if (!changed || next == value) return false;
        value = next;
        return true;
    }

    /// <summary>ImGui's own colours, so its inputs, tables, pop-ups and scrollbars match.</summary>
    public static IEnumerable<(ImGuiCol Key, Vector4 Color)> StyleColors()
    {
        var clear = Vector4.Zero; var well = P.Well with { W = 0.94f };
        yield return (ImGuiCol.WindowBg, P.Base);
        yield return (ImGuiCol.ChildBg, clear);
        yield return (ImGuiCol.PopupBg, P.Raised with { W = 0.98f });
        yield return (ImGuiCol.Text, P.Text);
        yield return (ImGuiCol.TextDisabled, P.Muted);
        yield return (ImGuiCol.Border, P.Line);
        yield return (ImGuiCol.FrameBg, well);
        yield return (ImGuiCol.FrameBgHovered, Mix(well, P.Accent, 0.10f) with { W = 0.96f });
        yield return (ImGuiCol.FrameBgActive, Mix(well, P.Accent, 0.18f) with { W = 0.98f });
        yield return (ImGuiCol.TitleBg, P.Base);
        yield return (ImGuiCol.TitleBgActive, P.Rail);
        yield return (ImGuiCol.TitleBgCollapsed, P.Base);
        yield return (ImGuiCol.Button, P.Field);
        yield return (ImGuiCol.ButtonHovered, Mix(P.Field, P.Text, 0.10f));
        yield return (ImGuiCol.ButtonActive, Mix(P.Field, P.Accent, 0.30f));
        yield return (ImGuiCol.Header, P.Accent with { W = 0.16f });
        yield return (ImGuiCol.HeaderHovered, P.Accent with { W = 0.24f });
        yield return (ImGuiCol.HeaderActive, P.Accent with { W = 0.32f });
        yield return (ImGuiCol.CheckMark, P.Accent);
        yield return (ImGuiCol.Separator, P.Line);
        yield return (ImGuiCol.TableHeaderBg, clear);
        yield return (ImGuiCol.TableRowBg, clear);
        yield return (ImGuiCol.TableRowBgAlt, clear);
        yield return (ImGuiCol.TableBorderStrong, P.Line);
        yield return (ImGuiCol.TableBorderLight, P.Line with { W = 0.6f });
        yield return (ImGuiCol.ScrollbarBg, clear);
        yield return (ImGuiCol.ScrollbarGrab, P.Line);
        yield return (ImGuiCol.ScrollbarGrabHovered, Mix(P.Line, P.Accent, 0.4f));
        yield return (ImGuiCol.ScrollbarGrabActive, P.Accent);
        yield return (ImGuiCol.TextSelectedBg, P.Accent with { W = 0.3f });
        yield return (ImGuiCol.ResizeGrip, P.Line with { W = 0.4f });
        yield return (ImGuiCol.ResizeGripHovered, P.Accent with { W = 0.5f });
        yield return (ImGuiCol.ResizeGripActive, P.Accent);
        yield return (ImGuiCol.NavHighlight, P.Accent);
    }
}
