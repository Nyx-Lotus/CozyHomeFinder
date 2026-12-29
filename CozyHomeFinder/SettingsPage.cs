using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace CozyHomeFinder;

/// <summary>The Settings page: panels in two columns, or below each other when the window is narrow.</summary>
public sealed partial class MainWindow
{
    private void DrawSettingsPage()
    {
        var gap = 8 * S; var start = ImGui.GetCursorScreenPos(); var room = ImGui.GetContentRegionAvail().X;
        var two = room >= 740 * S; var width = two ? MathF.Floor((room - gap) / 2) : room;
        float Column(float x, float y, params (string Title, Action Content)[] panels)
        {
            foreach (var (title, content) in panels) { ImGui.SetCursorScreenPos(new(x, y)); Chassis.Box(title, width, content); y = ImGui.GetItemRectMax().Y + gap; }
            return y;
        }
        var end = Column(start.X, start.Y, ("Go button", DrawGoSettings), ("Look", DrawLookSettings));
        var right = two ? new Vector2(start.X + width + gap, start.Y) : new Vector2(start.X, end);
        end = Math.Max(end, Column(right.X, right.Y, ("Lottery period", DrawPeriodSettings), ("Ward map", DrawMapSettings), ("Where the plots come from", DrawSource)));
        ImGui.SetCursorScreenPos(new(start.X, end - gap)); ImGui.Dummy(Vector2.Zero);
    }

    private void DrawGoSettings()
    {
        Chassis.SettingToggle("Group travel", "Go also posts the plot in a channel. Others with group travel on go too, and plots they post there take you.",
            Config.GroupTravel, on => { Config.GroupTravel = on; Config.Save(); });
        ImGui.BeginDisabled(!Config.GroupTravel);
        Chassis.SettingCombo("Channel", "", Math.Max(0, Array.FindIndex(GroupTravel.Channels, c => c.Command == Config.GroupChannel)),
            GroupTravel.Channels.Select(c => c.Name).ToArray(), i => { Config.GroupChannel = GroupTravel.Channels[i].Command; Config.Save(); });
        ImGui.EndDisabled();
        var example = new OpenPlot { DistrictId = 979, WardNumber = 4, PlotNumber = 11, Size = 0 };
        Well(Config.GroupTravel ? "Go travels you and posts" : "Go runs", Config.GroupTravel ? plugin.Group.ShareLine(example) : plugin.LifestreamLine(example));
    }

    /// <summary>A line of what will be sent, in a sunken box.</summary>
    private static void Well(string label, string text)
    {
        ImGui.Dummy(new Vector2(0, 1));
        Chassis.Hint(label);
        var min = ImGui.GetCursorScreenPos() - new Vector2(0, 3 * S); var width = ImGui.GetContentRegionAvail().X; var pad = new Vector2(9, 6) * S;
        var wrapped = TextWrap.Wrap(text, width - pad.X * 2, x => Chassis.Measure(Chassis.Small, x).X); var size = new Vector2(width, Chassis.Measure(Chassis.Small, wrapped).Y + pad.Y * 2);
        var d = ImGui.GetWindowDrawList();
        d.AddRectFilled(min, min + size, U(P.Well), Chassis.Corner * S);
        if (!P.Flat) d.AddRect(min, min + size, U(P.Line), Chassis.Corner * S);
        using (Chassis.In(Chassis.Small)) d.AddText(min + pad, U(P.Text), wrapped);
        ImGui.SetCursorScreenPos(min); ImGui.Dummy(size + new Vector2(0, 2 * S));
    }

    private void DrawLookSettings()
    {
        // A button per theme, with its two colours.
        var d = ImGui.GetWindowDrawList(); var start = ImGui.GetCursorScreenPos() + new Vector2(0, 8 * S); var right = start.X + ImGui.GetContentRegionAvail().X; var at = start;
        foreach (var theme in Palette.All)
        {
            var on = theme.Name == P.Name; var size = new Vector2(Chassis.Measure(Chassis.Body, theme.Name).X + 34 * S, 27 * S);
            if (at.X > start.X && at.X + size.X > right) at = new(start.X, at.Y + 32 * S);
            ImGui.SetCursorScreenPos(at);
            if (ImGui.InvisibleButton($"##theme{theme.Name}", size)) { Config.ThemeName = theme.Name; Config.Save(); }
            var over = ImGui.IsItemHovered(); var center = at + new Vector2(14, 13.5f) * S;
            if (over) { d.AddRectFilled(at, at + size, U(P.Field), Chassis.Corner * S); ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); }
            d.AddRect(at, at + size, U(on ? P.Accent : ImGui.IsItemFocused() && ImGui.GetIO().NavVisible ? P.Text : P.Line), Chassis.Corner * S, ImDrawFlags.None, on ? 1.5f * S : 1);
            foreach (var (color, from) in new[] { (theme.GlowA, 0.75f), (theme.GlowB, 1.75f) }) { d.PathArcTo(center, 7 * S, MathF.PI * from, MathF.PI * (from + 1), 14); d.PathFillConvex(U(color)); }
            Chassis.DrawText(d, Chassis.Body, at.X + 26 * S, center.Y, on || over ? P.Text : P.Muted, theme.Name);
            at.X += size.X + 6 * S;
        }
        ImGui.SetCursorScreenPos(new(start.X, at.Y + 31 * S)); ImGui.Dummy(Vector2.Zero);
        // Charcoal is always plain.
        if (P.Name != Palette.Charcoal.Name)
            Chassis.SettingToggle("Plain", "The same colours without glows, see-through tables or outlines.", !Config.ThemeEffects, on => { Config.ThemeEffects = !on; Config.Save(); });
        Chassis.SettingToggle("Reduce motion", "", Config.ReduceMotion, on => { Config.ReduceMotion = on; Config.Save(); });
    }

    private void DrawPeriodSettings() => Tiles(
        ("Seal", "A seal whose ring drains as the period runs out", Config.PhaseStyle == PhaseStyle.Seal, PreviewSeal, () => Config.PhaseStyle = PhaseStyle.Seal),
        ("Cycle bar", "The whole nine days, with a marker for now", Config.PhaseStyle == PhaseStyle.CycleBar, PreviewBar, () => Config.PhaseStyle = PhaseStyle.CycleBar),
        ("Calendar", "The nine days in a row, so you can see which weekday it changes", Config.PhaseStyle == PhaseStyle.Calendar, PreviewCalendar, () => Config.PhaseStyle = PhaseStyle.Calendar));

    private void DrawMapSettings()
    {
        Tiles(("On the left", "The map on the left of the list", Config.MapOnLeft, o => PreviewLayout(o, true), () => Config.MapOnLeft = true),
            ("On the right", "The map on the right of the list", !Config.MapOnLeft, o => PreviewLayout(o, false), () => Config.MapOnLeft = false));
        Chassis.Hint("Drag the handle between the list and the map to resize it.");
        ImGui.Dummy(new Vector2(0, 1));
    }

    private static void DrawSource()
    {
        ImGui.Dummy(new Vector2(0, 1));
        Chassis.Hint("PaissaDB, which players fill in by browsing ward lists with the PaissaHouse plugin. \"Last seen\" is when someone last looked at that ward.");
        ImGui.Dummy(new Vector2(0, 1));
    }

    // ───────────────────────────── picture tiles ─────────────────────────────

    /// <summary>Choices between looks, each with a small picture of what you'd get and its name under it.</summary>
    private void Tiles(params (string Name, string Tip, bool On, Action<Vector2> Preview, Action Choose)[] tiles)
    {
        var d = ImGui.GetWindowDrawList(); var gap = 8 * S; var start = ImGui.GetCursorScreenPos() + new Vector2(0, 8 * S);
        var size = new Vector2(MathF.Floor((ImGui.GetContentRegionAvail().X - gap * (tiles.Length - 1)) / tiles.Length), 92 * S);
        for (var i = 0; i < tiles.Length; i++)
        {
            var (name, tip, on, preview, choose) = tiles[i]; var min = start + new Vector2((size.X + gap) * i, 0); var max = min + size;
            ImGui.SetCursorScreenPos(min);
            if (ImGui.InvisibleButton($"##tile{name}", size)) { choose(); Config.Save(); }
            var over = ImGui.IsItemHovered(); var focused = ImGui.IsItemFocused() && ImGui.GetIO().NavVisible;
            if (over) { ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); Chassis.Tip(tip); }
            d.AddRectFilled(min, max, U(over ? P.Field : Look.Mix(P.Base, P.Surface, 0.45f)), Chassis.Corner * S);
            d.AddRect(min, max, U(on ? P.Accent : focused ? P.Text : P.Line), Chassis.Corner * S, ImDrawFlags.None, on ? 1.5f * S : 1);
            d.PushClipRect(min, max, true);
            preview(new(min.X + (size.X - 100 * S) / 2, min.Y + 8 * S)); // the pictures are 100 by 58
            Chassis.DrawText(d, Chassis.Small, min.X + (size.X - Chassis.Measure(Chassis.Small, name).X) / 2, max.Y - 13 * S, on || over ? P.Text : P.Muted, name);
            d.PopClipRect();
        }
        ImGui.SetCursorScreenPos(start); ImGui.Dummy(size with { X = 1 } + new Vector2(0, 3 * S));
    }

    private static void Rect(Vector2 origin, float x, float y, float wide, float tall, Vector4 color, float round = 2)
        => ImGui.GetWindowDrawList().AddRectFilled(origin + new Vector2(x, y) * S, origin + new Vector2(x + wide, y + tall) * S, U(color), round * S);

    private static void PreviewSeal(Vector2 o)
    {
        var d = ImGui.GetWindowDrawList(); var center = o + new Vector2(24, 29) * S;
        d.AddCircle(center, 11 * S, U(P.Line), 32, 3 * S);
        d.PathArcTo(center, 11 * S, -MathF.PI / 2, MathF.PI * 0.54f, 32); d.PathStroke(U(P.Accent), ImDrawFlags.None, 3 * S);
        Rect(o, 43, 21, 44, 6, P.Text); Rect(o, 43, 32, 32, 5, P.Muted);
    }
    private static void PreviewBar(Vector2 o)
    {
        Rect(o, 6, 17, 28, 5, P.Accent); Rect(o, 74, 17, 20, 5, P.Muted);
        Rect(o, 6, 29, 47, 8, P.Line); Rect(o, 6, 29, 26, 8, P.Accent); Rect(o, 56, 29, 38, 8, P.Line); Rect(o, 31, 25, 2.5f, 16, P.Text, 1);
    }
    private static void PreviewCalendar(Vector2 o)
    {
        var d = ImGui.GetWindowDrawList();
        for (var i = 0; i < 9; i++)
        {
            var center = o + new Vector2(10 + i * 10, 31) * S; var color = i < 5 ? P.Accent : P.Live;
            if (i < 3) d.AddCircleFilled(center, 3.7f * S, U(color), 16); else d.AddCircle(center, 3.7f * S, U(color), 16, 1 * S);
            Rect(o, 8 + i * 10, 20, 4, 3, i == 2 ? P.Text : P.Muted, 1);
        }
    }
    /// <summary>A tiny window with the map on one side.</summary>
    private static void PreviewLayout(Vector2 o, bool left)
    {
        var d = ImGui.GetWindowDrawList();
        Rect(o, 6, 5, 88, 48, P.Base, 4); Rect(o, 6, 5, 88, 8, P.Rail, 3); d.AddRect(o + new Vector2(6, 5) * S, o + new Vector2(94, 53) * S, U(P.Line), 4 * S);
        var map = left ? 10 : 60;
        Rect(o, map, 17, 30, 32, P.Field);
        d.AddCircleFilled(o + new Vector2(map + 11, 28) * S, 2.5f * S, U(Look.SizeColor(1)), 12); d.AddCircleFilled(o + new Vector2(map + 21, 38) * S, 2.5f * S, U(Look.SizeColor(0)), 12);
        for (var i = 0; i < 4; i++) { Rect(o, left ? 45 : 10, 19 + i * 8, 28, 3, P.Muted, 1); Rect(o, left ? 82 : 48, 18 + i * 8, 7, 5, P.Accent, 1.5f); }
    }
}
