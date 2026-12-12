using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;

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
        Config.Bids.RemoveAll(b => b.Expired);
    }

    public void Dispose() => Plugin.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "SelectYesno", OnYesNo);

    /// <summary>This period's bids across all your characters, newest first.</summary>
    public IReadOnlyList<BidRecord> Current => Config.Bids.Where(b => !b.Expired).OrderByDescending(b => b.BidAtUtc).ToList();

    public BidRecord? Find(PlotKey key, int worldId) => Config.Bids.FirstOrDefault(b => !b.Expired && b.Key == key && b.WorldId == worldId);

    /// <summary>The logged-in character's bid for this lottery period, if any.</summary>
    public BidRecord? Mine => Config.Bids.FirstOrDefault(b => !b.Expired && b.CharacterId == Plugin.PlayerState.ContentId && b.EntryEndsUnix == PeriodEnd());

    public bool IsMine(OpenPlot plot) => Mine is { } b && b.Key == plot.Key && b.WorldId == plot.WorldId;

    /// <summary>Marks (or replaces) the logged-in character's bid for this period.</summary>
    public void Mark(OpenPlot plot, bool automatic)
    {
        var id = Plugin.PlayerState.ContentId;
        if (id == 0) return;
        var period = PeriodEnd();
        Config.Bids.RemoveAll(b => b.Expired || (b.CharacterId == id && b.EntryEndsUnix == period));
        Config.Bids.Add(new BidRecord
        {
            CharacterId = id, CharacterName = Plugin.PlayerState.CharacterName,
            WorldId = plugin.Paissa.WorldId, WorldName = plugin.Paissa.WorldName,
            DistrictId = plot.DistrictId, Ward = plot.WardNumber, Plot = plot.PlotNumber,
            Size = plot.Size, Price = plot.Price, Entries = plot.LottoEntries,
            EntryEndsUnix = period, BidAtUtc = DateTime.UtcNow, Automatic = automatic,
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
    private long PeriodEnd()
    {
        if (LotteryStatus.From(plugin.Paissa.Snapshot) is { } s)
            return s.Phase == LottoPhase.Entry ? s.UntilUnix : s.UntilUnix - 4 * 86400L;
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
