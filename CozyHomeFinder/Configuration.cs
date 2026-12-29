using Dalamud.Configuration;

namespace CozyHomeFinder;

public enum PhaseStyle { Seal, CycleBar, Calendar }

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 4;

    /// <summary>
    /// Group travel: Go also posts the plot in <see cref="GroupChannel"/>, and plots others post there send you too.
    /// Off by default.
    /// </summary>
    public bool GroupTravel { get; set; }

    /// <summary>Chat channel for group travel, as its command: /p, /fc, /cwl1-8 or /l1-8.</summary>
    public string GroupChannel { get; set; } = "/p";

    // Filters, remembered between sessions.
    public HashSet<int> HiddenDistricts { get; set; } = new();
    public bool ShowSmall { get; set; } = true;
    public bool ShowMedium { get; set; } = true;
    public bool ShowLarge { get; set; } = true;
    public bool ShowPrivate { get; set; } = true;
    public bool ShowFc { get; set; } = true;
    public bool OnlyBiddableNow { get; set; } = true;

    public bool ShowMap { get; set; } = true;

    /// <summary>How the header shows the lottery period: the seal, the cycle bar, or the calendar dots.</summary>
    public PhaseStyle PhaseStyle { get; set; } = PhaseStyle.Seal;

    /// <summary>Width of the map card, in unscaled pixels. Dragging the handle between the cards changes it.</summary>
    public float MapWidth { get; set; } = 380f;

    public bool MapOnLeft { get; set; } = true;

    /// <summary>Lottery bids per character, kept through each results period (see <see cref="CozyHomeFinder.Bids"/>).</summary>
    public List<BidRecord> Bids { get; set; } = new();

    /// <summary>Colour theme, by name: one of CozyMarket's six (Espresso, Nyx, Aurum, Plum, Aether, Miku).</summary>
    public string ThemeName { get; set; } = "Espresso";

    /// <summary>The theme's effects version (CozyMarket's glows, glass cards and button finish) or its plain one.</summary>
    public bool ThemeEffects { get; set; } = true;

    /// <summary>Stops every animation: backdrop drift, steam, motes, travelling lights and the pulse.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Draw every theme's backdrop glows as one smooth gradient (Espresso always does).</summary>
    public bool SmoothGlows { get; set; }

    /// <summary>The former shared switch remains the default for characters without a saved choice.</summary>
    public bool LotteryReminders { get; set; } = true;

    public Dictionary<ulong, bool> LotteryRemindersByCharacter { get; set; } = new();

    public bool RemindersEnabled(ulong characterId) =>
        characterId != 0 && LotteryRemindersByCharacter.GetValueOrDefault(characterId, LotteryReminders);

    /// <summary>Characters that skipped the bid reminder for one lottery period, with that entry period's end (Unix seconds).</summary>
    public Dictionary<ulong, long> SkippedPeriods { get; set; } = new();

    public bool SkipsPeriod(ulong characterId, long entryEnd) =>
        SkippedPeriods.TryGetValue(characterId, out var skipped) && LotteryClock.SamePeriod(skipped, entryEnd);

    /// <summary>One known entry-period end per world (Unix seconds), so the period can be worked out with the list closed.</summary>
    public Dictionary<int, long> KnownEntryEnds { get; set; } = new();

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
