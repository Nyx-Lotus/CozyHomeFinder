namespace CozyHomeFinder;

/// <summary>
/// Knows the lottery period for a world even while the plot list is closed. Every world runs the same 9-day cycle
/// (5 days of entries, 4 of results), so one entry-period end seen in PaissaDB's data is enough to work out any other.
/// </summary>
public sealed class LotteryClock
{
    private const long Day = 86400L;
    private const long Cycle = 9 * Day;
    private const long EntryLength = 5 * Day;

    private readonly Plugin plugin;

    public LotteryClock(Plugin plugin) => this.plugin = plugin;

    /// <summary>The logged-in character's home world, the only one it can bid on (0 when logged out).</summary>
    public static int HomeWorldId =>
        Plugin.ClientState.IsLoggedIn && Plugin.PlayerState.IsLoaded && Plugin.PlayerState.HomeWorld.IsValid
            ? (int)Plugin.PlayerState.HomeWorld.RowId : 0;

    public static string HomeWorldName =>
        HomeWorldId != 0 ? Plugin.PlayerState.HomeWorld.Value.Name.ExtractText() : "";

    /// <summary>The world's current period: from the live plot list when it's showing that world, else worked out.</summary>
    public LotteryStatus? For(int worldId)
    {
        if (worldId == 0) return null;
        if (plugin.Paissa.WorldId == worldId && LotteryStatus.From(plugin.Paissa.Snapshot) is { } live)
        {
            Remember(worldId, live);
            return live;
        }
        return Extrapolate(worldId);
    }

    /// <summary>When the entry period that the given status belongs to ends (for results, the one that just ended).</summary>
    public static long EntryEnd(LotteryStatus s) => s.Phase == LottoPhase.Entry ? s.UntilUnix : s.UntilUnix - 4 * Day;

    /// <summary>Two entry-period ends that belong to the same period (they can differ by a little between sources).</summary>
    public static bool SamePeriod(long a, long b) => Math.Abs(a - b) < 2 * Day;

    public void Remember(int worldId, LotteryStatus s)
    {
        var end = EntryEnd(s);
        if (plugin.Config.KnownEntryEnds.TryGetValue(worldId, out var old) && old == end) return;
        plugin.Config.KnownEntryEnds[worldId] = end;
        plugin.Config.Save();
    }

    private LotteryStatus? Extrapolate(int worldId)
    {
        var known = plugin.Config.KnownEntryEnds;
        if (!known.TryGetValue(worldId, out var anchor))
        {
            if (known.Count == 0) return null;
            anchor = known.Values.Max(); // the cycle is shared, so another world's will do
        }
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        // The first entry-period end at or after now.
        var k = (long)Math.Ceiling((now - anchor) / (double)Cycle);
        var end = anchor + k * Cycle;
        return now > end - EntryLength
            ? new LotteryStatus(LottoPhase.Entry, end)
            : new LotteryStatus(LottoPhase.Results, end - EntryLength);
    }
}
