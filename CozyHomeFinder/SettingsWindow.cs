using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

/// <summary>
/// Settings, laid out like CozyMarket's: a themed header with its own close button, then cards of rows, each with the
/// setting's name and description on the left and its control on the right. Choices between looks are picture tiles that
/// preview what you'd get. The window resizes; the body scrolls.
/// </summary>
public sealed class SettingsWindow : Window
{
    private readonly Plugin plugin;

    public SettingsWindow(Plugin plugin) : base("CozyHomeFinder settings###CozyHomeFinderSettings",
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;
        Size = new Vector2(700, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(520, 420), MaximumSize = new Vector2(2000, 3000) };
    }

    public override void PreDraw() => Theme.PushStyle(fullBleed: true);
    public override void PostDraw() => Theme.PopStyle();

    private static float S => Theme.S;

    public override void Draw()
    {
        using var font = Theme.Body.Push();
        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        var pad = 22f * S;
        var headerH = 64f * S;
        var d = ImGui.GetWindowDrawList();

        if (Effects.Enabled)
        {
            Effects.Backdrop(winPos, winPos + winSize, 14f * S);
            d.AddRectFilled(winPos, winPos + new Vector2(winSize.X, headerH), Theme.U(Theme.HeaderBg, 0.72f), 14f * S, ImDrawFlags.RoundCornersTop);
            Effects.LightLine(new Vector2(winPos.X + pad, winPos.Y + headerH), new Vector2(winPos.X + winSize.X - pad, winPos.Y + headerH), 0.9f, 0.05f);
        }
        else
        {
            d.AddRectFilled(winPos, winPos + new Vector2(winSize.X, headerH), Theme.U(Theme.HeaderBg), 14f * S, ImDrawFlags.RoundCornersTop);
            d.AddLine(winPos + new Vector2(0, headerH), winPos + new Vector2(winSize.X, headerH), Theme.U(Theme.Line), S);
        }
        var titleSize = Theme.Measure(Theme.Heading, "Settings");
        Theme.TextAt(Theme.Heading, winPos + new Vector2(pad, (headerH - titleSize.Y) / 2f), Theme.Text, "Settings");
        ImGui.SetCursorScreenPos(winPos + new Vector2(winSize.X - pad - 34 * S, (headerH - 34 * S) / 2f));
        if (Theme.IconButton(FontAwesomeIcon.Times.ToIconString(), "close-settings", "Close")) IsOpen = false;

        // Scrolling body.
        ImGui.SetCursorScreenPos(winPos + new Vector2(pad, headerH + 16 * S));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.BeginChild("##settings-body", new Vector2(winSize.X - pad * 2 + 10 * S, winSize.Y - headerH - 16 * S - 14 * S), false))
        {
            var width = ImGui.GetContentRegionAvail().X - 10 * S; // leave room for the scrollbar
            DrawBody(width);
            ImGui.Dummy(new Vector2(1, 10 * S));
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }

    private void DrawBody(float width)
    {
        var config = plugin.Config;
        var example = new OpenPlot { DistrictId = 979, WardNumber = 4, PlotNumber = 11, Size = 0 };

        Card("Go button", width, inner =>
        {
            Row("Group travel",
                "Go also posts the plot in a channel. Anyone with CozyHomeFinder and group travel on who sees it there travels too, " +
                "and plots others post there take you.", inner, 60, () =>
                {
                    var group = config.GroupTravel;
                    if (Effects.Toggle("##group", ref group)) { config.GroupTravel = group; config.Save(); }
                });

            using (ImRaii.Disabled(!config.GroupTravel))
            {
                Row("Channel", "Where the plot is posted, and where yours are picked up.", inner, 260, () =>
                {
                    var index = Math.Max(0, Array.FindIndex(GroupTravel.Channels, c => c.Command == config.GroupChannel));
                    ImGui.SetNextItemWidth(260 * S);
                    if (ImGui.BeginCombo("##channel", GroupTravel.Channels[index].Name))
                    {
                        foreach (var (command, name) in GroupTravel.Channels)
                            if (ImGui.Selectable(name, command == config.GroupChannel)) { config.GroupChannel = command; config.Save(); }
                        ImGui.EndCombo();
                    }
                });
            }

            ImGui.Dummy(new Vector2(1, 2 * S));
            Code(config.GroupTravel ? plugin.Group.ShareLine(example) : plugin.LifestreamLine(example), inner,
                config.GroupTravel ? "Go travels you and posts" : "Go runs");
        });

        Card("Reminders", width, inner =>
        {
            Row("Lottery reminders",
                "After login, a silent alert card while entries are open and this character hasn't bid, and during results " +
                "until you've checked whether your bid won.", inner, 60, () =>
                {
                    var on = config.LotteryReminders;
                    if (Effects.Toggle("##reminders", ref on)) { config.LotteryReminders = on; config.Save(); }
                });
        });

        Card("Appearance", width, inner =>
        {
            Row("Theme", "CozyMarket's six themes, each with its effects or plain.", inner, 260, () => ThemeCombo(config));
            if (Effects.Enabled)
            {
                Row("Reduce motion", "Stops the drifting glows, steam, motes and travelling lights.", inner, 60, () =>
                {
                    var reduce = config.ReduceMotion;
                    if (Effects.Toggle("##reduce", ref reduce)) { config.ReduceMotion = reduce; Effects.ReduceMotion = reduce; config.Save(); }
                });
                if (!Theme.Current.Steam)
                    Row("Smooth glows", "Draws the backdrop glows as one gradient. Turn on if you see banding in them.", inner, 60, () =>
                    {
                        var smooth = config.SmoothGlows;
                        if (Effects.Toggle("##smooth", ref smooth)) { config.SmoothGlows = smooth; Effects.SmoothGlows = smooth; config.Save(); }
                    });
            }
        });

        Card("Lottery period indicator", width, inner =>
        {
            Tiles(inner,
                ("Seal", "A seal whose ring drains as the period runs out", config.PhaseStyle == PhaseStyle.Seal, PreviewSeal, () => config.PhaseStyle = PhaseStyle.Seal),
                ("Cycle bar", "The whole 9-day cycle, with a marker for now", config.PhaseStyle == PhaseStyle.CycleBar, PreviewBar, () => config.PhaseStyle = PhaseStyle.CycleBar),
                ("Calendar", "The cycle as a row of days, so you can see which weekday it changes", config.PhaseStyle == PhaseStyle.Calendar, PreviewCalendar, () => config.PhaseStyle = PhaseStyle.Calendar));
        });

        Card("Ward map", width, inner =>
        {
            Tiles(inner,
                ("On the left", "Map beside the list, on the left", config.MapOnLeft, (a, b) => PreviewLayout(a, b, true), () => config.MapOnLeft = true),
                ("On the right", "Map beside the list, on the right", !config.MapOnLeft, (a, b) => PreviewLayout(a, b, false), () => config.MapOnLeft = false));
            Note("Drag the handle between the list and the map to resize it.", inner);
        });

        Note("Plot data comes from PaissaDB, which players fill in by browsing ward lists with the PaissaHouse plugin. " +
             "A plot's \"seen\" time is when someone last looked at its ward.", width);
    }

    // ───────────── layout pieces ─────────────

    /// <summary>A titled glass card around a block of rows. The body is drawn first; the card goes behind it.</summary>
    private static void Card(string title, float width, Action<float> body)
    {
        var d = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var pad = new Vector2(20, 16) * S;
        d.ChannelsSplit(2);
        d.ChannelsSetCurrent(1);

        ImGui.SetCursorScreenPos(start + pad);
        Theme.Tracked(ImGui.GetCursorScreenPos(), title, Theme.Muted, 2f);
        ImGui.Dummy(new Vector2(1, 22 * S));
        ImGui.SetCursorScreenPos(new Vector2(start.X + pad.X, ImGui.GetCursorScreenPos().Y));
        ImGui.BeginGroup();
        body(width - pad.X * 2);
        ImGui.EndGroup();
        var bottom = ImGui.GetItemRectMax().Y + pad.Y;

        d.ChannelsSetCurrent(0);
        var min = start;
        var max = new Vector2(start.X + width, bottom);
        if (Effects.Enabled) Effects.Panel(min, max, 14f * S, clipToParent: true);
        else
        {
            d.AddRectFilled(min, max, Theme.U(Theme.Panel), 14f * S);
            d.AddRect(min, max, Theme.U(Theme.Line), 14f * S, ImDrawFlags.None, S);
        }
        d.ChannelsMerge();

        ImGui.SetCursorScreenPos(new Vector2(start.X, bottom + 14 * S));
        ImGui.Dummy(new Vector2(width, 0));
    }

    /// <summary>A setting row: name and description on the left, the control right-aligned.</summary>
    private static void Row(string title, string description, float width, float controlWidth, Action control)
    {
        var start = ImGui.GetCursorScreenPos();
        var controlW = controlWidth * S;
        var textW = width - controlW - 24 * S;

        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + textW);
        ImGui.TextUnformatted(title);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Muted);
        using (Theme.Label.Push()) ImGui.TextWrapped(description);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        ImGui.EndGroup();
        var textBottom = ImGui.GetItemRectMax().Y;

        ImGui.SetCursorScreenPos(new Vector2(start.X + width - controlW, start.Y + 2 * S));
        ImGui.BeginGroup();
        control();
        ImGui.EndGroup();
        var bottom = Math.Max(textBottom, ImGui.GetItemRectMax().Y) + 10 * S;

        ImGui.GetWindowDrawList().AddLine(new Vector2(start.X, bottom), new Vector2(start.X + width, bottom), Theme.U(Theme.Line, 0.6f), Theme.S);
        ImGui.SetCursorScreenPos(new Vector2(start.X, bottom + 10 * S));
        ImGui.Dummy(new Vector2(width, 0));
    }

    /// <summary>A line of what will be sent, in a recessed well.</summary>
    private static void Code(string text, float width, string label)
    {
        Theme.Tracked(ImGui.GetCursorScreenPos(), label, Theme.Faint, 1.4f);
        ImGui.Dummy(new Vector2(1, 18 * S));
        var pos = ImGui.GetCursorScreenPos();
        var size = Theme.Measure(Theme.Body, text);
        var box = new Vector2(width, size.Y + 16 * S);
        var d = ImGui.GetWindowDrawList();
        d.AddRectFilled(pos, pos + box, Theme.U(Theme.FrameBg), 8 * S);
        d.AddRect(pos, pos + box, Theme.U(Theme.Line), 8 * S, ImDrawFlags.None, S);
        d.PushClipRect(pos, pos + box, true);
        Theme.TextAt(Theme.Body, pos + new Vector2(12, 8) * S, Theme.Numeral, text);
        d.PopClipRect();
        ImGui.Dummy(box);
    }

    private static void Note(string text, float width)
    {
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + width);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Faint);
        using (Theme.Label.Push()) ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
    }

    /// <summary>
    /// Picture tiles for a choice between looks: each draws a small preview of what you'd get, with its name under it.
    /// The chosen one gets an accent border (and a soft glow with effects on); hovering eases the border in.
    /// </summary>
    private void Tiles(float width, params (string Name, string Tip, bool On, Action<Vector2, Vector2> Preview, Action Choose)[] tiles)
    {
        var gap = 14f * S;
        var w = Math.Min(260 * S, (width - gap * (tiles.Length - 1)) / tiles.Length);
        var h = w * 0.62f;
        var labelH = Theme.Measure(Theme.Body, "A").Y + 10 * S;
        var d = ImGui.GetWindowDrawList();
        for (var i = 0; i < tiles.Length; i++)
        {
            var (name, tip, on, preview, choose) = tiles[i];
            if (i > 0) ImGui.SameLine(0, gap);
            var pos = ImGui.GetCursorScreenPos();
            var size = new Vector2(w, h + labelH);
            if (ImGui.InvisibleButton($"tile-{name}", size)) { choose(); plugin.Config.Save(); }
            var hovered = ImGui.IsItemHovered();
            if (hovered) { ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); ImGui.SetTooltip(tip); }
            var s = Effects.Animate(ImGui.GetID($"tile-{name}"), hovered, on);
            var r = 10f * S;

            if (Effects.Enabled && !Effects.ReduceMotion && s.Toggle > 0.01f)
                d.AddRectFilled(pos - new Vector2(3) * S, pos + size + new Vector2(3) * S, Theme.U(Theme.Accent, 0.14f * s.Toggle), r + 3 * S);
            d.AddRectFilled(pos, pos + size, Theme.U(Vector4.Lerp(Theme.FrameBg, Theme.RowSelected, 0.4f + 0.4f * s.Hover)), r);
            var border = Vector4.Lerp(Vector4.Lerp(Theme.Line, Theme.Rule, s.Hover), Theme.Accent, s.Toggle);
            d.AddRect(pos, pos + size, Theme.U(border), r, ImDrawFlags.None, (1f + 1f * s.Toggle) * S);

            var inset = 12f * S;
            d.PushClipRect(pos + new Vector2(inset), pos + new Vector2(w - inset, h), true);
            preview(pos + new Vector2(inset), pos + new Vector2(w - inset, h));
            d.PopClipRect();

            var ts = Theme.Measure(Theme.Body, name);
            Theme.TextAt(Theme.Body, new Vector2(pos.X + (w - ts.X) / 2f, pos.Y + h + (labelH - ts.Y) / 2f - 4 * S), on ? Theme.Text : Theme.Muted, name);
        }
        ImGui.Dummy(new Vector2(1, 8 * S));
    }

    // ───────────── previews ─────────────

    private static void PreviewSeal(Vector2 min, Vector2 max)
    {
        var d = ImGui.GetWindowDrawList();
        var c = Theme.Bidding;
        var h = max.Y - min.Y;
        var pill = new Vector2(Math.Min(max.X - min.X, h * 2.6f), h * 0.5f);
        var p0 = new Vector2(min.X + (max.X - min.X - pill.X) / 2f, min.Y + (h - pill.Y) / 2f);
        d.AddRectFilled(p0, p0 + pill, Theme.U(c.Bg), pill.Y / 2f);
        d.AddRect(p0, p0 + pill, Theme.U(c.Edge), pill.Y / 2f, ImDrawFlags.None, S);
        var r = pill.Y * 0.36f;
        var center = p0 + new Vector2(pill.Y / 2f + 2 * S, pill.Y / 2f);
        d.AddCircleFilled(center, r, Theme.U(c.Fill), 32);
        d.AddCircle(center, r, Theme.U(c.Track), 32, 3 * S);
        d.PathArcTo(center, r, -MathF.PI / 2f, -MathF.PI / 2f + MathF.PI * 1.2f, 32);
        d.PathStroke(Theme.U(c.Ring), ImDrawFlags.None, 3 * S);
        var tx = center.X + r + 10 * S;
        d.AddRectFilled(new Vector2(tx, center.Y - 7 * S), new Vector2(tx + pill.X * 0.42f, center.Y - 2 * S), Theme.U(c.Text, 0.85f), 2 * S);
        d.AddRectFilled(new Vector2(tx, center.Y + 3 * S), new Vector2(tx + pill.X * 0.3f, center.Y + 7 * S), Theme.U(c.Sub, 0.7f), 2 * S);
    }

    private static void PreviewBar(Vector2 min, Vector2 max)
    {
        var d = ImGui.GetWindowDrawList();
        var w = max.X - min.X;
        var y = min.Y + (max.Y - min.Y) / 2f;
        var barH = 9f * S;
        var gap = 4f * S;
        var bidW = (w - gap) * 5f / 9f;
        d.AddRectFilled(new Vector2(min.X, y - 16 * S), new Vector2(min.X + bidW * 0.6f, y - 11 * S), Theme.U(Theme.Accent, 0.8f), 2 * S);
        d.AddRectFilled(new Vector2(max.X - w * 0.22f, y - 16 * S), new Vector2(max.X, y - 11 * S), Theme.U(Theme.Faint, 0.7f), 2 * S);
        d.AddRectFilled(new Vector2(min.X, y), new Vector2(min.X + bidW, y + barH), Theme.U(Theme.Bidding.BarActive), 2 * S);
        d.AddRectFilled(new Vector2(min.X + bidW + gap, y), new Vector2(max.X, y + barH), Theme.U(Theme.Bidding.BarIdle), 2 * S);
        var marker = min.X + bidW * 0.55f;
        d.AddRectFilled(new Vector2(min.X, y), new Vector2(marker, y + barH), Theme.U(Theme.Accent), 2 * S);
        d.AddRectFilled(new Vector2(marker - 1.5f * S, y - 4 * S), new Vector2(marker + 1.5f * S, y + barH + 4 * S), Theme.U(Theme.Text), S);
    }

    private static void PreviewCalendar(Vector2 min, Vector2 max)
    {
        var d = ImGui.GetWindowDrawList();
        var w = max.X - min.X;
        var cell = w / 9f;
        var r = Math.Min(cell * 0.36f, 8f * S);
        var y = min.Y + (max.Y - min.Y) * 0.58f;
        for (var i = 0; i < 9; i++)
        {
            var c = new Vector2(min.X + cell * i + cell / 2f, y);
            var color = i < 5 ? Theme.Accent : Theme.Claiming.Ring;
            var dim = i < 5 ? Theme.Bidding.BarActive : Theme.Claiming.BarActive;
            d.AddRectFilled(new Vector2(c.X - r * 0.7f, y - r - 9 * S), new Vector2(c.X + r * 0.7f, y - r - 6 * S), Theme.U(i == 3 ? Theme.Text : Theme.Faint, 0.8f), S);
            d.AddCircle(c, r - 0.5f * S, Theme.U(dim), 20, 1.2f * S);
            if (i <= 3) d.AddCircleFilled(c, r, Theme.U(color), 20);
            if (i == 3) d.AddCircle(c, r + 3 * S, Theme.U(Theme.Text), 20, 1.5f * S);
        }
    }

    /// <summary>A tiny window: a header strip, a map print and ruled list lines, with the map on the chosen side.</summary>
    private static void PreviewLayout(Vector2 min, Vector2 max, bool mapLeft)
    {
        var d = ImGui.GetWindowDrawList();
        var size = max - min;
        d.AddRectFilled(min, max, Theme.U(Theme.Base), 6 * S);
        d.AddRectFilled(min, new Vector2(max.X, min.Y + size.Y * 0.16f), Theme.U(Theme.HeaderBg), 6 * S, ImDrawFlags.RoundCornersTop);
        var top = min.Y + size.Y * 0.24f;
        var bottom = max.Y - size.Y * 0.08f;
        var mapW = size.X * 0.36f;
        var mapX = mapLeft ? min.X + size.X * 0.05f : max.X - size.X * 0.05f - mapW;
        var listX0 = mapLeft ? mapX + mapW + size.X * 0.05f : min.X + size.X * 0.05f;
        var listX1 = mapLeft ? max.X - size.X * 0.05f : mapX - size.X * 0.05f;
        d.AddRectFilled(new Vector2(mapX, top), new Vector2(mapX + mapW, bottom), Theme.U(Theme.Paper), 3 * S);
        d.AddRectFilled(new Vector2(mapX + 4 * S, top + 4 * S), new Vector2(mapX + mapW - 4 * S, bottom - 14 * S), Theme.U(Theme.MapBg), 2 * S);
        d.AddCircleFilled(new Vector2(mapX + mapW * 0.4f, top + (bottom - top) * 0.35f), 3.5f * S, Theme.U(Theme.Medium), 12);
        d.AddCircleFilled(new Vector2(mapX + mapW * 0.65f, top + (bottom - top) * 0.55f), 3.5f * S, Theme.U(Theme.Small), 12);
        var rowH = (bottom - top) / 5f;
        for (var i = 0; i < 5; i++)
        {
            var y = top + rowH * i + rowH * 0.35f;
            d.AddRectFilled(new Vector2(listX0, y), new Vector2(listX0 + (listX1 - listX0) * 0.55f, y + 4 * S), Theme.U(Theme.Muted, 0.6f), 2 * S);
            d.AddRectFilled(new Vector2(listX1 - 14 * S, y - 2 * S), new Vector2(listX1, y + 6 * S), Theme.U(Theme.Accent), 4 * S);
        }
    }

    // ───────────── theme dropdown ─────────────

    private static string ThemeLabel(Palette palette, bool effects) => effects ? palette.Name : $"{palette.Name} (plain)";

    private static void ThemeCombo(Configuration config)
    {
        ImGui.SetNextItemWidth(260 * S);
        if (!ImGui.BeginCombo("##theme", ThemeLabel(Theme.Current, Effects.Enabled))) return;
        foreach (var effects in new[] { true, false })
        {
            if (!effects) ImGui.Separator();
            foreach (var palette in Palette.All)
            {
                var selected = Theme.Current == palette && Effects.Enabled == effects;
                var p = ImGui.GetCursorScreenPos();
                var h = ImGui.GetTextLineHeight();
                if (ImGui.Selectable($"      {ThemeLabel(palette, effects)}##{palette.Name}{effects}", selected))
                {
                    config.ThemeName = palette.Name;
                    config.ThemeEffects = effects;
                    Theme.Apply(palette);
                    Effects.Enabled = effects;
                    config.Save();
                }
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(effects ? $"{palette.Blurb}, with CozyMarket's glows, glass cards and button effects" : $"{palette.Blurb}, flat with no effects");
                if (selected) ImGui.SetItemDefaultFocus();
                var dl = ImGui.GetWindowDrawList();
                var c = p + new Vector2(9 * S, h / 2f);
                dl.AddCircleFilled(c, 7 * S, Theme.U(palette.Base), 16);
                dl.AddCircleFilled(c, 4 * S, Theme.U(palette.Accent), 16);
                dl.AddCircle(c, 7 * S, Theme.U(palette.Line), 16, S);
            }
        }
        ImGui.EndCombo();
    }
}
