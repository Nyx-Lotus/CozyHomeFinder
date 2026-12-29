using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Text.ReadOnly;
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
    /// <summary>Detected from the game rather than by hand.</summary>
    public bool Automatic { get; set; }

    /// <summary>Read from the game's own lottery status (/timers), so it's certain, not inferred.</summary>
    public bool Confirmed { get; set; }

    /// <summary>You've been to the placard for the result, so the results reminder stops.</summary>
    public bool Checked { get; set; }

    /// <summary>
    /// The deposit came back, so this bid is over. It's hidden but kept until it expires: a housing window that still shows
    /// the old entry would otherwise mark it again.
    /// </summary>
    public bool Settled { get; set; }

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
/// Tracks bids from deposits, the game's timer detail and manual bookmarks.
/// </summary>
public sealed class Bids : IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Config;

    public Bids(Plugin plugin)
    {
        this.plugin = plugin;
        foreach (var name in Windows)
        {
            Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, name, ReadWindow);
            Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostDraw, name, ReadWindow);
        }
        Plugin.Framework.Update += CheckDeposit;
        Plugin.Framework.Update += CheckRefund;
        Config.Bids.RemoveAll(b => b.Expired);
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= CheckDeposit;
        Plugin.Framework.Update -= CheckRefund;
        Plugin.AddonLifecycle.UnregisterListener(ReadWindow);
    }

    /// <summary>This period's bids across all your characters, newest first, without the ones already refunded.</summary>
    public IReadOnlyList<BidRecord> Current => Config.Bids.Where(b => !b.Expired && !b.Settled).OrderByDescending(b => b.BidAtUtc).ToList();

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

    public bool IsMine(OpenPlot plot) => Mine is { Settled: false } b && b.Key == plot.Key && b.WorldId == plot.WorldId;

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

    private static readonly string[] Windows =
    [
        "ContentsInfo", "ContentsInfoDetail", "_NotificationHousingLottery", "HousingLottery", "HousingLotteryStatus", "SelectOk",
        "HousingSignBoard", "SelectYesno", "SelectYesNoTextScroll", "CheckBoxDialogue",
    ];
    private readonly Dictionary<string, long> nextRead = new();
    private static readonly Regex DepositRx = new(@"deposit\s+([\d,]+)\s+gil to enter the lottery for this", RegexOptions.IgnoreCase);
    private sealed record Deposit(ulong Character, OpenPlot Plot, long Gil, long Price);
    private Deposit? pending;
    private long deadline;
    private string lastDiagnostic = "";

    // Opening a dialog alone doesn't mean the player submitted an entry.
    private unsafe void CheckDeposit(Dalamud.Plugin.Services.IFramework framework)
    {
        if (pending is not { } bid) return;
        if (Environment.TickCount64 > deadline || bid.Character != Plugin.PlayerState.ContentId)
        {
            pending = null;
            return;
        }
        var inventory = InventoryManager.Instance();
        if (inventory == null || bid.Gil - inventory->GetGil() != bid.Price) return;
        pending = null;
        if (Mine == null) Mark(bid.Plot, automatic: true);
    }

    private unsafe void WatchDeposit(string text)
    {
        var match = DepositRx.Match(text);
        if (!match.Success || !long.TryParse(match.Groups[1].Value.Replace(",", ""), out var price) || price <= 0) return;
        deadline = Environment.TickCount64 + 10000;
        var id = Plugin.PlayerState.ContentId;
        if (pending is { } active && active.Character == id && active.Price == price) return;
        var inventory = InventoryManager.Instance();
        if (id == 0 || inventory == null || PlotHere() is not { } plot) return;
        pending = new Deposit(id, plot, inventory->GetGil(), price);
        Plugin.Log.Information("[Bids] Watching for a lottery deposit.");
    }

    // The placard's two refund prompts: "Accept a full refund of your deposit of 3,000,000 gil?" after a loss, and "Accept the
    // remaining refund of 1,500,000 gil?" when a win wasn't claimed in time.
    private static readonly Regex RefundRx = new(@"Accept (?:a full|the remaining) refund of (?:your deposit of )?([\d,]+)\s+gil", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private sealed record Refund(ulong Character, long Gil, long Amount);
    private Refund? refund;
    private long refundDeadline;

    /// <summary>The amount a refund prompt offers, or null when the text isn't one.</summary>
    internal static long? ReadRefund(string text) =>
        long.TryParse(RefundRx.Match(text).Groups[1].Value.Replace(",", ""), out var amount) && amount > 0 ? amount : null;

    private unsafe void WatchRefund(string text)
    {
        if (ReadRefund(text) is not { } amount) return;
        // The prompt is read again while it's open, so this runs out 10 seconds after it closes.
        refundDeadline = Environment.TickCount64 + 10000;
        var id = Plugin.PlayerState.ContentId;
        if (refund is { } active && active.Character == id && active.Amount == amount) return;
        var inventory = InventoryManager.Instance();
        if (id == 0 || inventory == null) return;
        refund = new Refund(id, inventory->GetGil(), amount);
        Plugin.Log.Information("[Bids] Watching for a lottery refund.");
    }

    // The prompt alone doesn't mean the refund was taken: wait for the gil to arrive.
    private unsafe void CheckRefund(Dalamud.Plugin.Services.IFramework framework)
    {
        if (refund is not { } r) return;
        if (Environment.TickCount64 > refundDeadline || r.Character != Plugin.PlayerState.ContentId)
        {
            refund = null;
            return;
        }
        var inventory = InventoryManager.Instance();
        if (inventory == null || inventory->GetGil() - r.Gil != r.Amount) return;
        refund = null;

        // The game allows one unclaimed entry per character, so the refund settles every bid whose entry period is over.
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var over = Config.Bids.Where(b => b.CharacterId == r.Character && !b.Settled && b.EntryEndsUnix <= now).ToList();
        foreach (var bid in over) bid.Settled = bid.Checked = true;
        if (over.Count > 0) Config.Save();
        Plugin.Log.Information($"[Bids] Refund claimed, {over.Count} bid(s) cleared.");
    }

    private static readonly Regex DistrictRx = new(@"(Mist|Lavender Beds|Goblet|Shirogane|Empyreum)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex WardRx = new(@"(?:Ward\s*(\d{1,2})(?!\d))|(?:(\d{1,2})(?:st|nd|rd|th)?\s*Ward)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PlotRx = new(@"(?:Plot\s*(\d{1,2})(?!\d))|(?:(\d{1,2})(?:st|nd|rd|th)?\s*Plot)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NumberRx = new(@"Lottery Number[:\s|]*([0-9,]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Controls = new(@"[\x00-\x1F\x7F]+|\uFFFD", RegexOptions.Compiled);

    // Server data can arrive after setup without another refresh event.
    private unsafe void ReadWindow(AddonEvent type, AddonArgs args)
    {
        try
        {
            var name = args.AddonName;
            var now = Environment.TickCount64;
            if (type == AddonEvent.PostDraw && now < nextRead.GetValueOrDefault(name)) return;
            nextRead[name] = now + 350;
            var addon = (AtkUnitBase*)args.Addon.Address;
            if (addon == null || !Plugin.PlayerState.IsLoaded) return;
            var text = new StringBuilder();
            CollectText(&addon->UldManager, text, 0);
            var all = text.ToString();
            if (name is "SelectYesno" or "SelectYesNoTextScroll" or "CheckBoxDialogue")
            {
                WatchDeposit(all);
                WatchRefund(all);
                return;
            }
            var timer = name.StartsWith("ContentsInfo", StringComparison.Ordinal) || name.Contains("HousingLottery", StringComparison.Ordinal);
            if (timer && (type == AddonEvent.PostSetup || all.Contains("Lottery", StringComparison.OrdinalIgnoreCase)))
            {
                var diagnostic = $"{name}: current entry label={all.Contains("Current Entry")}, number={NumberRx.IsMatch(all)}, address={Address(all) != null}";
                if (diagnostic != lastDiagnostic) Plugin.Log.Information($"[Bids] {diagnostic}");
                lastDiagnostic = diagnostic;
            }
            if (ReadEntry(all, timer) is { } entry) Confirm(entry.Key, entry.Number);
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
            if (node == null || !node->IsVisible()) continue;
            if (node->Type == NodeType.Text)
            {
                var t = Controls.Replace(new ReadOnlySeStringSpan(((AtkTextNode*)node)->NodeText.AsSpan()).ExtractText(), " ").Trim();
                if (t.Length > 0) into.Append(t).Append(" | ");
            }
            else if ((int)node->Type >= 1000)
            {
                var component = ((AtkComponentNode*)node)->Component;
                if (component != null) CollectText(&component->UldManager, into, depth + 1);
            }
        }
    }

    internal static (PlotKey Key, int? Number)? ReadEntry(string text, bool timer)
    {
        int? number = int.TryParse(NumberRx.Match(text).Groups[1].Value.Replace(",", ""), out var n) && n > 0 ? n : null;
        // A placard has an address even if all you did was look at it.
        if (number == null && !(timer && text.Contains("Current Entry", StringComparison.OrdinalIgnoreCase))) return null;
        if (Address(text) is not { } key) return null;
        return (key, number);
    }

    private static PlotKey? Address(string text)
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
            return new PlotKey(d.TerritoryId, wardNo, plotNo);
        }
        return null;
    }

    private void Confirm(PlotKey key, int? number)
    {
        if (Plugin.PlayerState.ContentId == 0 || LotteryClock.HomeWorldId == 0) return;
        if (Mine is { } existing && existing.Key == key)
        {
            // A partial redraw must not erase the number or reset a checked result.
            if (existing.Confirmed && (number == null || existing.LotteryNumber == number)) return;
            existing.Confirmed = true;
            existing.LotteryNumber = number ?? existing.LotteryNumber;
            Config.Save();
        }
        else
        {
            var plot = plugin.Paissa.Snapshot.FirstOrDefault(p => p.Key == key && p.WorldId == LotteryClock.HomeWorldId)
                       ?? new OpenPlot { WorldId = LotteryClock.HomeWorldId, DistrictId = key.DistrictId, WardNumber = key.Ward, PlotNumber = key.Plot, Size = -1 };
            Mark(plot, automatic: true, confirmed: true, lotteryNumber: number);
        }
        Plugin.Log.Information("[Bids] Confirmed a lottery entry from the game.");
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
