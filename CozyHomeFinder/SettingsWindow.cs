using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

public sealed class SettingsWindow : Window
{
    private static readonly Vector4 Dim = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 Warn = new(0.95f, 0.75f, 0.35f, 1f);
    private readonly Plugin plugin;

    public SettingsWindow(Plugin plugin) : base("CozyHomeFinder settings###CozyHomeFinderSettings")
    {
        this.plugin = plugin;
        Size = new Vector2(640, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void PreDraw() => Theme.PushStyle(fullBleed: false);
    public override void PostDraw() => Theme.PopStyle();

    private static void Heading(string text)
    {
        var size = Theme.TextAt(Theme.Heading, ImGui.GetCursorScreenPos(), Theme.Text, text);
        ImGui.Dummy(size);
    }

    public override void Draw()
    {
        using var font = Theme.Body.Push();
        var config = plugin.Config;
        var example = new OpenPlot { DistrictId = 339, WardNumber = 18, PlotNumber = 27, Size = 1 };

        Heading("Lottery period indicator");
        if (Theme.Tab("Seal", config.PhaseStyle == PhaseStyle.Seal, "style-seal")) { config.PhaseStyle = PhaseStyle.Seal; config.Save(); }
        ImGui.SameLine(0, 18 * Theme.S);
        if (Theme.Tab("Cycle bar", config.PhaseStyle == PhaseStyle.CycleBar, "style-bar")) { config.PhaseStyle = PhaseStyle.CycleBar; config.Save(); }
        ImGui.TextColored(Dim, config.PhaseStyle == PhaseStyle.Seal
            ? "A seal whose ring drains as the bidding or claiming period runs out."
            : "The whole 9-day cycle as a bar, with a marker for now.");

        ImGui.Spacing();
        Heading("Ward map");
        if (Theme.Tab("On the right", !config.MapOnLeft, "map-right")) { config.MapOnLeft = false; config.Save(); }
        ImGui.SameLine(0, 18 * Theme.S);
        if (Theme.Tab("On the left", config.MapOnLeft, "map-left")) { config.MapOnLeft = true; config.Save(); }
        ImGui.TextColored(Dim, "Drag the handle between the list and the map to resize it.");

        ImGui.Spacing();
        var motion = config.Animations;
        if (ImGui.Checkbox("Animations", ref motion))
        {
            config.Animations = motion;
            Theme.Motion = motion;
            config.Save();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();
        Heading("Go button");
        ImGui.TextWrapped("By default, Go takes you to the plot with Lifestream. Nothing is posted to chat.");
        ImGui.TextColored(Dim, $"Example: {plugin.LifestreamLine(example)}");

        ImGui.Spacing();
        var useChat = config.UseChatCommand;
        if (ImGui.Checkbox("Send a chat command instead", ref useChat))
        {
            config.UseChatCommand = useChat;
            config.Save();
        }

        if (config.UseChatCommand)
        {
            var command = config.ChatCommand;
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputTextWithHint("##command", "/p li {world} {district} {ward} {plot}", ref command, 400))
            {
                config.ChatCommand = command;
                config.Save();
            }
            ImGui.TextWrapped("Placeholders: {world} {district} {ward} {plot} {size}. Ward and plot are numbered the way the game shows them, " +
                              "and {district} is a name Lifestream understands (mist, lavender, goblet, shirogane, empyreum).");
            if (string.IsNullOrWhiteSpace(config.ChatCommand))
                ImGui.TextColored(Warn, "No command yet, so Go still uses Lifestream.");
            else
            {
                ImGui.TextColored(Dim, $"Example: {plugin.Fill(config.ChatCommand, example)}");
                if (!config.ChatCommand.TrimStart().StartsWith('/'))
                    ImGui.TextColored(Warn, "Without a leading /channel, the line goes to whatever chat channel is active.");
            }
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextWrapped("Plot data comes from PaissaDB, which players fill in by browsing ward lists with the PaissaHouse plugin. " +
                          "A plot's \"Seen\" time is when someone last looked at its ward.");
    }
}
