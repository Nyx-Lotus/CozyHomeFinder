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
        Note($"Go takes you to the plot with Lifestream, and nothing is posted to chat: {plugin.LifestreamLine(example)}");
        ImGui.Dummy(new Vector2(1, 4 * S));

        var useChat = config.UseChatCommand;
        if (ImGui.Checkbox("Send this chat command instead", ref useChat))
        {
            config.UseChatCommand = useChat;
            config.Save();
        }
        var command = config.ChatCommand;
        ImGui.SetNextItemWidth(Width);
        if (ImGui.InputTextWithHint("##command", "/p li {world} {district} {ward} {plot}", ref command, 400))
        {
            config.ChatCommand = command;
            config.Save();
        }
        Note("Placeholders: {world} {district} {ward} {plot} {size}. Ward and plot use the game's numbers, and {district} is a name " +
             "Lifestream understands (mist, lavender, goblet, shirogane, empyreum).", Theme.Faint);
        if (config.UseChatCommand)
        {
            if (string.IsNullOrWhiteSpace(config.ChatCommand))
                Note("No command yet, so Go still uses Lifestream.", Theme.Warn);
            else
            {
                Note($"Go will send: {plugin.Fill(config.ChatCommand, example)}", Theme.Numeral);
                if (!config.ChatCommand.TrimStart().StartsWith('/'))
                    Note("Without a leading /channel, the line goes to whatever chat channel is active.", Theme.Warn);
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
