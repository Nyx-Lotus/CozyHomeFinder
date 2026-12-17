using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace CozyHomeFinder;

/// <summary>A plot a character entered the lottery for, kept through the results period so you can go check it.</summary>
[Serializable]
public sealed class BidRecord
{
    public ulong CharacterId { get; set; }
    public string CharacterName { get; set; } = "";
    public int WorldId { get; set; }
    public string WorldName { get; set; } = "";
    public int DistrictId { get; set; }
    public int Ward { get; set; }
    public int Plot { get; set; }
    public int Size { get; set; } = -1;
    public long Price { get; set; }
    public int? Entries { get; set; }
    /// <summary>When the entry period this bid belongs to ended (Unix seconds); results run four days after it.</summary>
    public long EntryEndsUnix { get; set; }
    public DateTime BidAtUtc { get; set; }
    /// <summary>Marked from the game's lottery prompt rather than by hand.</summary>
    public bool Automatic { get; set; }

    /// <summary>Read from the game's own lottery status (/timers), so it's certain, not inferred.</summary>
    public bool Confirmed { get; set; }

    /// <summary>You've been to the placard for the result, so the results reminder stops.</summary>
    public bool Checked { get; set; }

    /// <summary>Your lottery number, when the game's status window showed it.</summary>
    public int? LotteryNumber { get; set; }

    public PlotKey Key => new(DistrictId, Ward, Plot);
    /// <summary>Kept until a day after the results period ends.</summary>
    public bool Expired => DateTimeOffset.UtcNow.ToUnixTimeSeconds() > EntryEndsUnix + 5 * 86400L;

    /// <summary>A stand-in plot so the map, Go and the rest work even after PaissaDB drops the plot.</summary>
    public OpenPlot AsPlot() => new()
    {
        WorldId = WorldId, WorldName = WorldName, DistrictId = DistrictId, WardNumber = Ward, PlotNumber = Plot,
        Size = Math.Max(Size, 0), Price = Price, LottoEntries = Entries,
        PurchaseSystem = PurchaseSystem.Lottery, LottoPhase = LottoPhase.Results,
    };
}

/// <summary>
/// Keeps the lottery bids each character made. The game keeps no list of your entries that a plugin can read, so bids are
/// marked two ways: automatically when the placard's "enter the lottery for this plot" prompt opens (the plot nearest you
/// in your current ward), or by hand with the bookmark on a row. One bid per character per lottery period, as in the game.
/// </summary>
public sealed class Bids : IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Config;

    public Bids(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "SelectYesno", OnYesNo);
        // The game's own record of your entry is only on screen: /timers (Estate) and its Housing Lottery Status detail.
        foreach (var e in new[] { AddonEvent.PostSetup, AddonEvent.PostRefresh, AddonEvent.PostRequestedUpdate })
            Plugin.AddonLifecycle.RegisterListener(e, OnAnyAddon);
        Config.Bids.RemoveAll(b => b.Expired);
    }

    public void Dispose()
    {
        Plugin.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "SelectYesno", OnYesNo);
        Plugin.AddonLifecycle.UnregisterListener(OnAnyAddon);
    }

    /// <summary>This period's bids across all your characters, newest first.</summary>
    public IReadOnlyList<BidRecord> Current => Config.Bids.Where(b => !b.Expired).OrderByDescending(b => b.BidAtUtc).ToList();

    public BidRecord? Find(PlotKey key, int worldId) => Config.Bids.FirstOrDefault(b => !b.Expired && b.Key == key && b.WorldId == worldId);

    /// <summary>The logged-in character's bid for this lottery period, if any.</summary>
    public BidRecord? Mine => MineFor(PeriodEnd());

    /// <summary>The logged-in character's bid for the entry period ending at the given time.</summary>
    public BidRecord? MineFor(long entryEnd) => Config.Bids.FirstOrDefault(b =>
        !b.Expired && b.CharacterId == Plugin.PlayerState.ContentId && LotteryClock.SamePeriod(b.EntryEndsUnix, entryEnd));

    public void MarkChecked(BidRecord bid)
    {
        bid.Checked = true;
        Config.Save();
    }

    public bool IsMine(OpenPlot plot) => Mine is { } b && b.Key == plot.Key && b.WorldId == plot.WorldId;

    /// <summary>Marks (or replaces) the logged-in character's bid for this period.</summary>
    public void Mark(OpenPlot plot, bool automatic, bool confirmed = false, int? lotteryNumber = null)
    {
        var id = Plugin.PlayerState.ContentId;
        if (id == 0) return;
        var period = PeriodEnd();
        Config.Bids.RemoveAll(b => b.Expired || (b.CharacterId == id && LotteryClock.SamePeriod(b.EntryEndsUnix, period)));
        Config.Bids.Add(new BidRecord
        {
            CharacterId = id, CharacterName = Plugin.PlayerState.CharacterName,
            // Bids only happen on your home world; the plot list may not be open to say which that is.
            WorldId = LotteryClock.HomeWorldId != 0 ? LotteryClock.HomeWorldId : plugin.Paissa.WorldId,
            WorldName = LotteryClock.HomeWorldId != 0 ? LotteryClock.HomeWorldName : plugin.Paissa.WorldName,
            DistrictId = plot.DistrictId, Ward = plot.WardNumber, Plot = plot.PlotNumber,
            Size = plot.Size, Price = plot.Price, Entries = plot.LottoEntries,
            EntryEndsUnix = period, BidAtUtc = DateTime.UtcNow, Automatic = automatic,
            Confirmed = confirmed, LotteryNumber = lotteryNumber,
        });
        Config.Save();
    }

    public void Unmark(BidRecord bid)
    {
        Config.Bids.Remove(bid);
        Config.Save();
    }

    /// <summary>Keeps each bid's bid count current while PaissaDB still lists the plot.</summary>
    public void Refresh(IReadOnlyList<OpenPlot> snapshot, int worldId)
    {
        var changed = false;
        foreach (var bid in Config.Bids.Where(b => b.WorldId == worldId && !b.Expired))
        {
            var live = snapshot.FirstOrDefault(p => p.Key == bid.Key);
            if (live?.LottoEntries is { } n && n != bid.Entries) { bid.Entries = n; changed = true; }
            if (live != null && bid.Size < 0) { bid.Size = live.Size; bid.Price = live.Price; changed = true; }
        }
        if (changed) Config.Save();
    }

    /// <summary>
    /// When the current entry period ends: from PaissaDB when it knows, otherwise the end of the period that contains now
    /// (the last one, during results).
    /// </summary>
    public long PeriodEnd()
    {
        var world = LotteryClock.HomeWorldId != 0 ? LotteryClock.HomeWorldId : plugin.Paissa.WorldId;
        if (plugin.Lottery.For(world) is { } s) return LotteryClock.EntryEnd(s);
        // No data: group by day so two marks on the same day still count as one period.
        return DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400L * 86400L;
    }

    // ───────────── automatic marking from the placard prompt ─────────────

    private unsafe void OnYesNo(AddonEvent type, AddonArgs args)
    {
        try
        {
            var addon = (AddonSelectYesno*)args.Addon.Address;
            if (addon == null || addon->PromptText == null) return;
            var text = addon->PromptText->NodeText.ToString();
            // English client wording: "Do you wish to deposit N gil to enter the lottery for this personal plot? ..."
            if (!text.Contains("to enter the lottery for this", StringComparison.OrdinalIgnoreCase)) return;

            var plot = PlotHere();
            if (plot == null) return;
            Mark(plot, automatic: true);
            var name = HousingData.Get(plot.DistrictId)?.Name.Replace("The ", "") ?? "?";
            Plugin.Chat.Print($"[CozyHomeFinder] Marked {name} ward {plot.WardNumber + 1} plot {plot.PlotNumber + 1} as {Plugin.PlayerState.CharacterName}'s bid. " +
                              "If you backed out, unmark it in the list.");
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Bids: couldn't read the yes/no prompt");
        }
    }

    // ───────────── reading the game's lottery status (/timers) ─────────────

    private static readonly Regex DistrictRx = new(@"(Mist|Lavender Beds|Goblet|Shirogane|Empyreum)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WardRx = new(@"(?:Ward\s*(\d{1,2}))|(?:(\d{1,2})(?:st|nd|rd|th)?\s*Ward)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PlotRx = new(@"(?:Plot\s*(\d{1,2}))|(?:(\d{1,2})(?:st|nd|rd|th)?\s*Plot)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NumberRx = new(@"Lottery Number:?\s*(\d{1,5})", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Controls = new(@"[\x00-\x1F\x7F]+|\uFFFD", RegexOptions.Compiled);
    private string lastSeenText = "";

    /// <summary>
    /// When /timers (ContentsInfo...) or another housing window shows lottery text, read it. With an entry pending, the
    /// game lists the plot you entered for and your lottery number; that's saved as a confirmed bid for this character.
    /// </summary>
    private unsafe void OnAnyAddon(AddonEvent type, AddonArgs args)
    {
        try
        {
            var name = args.AddonName;
            if (!(name.StartsWith("ContentsInfo", StringComparison.Ordinal) || name.Contains("Housing", StringComparison.Ordinal) || name.Contains("Lottery", StringComparison.Ordinal)))
                return;
            var addon = (AtkUnitBase*)args.Addon.Address;
            if (addon == null) return;
            var text = new StringBuilder();
            CollectText(&addon->UldManager, text, 0);
            var all = text.ToString();
            if (!all.Contains("Lottery", StringComparison.OrdinalIgnoreCase) || all == lastSeenText) return;
            lastSeenText = all;
            // Kept in the Dalamud log so the reader can be checked against what the game actually shows.
            Plugin.Log.Information($"[Bids] {name} lottery text: {all}");
            // Only your own status counts: /timers, or a window showing your lottery number. A plot's placard also
            // names its ward and plot, and reading that would mark plots you only looked at.
            if (name.StartsWith("ContentsInfo", StringComparison.Ordinal) || NumberRx.IsMatch(all))
                ParseStatus(all);
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Bids: couldn't read a housing window");
        }
    }

    private static unsafe void CollectText(AtkUldManager* uld, StringBuilder into, int depth)
    {
        if (uld == null || depth > 6) return;
        for (var i = 0; i < uld->NodeListCount; i++)
        {
            var node = uld->NodeList[i];
            if (node == null) continue;
            if (node->Type == NodeType.Text)
            {
                var t = Controls.Replace(((AtkTextNode*)node)->NodeText.ToString(), " ").Trim();
                if (t.Length > 0) into.Append(t).Append(" | ");
            }
            else if ((int)node->Type >= 1000)
            {
                var component = ((AtkComponentNode*)node)->Component;
                if (component != null) CollectText(&component->UldManager, into, depth + 1);
            }
        }
    }

    /// <summary>Finds "district … ward … plot …" and the lottery number in the status text, and records the bid.</summary>
    private void ParseStatus(string text)
    {
        // Each field of the window is separated by " | "; look at each, then at the whole, for an address.
        foreach (var chunk in text.Split(" | ").Append(text))
        {
            var district = DistrictRx.Match(chunk);
            var ward = WardRx.Match(chunk);
            var plotMatch = PlotRx.Match(chunk);
            if (!district.Success || !ward.Success || !plotMatch.Success) continue;

            var d = HousingData.Districts.FirstOrDefault(x => x.Name.Contains(district.Value, StringComparison.OrdinalIgnoreCase));
            if (d == null) continue;
            var wardNo = int.Parse(ward.Groups[1].Success ? ward.Groups[1].Value : ward.Groups[2].Value) - 1;
            var plotNo = int.Parse(plotMatch.Groups[1].Success ? plotMatch.Groups[1].Value : plotMatch.Groups[2].Value) - 1;
            if (wardNo is < 0 or > 29 || plotNo is < 0 or > 59) continue;
            int? number = NumberRx.Match(text) is { Success: true } n ? int.Parse(n.Groups[1].Value) : null;

            var key = new PlotKey(d.TerritoryId, wardNo, plotNo);
            if (Mine is { } existing && existing.Key == key && existing.Confirmed && existing.LotteryNumber == number) return;
            var plot = plugin.Paissa.Snapshot.FirstOrDefault(p => p.Key == key)
                       ?? new OpenPlot { WorldId = plugin.Paissa.WorldId, DistrictId = d.TerritoryId, WardNumber = wardNo, PlotNumber = plotNo, Size = -1 };
            Mark(plot, automatic: true, confirmed: true, lotteryNumber: number);
            Plugin.Chat.Print($"[CozyHomeFinder] Found {Plugin.PlayerState.CharacterName}'s lottery entry: {d.Name.Replace("The ", "")} ward {wardNo + 1} plot {plotNo + 1}" +
                              (number is { } x ? $", lottery number {x}." : "."));
            return;
        }
    }

    /// <summary>The open plot nearest you in the ward you're standing in, as PaissaDB has it (or a bare stand-in).</summary>
    private unsafe OpenPlot? PlotHere()
    {
        var territory = (int)Plugin.ClientState.TerritoryType;
        if (HousingData.Get(territory) == null) return null;
        var housing = HousingManager.Instance();
        if (housing == null || housing->OutdoorTerritory == null) return null;
        var ward = housing->GetCurrentWard();
        if (ward < 0) return null;
        var player = Plugin.Objects.LocalPlayer;
        if (player == null) return null;

        var pins = HousingData.GetPins(territory);
        if (pins.Length < 60) return null;
        var me = new Vector2(player.Position.X, player.Position.Z);
        var subdivision = housing->GetCurrentDivision() == 2;
        var first = subdivision ? 30 : 0;
        var best = -1;
        var bestDistance = float.MaxValue;
        for (var i = first; i < first + 30; i++)
        {
            var distance = Vector2.Distance(me, pins[i].World);
            if (distance < bestDistance) { bestDistance = distance; best = i; }
        }
        if (best < 0 || bestDistance > 40f) return null;

        var key = new PlotKey(territory, ward, best);
        return plugin.Paissa.Snapshot.FirstOrDefault(p => p.Key == key)
               ?? new OpenPlot { WorldId = plugin.Paissa.WorldId, DistrictId = territory, WardNumber = ward, PlotNumber = best, Size = -1 };
    }
}
