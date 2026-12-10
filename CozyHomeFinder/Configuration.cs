using Dalamud.Configuration;

namespace CozyHomeFinder;

public enum PhaseStyle { Seal, CycleBar }

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 2;

    /// <summary>When on, Go sends <see cref="ChatCommand"/> to chat instead of moving only you through Lifestream.</summary>
    public bool UseChatCommand { get; set; }

    /// <summary>
    /// The line Go sends when <see cref="UseChatCommand"/> is on. Placeholders: {world} {district} {ward} {plot}
    /// (ward and plot as the game numbers them) and {size}.
    /// </summary>
    public string ChatCommand { get; set; } = "";

    // Filters, remembered between sessions.
    public HashSet<int> HiddenDistricts { get; set; } = new();
    public bool ShowSmall { get; set; } = true;
    public bool ShowMedium { get; set; } = true;
    public bool ShowLarge { get; set; } = true;
    public bool ShowPrivate { get; set; } = true;
    public bool ShowFc { get; set; } = true;
    public bool OnlyBiddableNow { get; set; } = true;

    public bool ShowMap { get; set; } = true;

    /// <summary>How the header shows the lottery period: the seal (A) or the cycle bar (B).</summary>
    public PhaseStyle PhaseStyle { get; set; } = PhaseStyle.Seal;

    /// <summary>Ink-in rules, the Go stamp and the indicator fill-in. Off draws everything still.</summary>
    public bool Animations { get; set; } = true;
    /// <summary>Width of the map card, in unscaled pixels. Dragging the handle between the cards changes it.</summary>
    public float MapWidth { get; set; } = 400f;

    public bool MapOnLeft { get; set; }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
