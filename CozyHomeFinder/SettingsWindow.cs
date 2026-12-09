using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

public sealed class SettingsWindow : Window
{
    private readonly Plugin plugin;

    public SettingsWindow(Plugin plugin) : base("CozyHomeFinder settings###CozyHomeFinderSettings")
    {
        this.plugin = plugin;
        Size = new Vector2(560, 300);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var config = plugin.Config;

        ImGui.TextUnformatted("Go sends this line");
        var template = config.GoTemplate;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##template", ref template, 400))
        {
            config.GoTemplate = template;
            config.Save();
        }
        if (ImGui.Button("Reset to default"))
        {
            config.GoTemplate = Configuration.DefaultTemplate;
            config.Save();
        }

        ImGui.Spacing();
        ImGui.TextWrapped("Placeholders: {world} {district} {ward} {plot} {size}. Ward and plot are numbered the way the game shows them (1-30, 1-60), " +
                          "and {district} is a name Lifestream understands (mist, lavender, goblet, shirogane, empyreum).");
        ImGui.TextWrapped("The default posts to CWLS 1 so Puppetmaster moves everyone listening, you included. " +
                          "Change /cwl1 to your CWLS number, or to /p for party chat.");

        ImGui.Spacing();
        var example = new OpenPlot { DistrictId = 339, WardNumber = 18, PlotNumber = 27, Size = 1 };
        ImGui.TextColored(new Vector4(0.6f, 0.6f, 0.6f, 1f), $"Example: {plugin.BuildGoLine(example)}");
        if (!config.GoTemplate.TrimStart().StartsWith('/'))
            ImGui.TextColored(new Vector4(0.95f, 0.75f, 0.35f, 1f), "Without a leading /channel, the line goes to whatever chat channel is active.");

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextWrapped("Plot data comes from PaissaDB, which players fill in by browsing ward lists with the PaissaHouse plugin. " +
                          "A plot's \"Seen\" time is when someone last looked at its ward.");
    }
}
