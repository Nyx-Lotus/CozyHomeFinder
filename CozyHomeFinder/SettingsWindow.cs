using System.Numerics;
using Dalamud.Bindings.ImGui;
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

    private static readonly (string Command, string Name)[] Channels =
        new[] { ("/p", "Party"), ("/fc", "Free Company") }
        .Concat(Enumerable.Range(1, 8).Select(i => ($"/cwl{i}", $"Cross-world Linkshell {i}")))
        .Concat(Enumerable.Range(1, 8).Select(i => ($"/l{i}", $"Linkshell {i}")))
        .ToArray();
    private static float Width => 600f * S;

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
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Width);
        var config = plugin.Config;
        var example = new OpenPlot { DistrictId = 339, WardNumber = 18, PlotNumber = 27, Size = 1 };

        // ── Go ──
        Heading("Go button");
        if (Theme.Tab("Just me", config.GoMode == GoMode.JustMe, "go-me")) { config.GoMode = GoMode.JustMe; config.Save(); }
        ImGui.SameLine(0, 18 * S);
        if (Theme.Tab("Everyone with Puppet Master", config.GoMode == GoMode.PuppetMaster, "go-pm")) { config.GoMode = GoMode.PuppetMaster; config.Save(); }

        if (config.GoMode == GoMode.JustMe)
        {
            Note("Go takes you to the plot with Lifestream. Nothing is posted to chat.");
            Note(plugin.LifestreamLine(example), Theme.Faint);
        }
        else
        {
            Note("Go posts a Puppet Master trigger in a chat channel. Everyone whose Puppet Master listens for that word in that channel " +
                 "travels to the plot with Lifestream. To go along yourself, your own Puppet Master has to react to your messages too.");
            ImGui.Dummy(new Vector2(1, 4 * S));

            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Trigger word");
            ImGui.SameLine(130 * S);
            var trigger = config.PuppetTrigger;
            ImGui.SetNextItemWidth(220 * S);
            if (ImGui.InputTextWithHint("##trigger", "the word Puppet Master listens for", ref trigger, 64))
            {
                config.PuppetTrigger = trigger.Replace("(", "").Replace(")", "");
                config.Save();
            }

            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("Channel");
            ImGui.SameLine(130 * S);
            var index = Math.Max(0, Array.FindIndex(Channels, c => c.Command == config.PuppetChannel));
            ImGui.SetNextItemWidth(220 * S);
            if (ImGui.BeginCombo("##channel", Channels[index].Name))
            {
                foreach (var (command, name) in Channels)
                    if (ImGui.Selectable(name, command == config.PuppetChannel))
                    {
                        config.PuppetChannel = command;
                        config.Save();
                    }
                ImGui.EndCombo();
            }

            if (string.IsNullOrWhiteSpace(config.PuppetTrigger))
                Note("Add the trigger word first. Until then, Go still takes just you.", Theme.Warn);
            else
                Note($"Go will post: {plugin.PuppetLine(example)}", Theme.Numeral);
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
