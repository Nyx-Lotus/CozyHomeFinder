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
