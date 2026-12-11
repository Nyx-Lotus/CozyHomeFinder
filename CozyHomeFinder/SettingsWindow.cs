using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

/// <summary>Settings, in the same theme as the main window. The window sizes itself to fit, so nothing hides below the fold.</summary>
public sealed class SettingsWindow : Window
{
    private readonly Plugin plugin;

    public SettingsWindow(Plugin plugin) : base("CozyHomeFinder settings###CozyHomeFinderSettings",
        ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoCollapse)
    {
        this.plugin = plugin;
    }

    public override void PreDraw() => Theme.PushStyle(fullBleed: false);
    public override void PostDraw() => Theme.PopStyle();

    private static float S => Theme.S;
    private static float Width => 600f * S;

    private static string ThemeLabel(Palette palette, bool effects) => effects ? palette.Name : $"{palette.Name} (plain)";

    private static void Heading(string text)
    {
        var size = Theme.TextAt(Theme.Heading, ImGui.GetCursorScreenPos(), Theme.Text, text);
        ImGui.Dummy(size);
    }

    private static void Note(string text, Vector4? color = null)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, color ?? Theme.Muted);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private static void Gap()
    {
        ImGui.Dummy(new Vector2(1, 6 * S));
        var p = ImGui.GetCursorScreenPos();
        ImGui.GetWindowDrawList().AddLine(p, p + new Vector2(Width, 0), Theme.U(Theme.Line), S);
        ImGui.Dummy(new Vector2(Width, 8 * S));
    }

    public override void Draw()
    {
        using var font = Theme.Body.Push();
        if (Effects.Enabled)
        {
            // Below the title bar, so its caption and close button stay readable.
            var titleH = ImGui.GetCursorStartPos().Y - ImGui.GetStyle().WindowPadding.Y;
            var min = ImGui.GetWindowPos() + new Vector2(0, Math.Max(0, titleH));
            Effects.Backdrop(min, ImGui.GetWindowPos() + ImGui.GetWindowSize(), 14f * S);
        }
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Width);
        var config = plugin.Config;
        var example = new OpenPlot { DistrictId = 979, WardNumber = 4, PlotNumber = 11, Size = 0 };

        // ── Go ──
        Heading("Go button");
        Note("Go takes you to the plot with Lifestream.");
        Note(plugin.LifestreamLine(example), Theme.Faint);
        ImGui.Dummy(new Vector2(1, 4 * S));

        var group = config.GroupTravel;
        if (Effects.Toggle("Group travel##group", ref group))
        {
            config.GroupTravel = group;
            config.Save();
        }
        Note("When on, Go also posts the plot in the channel below, and anyone with CozyHomeFinder and group travel on who sees it " +
             "in that channel travels there too. When someone else posts one there, it takes you.");

        using (ImRaii.Disabled(!config.GroupTravel))
        {
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Channel");
            ImGui.SameLine(110 * S);
            var index = Math.Max(0, Array.FindIndex(GroupTravel.Channels, c => c.Command == config.GroupChannel));
            ImGui.SetNextItemWidth(260 * S);
            if (ImGui.BeginCombo("##channel", GroupTravel.Channels[index].Name))
            {
                foreach (var (command, name) in GroupTravel.Channels)
                    if (ImGui.Selectable(name, command == config.GroupChannel))
                    {
                        config.GroupChannel = command;
                        config.Save();
                    }
                ImGui.EndCombo();
            }
        }
        if (config.GroupTravel)
            Note($"Go will post: {plugin.Group.ShareLine(example)}", Theme.Numeral);

        Gap();

        // ── Theme ──
        Heading("Theme");
        ImGui.SetNextItemWidth(320 * S);
        if (ImGui.BeginCombo("##theme", ThemeLabel(Theme.Current, Effects.Enabled)))
        {
            foreach (var effects in new[] { true, false })
            {
                if (!effects) ImGui.Separator();
                foreach (var palette in Palette.All)
                {
                    var selected = Theme.Current == palette && Effects.Enabled == effects;
                    // A swatch of the theme's accent on its base, ahead of the name.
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
        Note("CozyMarket's six themes, each with its effects or plain.", Theme.Faint);

        if (Effects.Enabled)
        {
            var reduce = config.ReduceMotion;
            if (Effects.Toggle("Reduce motion##reduce", ref reduce))
            {
                config.ReduceMotion = reduce;
                Effects.ReduceMotion = reduce;
                config.Save();
            }
            if (!Theme.Current.Steam)
            {
                var smooth = config.SmoothGlows;
                if (Effects.Toggle("Smooth glows##smooth", ref smooth))
                {
                    config.SmoothGlows = smooth;
                    Effects.SmoothGlows = smooth;
                    config.Save();
                }
                Note("Draws the backdrop glows as one gradient. Turn on if you see colour banding in them.", Theme.Faint);
            }
        }

        Gap();

        // ── Indicator ──
        Heading("Lottery period indicator");
        if (Theme.Tab("Seal", config.PhaseStyle == PhaseStyle.Seal, "style-seal")) { config.PhaseStyle = PhaseStyle.Seal; config.Save(); }
        ImGui.SameLine(0, 18 * S);
        if (Theme.Tab("Cycle bar", config.PhaseStyle == PhaseStyle.CycleBar, "style-bar")) { config.PhaseStyle = PhaseStyle.CycleBar; config.Save(); }
        Note(config.PhaseStyle == PhaseStyle.Seal
            ? "A seal whose ring drains as the bidding or claiming period runs out."
            : "The whole 9-day cycle as a bar, with a marker for now.");

        Gap();

        // ── Map ──
        Heading("Ward map");
        if (Theme.Tab("On the left", config.MapOnLeft, "map-left")) { config.MapOnLeft = true; config.Save(); }
        ImGui.SameLine(0, 18 * S);
        if (Theme.Tab("On the right", !config.MapOnLeft, "map-right")) { config.MapOnLeft = false; config.Save(); }
        Note("Drag the handle between the list and the map to resize it.");

        Gap();
        Note("Plot data comes from PaissaDB, which players fill in by browsing ward lists with the PaissaHouse plugin. " +
             "A plot's \"seen\" time is when someone last looked at its ward.", Theme.Faint);
        ImGui.PopTextWrapPos();
    }
}
