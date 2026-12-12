using System.Text.Json;
using System.Text.Json.Serialization;

namespace CozyHomeFinder;

[Flags]
public enum PurchaseSystem
{
    None = 0,
    Lottery = 1,
    FreeCompany = 2,
    Individual = 4,
}

public enum LottoPhase
{
    Entry = 1,
    Results = 2,
    Unavailable = 3,
}

/// <summary>An open plot as PaissaDB reports it. Ward and plot numbers are 0-indexed, as in the API.</summary>
public sealed class OpenPlot
{
    public int WorldId { get; set; }
    public int DistrictId { get; set; }
    public int WardNumber { get; set; }
    public int PlotNumber { get; set; }
    public int Size { get; set; }
    public long Price { get; set; }
    public double LastUpdatedTime { get; set; }
    public double FirstSeenTime { get; set; }
    public double EstTimeOpenMin { get; set; }
    public double EstTimeOpenMax { get; set; }
    public PurchaseSystem PurchaseSystem { get; set; }
    public int? LottoEntries { get; set; }
    public LottoPhase? LottoPhase { get; set; }
    public long? LottoPhaseUntil { get; set; }

    /// <summary>Only set for a bid on another world; Go and the map use it instead of the tracked home world.</summary>
    [JsonIgnore] public string? WorldName { get; set; }
    [JsonIgnore] public PlotKey Key => new(DistrictId, WardNumber, PlotNumber);
    [JsonIgnore] public bool IsLottery => PurchaseSystem.HasFlag(PurchaseSystem.Lottery);
    [JsonIgnore] public bool AllowsFc => PurchaseSystem.HasFlag(PurchaseSystem.FreeCompany);
    [JsonIgnore] public bool AllowsIndividual => PurchaseSystem.HasFlag(PurchaseSystem.Individual);
    /// <summary>True when you could place a bid (or buy, for first-come plots) right now.</summary>
    [JsonIgnore] public bool BiddableNow => !IsLottery || (LottoPhase == CozyHomeFinder.LottoPhase.Entry && !PhaseExpired);
    /// <summary>True when the stored phase has run out and the data hasn't caught up yet.</summary>
    [JsonIgnore] public bool PhaseExpired => LottoPhaseUntil is { } until && until < DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

public readonly record struct PlotKey(int DistrictId, int Ward, int Plot);

/// <summary>The world's lottery period right now: bidding (entry) or claiming (results), and when it ends.</summary>
public readonly record struct LotteryStatus(LottoPhase Phase, long UntilUnix)
{
    /// <summary>
    /// Every lottery plot on a world shares one cycle, so the period most plots report (and that hasn't ended) is the
    /// world's. Null when no plot has fresh enough data to say.
    /// </summary>
    public static LotteryStatus? From(IEnumerable<OpenPlot> plots)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var best = plots
            .Where(p => p.LottoPhase is LottoPhase.Entry or LottoPhase.Results && p.LottoPhaseUntil > now)
            .GroupBy(p => (p.LottoPhase!.Value, p.LottoPhaseUntil!.Value))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        return best == null ? null : new LotteryStatus(best.Key.Item1, best.Key.Item2);
    }
}

public sealed class PlotSold
{
    public int WorldId { get; set; }
    public int DistrictId { get; set; }
    public int WardNumber { get; set; }
    public int PlotNumber { get; set; }
}

public sealed class DistrictDetail
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<OpenPlot> OpenPlots { get; set; } = new();
}

public sealed class WorldDetail
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<DistrictDetail> Districts { get; set; } = new();
}

public static class PaissaJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };
}
