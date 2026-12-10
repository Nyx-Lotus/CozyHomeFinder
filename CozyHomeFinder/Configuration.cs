using Dalamud.Configuration;

namespace CozyHomeFinder;

public enum PhaseStyle { Seal, CycleBar }

public enum GoMode { JustMe, PuppetMaster }

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 3;

    /// <summary>What Go does: travel only you with Lifestream, or post a Puppet Master trigger so everyone listening travels.</summary>
    public GoMode GoMode { get; set; } = GoMode.JustMe;

    /// <summary>Puppet Master trigger word, as set up in Puppet Master on the clients that should follow.</summary>
    public string PuppetTrigger { get; set; } = "";

    /// <summary>Chat channel command the trigger is posted in, e.g. /p or /cwl1.</summary>
    public string PuppetChannel { get; set; } = "/p";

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

    /// <summary>Width of the map card, in unscaled pixels. Dragging the handle between the cards changes it.</summary>
    public float MapWidth { get; set; } = 380f;

    public bool MapOnLeft { get; set; } = true;

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
