using Dalamud.Configuration;

namespace CozyHomeFinder;

public enum PhaseStyle { Seal, CycleBar, Calendar }

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public const int Newest = 5;
    public int Version { get; set; } = Newest;

    /// <summary>Settings saved by an older version. Returns true when something changed.</summary>
    public bool Update()
    {
        if (Version >= Newest) return false;
        // The window got CozyMarket's and CozyCrafter's look. Charcoal took Espresso's place, the map starts narrower because the
        // window does, and the district tabs show one district or all of them, so a choice of several goes back to all.
        if (ThemeName == "Espresso") ThemeName = "Charcoal";
        if (MapWidth == 380) MapWidth = DefaultMapWidth;
        if (HousingData.Districts.Count(d => !HiddenDistricts.Contains(d.TerritoryId)) != 1) HiddenDistricts.Clear();
        Version = Newest;
        return true;
    }

    /// <summary>
    /// Group travel: Go also posts the plot in <see cref="GroupChannel"/>, and plots others post there send you too.
    /// Off by default.
    /// </summary>
    public bool GroupTravel { get; set; }

    /// <summary>Chat channel for group travel, as its command: /p, /fc, /cwl1-8 or /l1-8.</summary>
    public string GroupChannel { get; set; } = "/p";

    // Filters, remembered between sessions.
    public HashSet<int> HiddenDistricts { get; set; } = new();
    public void ShowOnly(int district) => HiddenDistricts = HousingData.Districts.Select(d => d.TerritoryId).Where(id => id != district).ToHashSet();
    public bool ShowSmall { get; set; } = true;
    public bool ShowMedium { get; set; } = true;
    public bool ShowLarge { get; set; } = true;
    public bool ShowPrivate { get; set; } = true;
    public bool ShowFc { get; set; } = true;
    public bool OnlyBiddableNow { get; set; } = true;

    public bool ShowMap { get; set; } = true;

    /// <summary>How the Plots page shows the lottery period: the seal, the cycle bar, or the calendar dots.</summary>
    public PhaseStyle PhaseStyle { get; set; } = PhaseStyle.Seal;

    private const float DefaultMapWidth = 304;
    /// <summary>Width of the map, in unscaled pixels. Dragging the handle between it and the list changes it.</summary>
    public float MapWidth { get; set; } = DefaultMapWidth;

    public bool MapOnLeft { get; set; } = true;

    /// <summary>Lottery bids per character, kept through each results period (see <see cref="CozyHomeFinder.Bids"/>).</summary>
    public List<BidRecord> Bids { get; set; } = new();

    /// <summary>Colour theme, by name: one of CozyMarket's six (Nyx, Aurum, Plum, Aether, Charcoal, Miku).</summary>
    public string ThemeName { get; set; } = "Nyx";

    /// <summary>The theme's glows, see-through tables and outlines. Off is "Plain" in Settings.</summary>
    public bool ThemeEffects { get; set; } = true;

    /// <summary>Stops every animation: the drifting glows and specks, the pulse, and controls easing.</summary>
    public bool ReduceMotion { get; set; }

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
