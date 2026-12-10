using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

public sealed class MainWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Config;

    private int seenVersion = -1;
    private int seenFilterHash;
    private List<OpenPlot> shown = new();
    private PlotKey? selected;
    private int sortColumn = ColEntries;
    private bool sortAscending = true;

    private const int ColDistrict = 0, ColWard = 1, ColPlot = 2, ColSize = 3, ColPrice = 4, ColWho = 5, ColEntries = 6,
        ColPhase = 7, ColSeen = 8, ColGo = 9;

    private static readonly Vector4 SmallColor = new(0.45f, 0.80f, 0.55f, 1f);
    private static readonly Vector4 MediumColor = new(0.40f, 0.65f, 0.95f, 1f);
    private static readonly Vector4 LargeColor = new(0.85f, 0.55f, 0.95f, 1f);
    private static readonly Vector4 Dim = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 Warn = new(0.95f, 0.75f, 0.35f, 1f);

    public MainWindow(Plugin plugin) : base("CozyHomeFinder###CozyHomeFinderMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(620, 300), MaximumSize = new Vector2(4000, 4000) };
        Size = new Vector2(1050, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose() { }

    public override void Draw()
    {
        var paissa = plugin.Paissa;
        DrawHeader(paissa);
        DrawFilters();
        ImGui.Separator();

        if (paissa.WorldId == 0)
        {
            ImGui.TextColored(Dim, "Log in to see open plots on your character's home world.");
            return;
        }

        RefreshShown(paissa);

        var avail = ImGui.GetContentRegionAvail();
        var mapWidth = Config.ShowMap ? Math.Clamp(Config.MapWidth * ImGuiHelpers.GlobalScale, 200f, avail.X * 0.6f) : 0f;
        var spacing = Config.ShowMap ? ImGui.GetStyle().ItemSpacing.X : 0f;

        using (var list = ImRaii.Child("##plots", new Vector2(avail.X - mapWidth - spacing, avail.Y)))
        {
            if (list) DrawTable(paissa);
        }

        if (Config.ShowMap)
        {
            ImGui.SameLine();
            using var map = ImRaii.Child("##map", new Vector2(mapWidth, avail.Y), true);
            if (map) DrawMapPanel(paissa);
        }
    }

    private void DrawHeader(PaissaClient paissa)
    {
        if (paissa.WorldId != 0)
        {
            ImGui.TextUnformatted($"{paissa.WorldName}: {paissa.Snapshot.Count} open, {shown.Count} shown");
            ImGui.SameLine();
            var statusColor = paissa.Live ? SmallColor : Warn;
            ImGui.TextColored(statusColor, paissa.Status);
            if (paissa.LastError != null && ImGui.IsItemHovered())
                ImGui.SetTooltip(paissa.LastError);
            if (paissa.LastFetchLocal is { } fetched)
            {
                ImGui.SameLine();
                ImGui.TextColored(Dim, $"list fetched {fetched:t}");
            }
            DrawPhase(LotteryStatus.From(paissa.Snapshot));
        }

        var right = ImGui.GetWindowContentRegionMax().X;
        var buttonWidth = ImGui.GetFrameHeight();
        ImGui.SameLine(right - buttonWidth * 3 - ImGui.GetStyle().ItemSpacing.X * 2);

        using (ImRaii.Disabled(paissa.WorldId == 0 || !paissa.CanRefresh))
        {
            if (IconButton(FontAwesomeIcon.SyncAlt, "refresh")) paissa.RequestRefresh();
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Fetch the whole list again (live updates keep it current on their own)");
        ImGui.SameLine();
        if (IconButton(FontAwesomeIcon.Map, "map"))
        {
            Config.ShowMap = !Config.ShowMap;
            Config.Save();
        }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(Config.ShowMap ? "Hide the ward map" : "Show the ward map");
        ImGui.SameLine();
        if (IconButton(FontAwesomeIcon.Cog, "settings")) plugin.OpenSettings();
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Settings");
    }

    private void DrawFilters()
    {
        var changed = false;
        foreach (var d in HousingData.Districts)
        {
            var on = !Config.HiddenDistricts.Contains(d.TerritoryId);
            if (ImGui.Checkbox($"{d.Short}##d{d.TerritoryId}", ref on))
            {
                if (on) Config.HiddenDistricts.Remove(d.TerritoryId);
                else Config.HiddenDistricts.Add(d.TerritoryId);
                changed = true;
            }
            ImGui.SameLine();
        }
        ImGui.TextColored(Dim, "|");
        ImGui.SameLine();

        var s = Config.ShowSmall; if (ImGui.Checkbox("S##size", ref s)) { Config.ShowSmall = s; changed = true; }
        ImGui.SameLine();
        var m = Config.ShowMedium; if (ImGui.Checkbox("M##size", ref m)) { Config.ShowMedium = m; changed = true; }
        ImGui.SameLine();
        var l = Config.ShowLarge; if (ImGui.Checkbox("L##size", ref l)) { Config.ShowLarge = l; changed = true; }
        ImGui.SameLine();
        ImGui.TextColored(Dim, "|");
        ImGui.SameLine();

        var p = Config.ShowPrivate; if (ImGui.Checkbox("Private", ref p)) { Config.ShowPrivate = p; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Plots individuals can bid on");
        ImGui.SameLine();
        var fc = Config.ShowFc; if (ImGui.Checkbox("FC", ref fc)) { Config.ShowFc = fc; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Plots free companies can bid on");
        ImGui.SameLine();
        ImGui.TextColored(Dim, "|");
        ImGui.SameLine();
        var now = Config.OnlyBiddableNow; if (ImGui.Checkbox("Biddable now", ref now)) { Config.OnlyBiddableNow = now; changed = true; }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Hide plots in the results period or closed until the next entry period");

        if (changed) Config.Save();
    }

    private int FilterHash() => HashCode.Combine(
        string.Join(",", Config.HiddenDistricts.Order()),
        HashCode.Combine(Config.ShowSmall, Config.ShowMedium, Config.ShowLarge),
        HashCode.Combine(Config.ShowPrivate, Config.ShowFc, Config.OnlyBiddableNow),
        sortColumn, sortAscending);

    private void RefreshShown(PaissaClient paissa)
    {
        var hash = FilterHash();
        if (paissa.Version == seenVersion && hash == seenFilterHash) return;
        seenVersion = paissa.Version;
        seenFilterHash = hash;

        IEnumerable<OpenPlot> q = paissa.Snapshot.Where(Passes);
        q = sortColumn switch
        {
            ColDistrict => Order(q, x => x.DistrictId),
            ColWard => Order(q, x => x.WardNumber),
            ColPlot => Order(q, x => x.PlotNumber),
            ColSize => Order(q, x => x.Size),
            ColPrice => Order(q, x => x.Price),
            ColWho => Order(q, x => (int)x.PurchaseSystem),
            ColEntries => Order(q, x => x.LottoEntries ?? int.MaxValue),
            ColPhase => Order(q, x => (int?)x.LottoPhase ?? 0),
            ColSeen => Order(q, x => -x.LastUpdatedTime),
            _ => q.OrderBy(_ => 0),
        };
        shown = ((IOrderedEnumerable<OpenPlot>)q)
            .ThenBy(x => x.DistrictId).ThenBy(x => x.WardNumber).ThenBy(x => x.PlotNumber).ToList();
    }

    private IOrderedEnumerable<OpenPlot> Order<T>(IEnumerable<OpenPlot> q, Func<OpenPlot, T> key) =>
        sortAscending ? q.OrderBy(key) : q.OrderByDescending(key);

    private bool Passes(OpenPlot p)
    {
        if (Config.HiddenDistricts.Contains(p.DistrictId)) return false;
        var sizeOk = p.Size switch { 0 => Config.ShowSmall, 1 => Config.ShowMedium, 2 => Config.ShowLarge, _ => true };
        if (!sizeOk) return false;
        // A plot passes when any buyer type it allows is ticked.
        if (!((Config.ShowPrivate && p.AllowsIndividual) || (Config.ShowFc && p.AllowsFc))) return false;
        if (Config.OnlyBiddableNow && !p.BiddableNow) return false;
        return true;
    }

    private void DrawTable(PaissaClient paissa)
    {
        if (shown.Count == 0)
        {
            ImGui.TextColored(Dim, paissa.Snapshot.Count == 0 ? "No open plots loaded yet." : "No plots match the filters.");
            return;
        }

        const ImGuiTableFlags flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.ScrollY |
                                      ImGuiTableFlags.Sortable | ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.Resizable;
        using var table = ImRaii.Table("##plotTable", 10, flags);
        if (!table) return;

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("District", ImGuiTableColumnFlags.None, 0, ColDistrict);
        ImGui.TableSetupColumn("Ward", ImGuiTableColumnFlags.None, 0, ColWard);
        ImGui.TableSetupColumn("Plot", ImGuiTableColumnFlags.None, 0, ColPlot);
        ImGui.TableSetupColumn("Size", ImGuiTableColumnFlags.None, 0, ColSize);
        ImGui.TableSetupColumn("Price", ImGuiTableColumnFlags.None, 0, ColPrice);
        ImGui.TableSetupColumn("Who", ImGuiTableColumnFlags.None, 0, ColWho);
        ImGui.TableSetupColumn("Entries", ImGuiTableColumnFlags.DefaultSort, 0, ColEntries);
        ImGui.TableSetupColumn("Phase", ImGuiTableColumnFlags.WidthStretch, 0, ColPhase);
        ImGui.TableSetupColumn("Seen", ImGuiTableColumnFlags.None, 0, ColSeen);
        ImGui.TableSetupColumn("", ImGuiTableColumnFlags.NoSort | ImGuiTableColumnFlags.NoResize, 0, ColGo);
        ImGui.TableHeadersRow();

        var specs = ImGui.TableGetSortSpecs();
        if (specs.SpecsDirty)
        {
            if (specs.SpecsCount > 0)
            {
                sortColumn = (int)specs.Specs.ColumnUserID;
                sortAscending = specs.Specs.SortDirection == ImGuiSortDirection.Ascending;
            }
            specs.SpecsDirty = false;
        }

        foreach (var plot in shown)
        {
            ImGui.TableNextRow();
            var district = HousingData.Get(plot.DistrictId);
            var isSelected = selected == plot.Key;

            ImGui.TableSetColumnIndex(ColDistrict);
            if (ImGui.Selectable($"{district?.Name ?? plot.DistrictId.ToString()}##{plot.Key}", isSelected,
                    ImGuiSelectableFlags.SpanAllColumns | ImGuiSelectableFlags.AllowItemOverlap))
                selected = plot.Key;

            ImGui.TableSetColumnIndex(ColWard);
            ImGui.TextUnformatted((plot.WardNumber + 1).ToString());
            ImGui.TableSetColumnIndex(ColPlot);
            ImGui.TextUnformatted((plot.PlotNumber + 1).ToString());
            if (plot.PlotNumber >= 30 && ImGui.IsItemHovered()) ImGui.SetTooltip("Subdivision");
            ImGui.TableSetColumnIndex(ColSize);
            ImGui.TextColored(SizeColor(plot.Size), HousingData.SizeName(plot.Size));
            ImGui.TableSetColumnIndex(ColPrice);
            ImGui.TextUnformatted(plot.Price.ToString("N0"));
            ImGui.TableSetColumnIndex(ColWho);
            ImGui.TextUnformatted(WhoText(plot));
            ImGui.TableSetColumnIndex(ColEntries);
            ImGui.TextUnformatted(plot.LottoEntries?.ToString() ?? (plot.IsLottery ? "?" : "-"));
            ImGui.TableSetColumnIndex(ColPhase);
            DrawPhase(plot);
            ImGui.TableSetColumnIndex(ColSeen);
            ImGui.TextColored(Dim, Ago(plot.LastUpdatedTime));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Last seen by a PaissaDB contributor {Local(plot.LastUpdatedTime):g}\nFirst seen open {Local(plot.FirstSeenTime):g}");

            ImGui.TableSetColumnIndex(ColGo);
            if (ImGui.SmallButton($"Go##{plot.Key}"))
            {
                selected = plot.Key;
                plugin.SendGo(plot);
            }
            if (ImGui.IsItemHovered()) ImGui.SetTooltip(plugin.DescribeGo(plot));
            if (ImGui.BeginPopupContextItem($"##goctx{plot.Key}"))
            {
                if (ImGui.Selectable("Copy the Lifestream command")) ImGui.SetClipboardText(plugin.LifestreamLine(plot));
                ImGui.EndPopup();
            }
        }
    }

    private static readonly Vector4 ClaimColor = new(0.72f, 0.82f, 0.55f, 1f);

    /// <summary>Whole-world lottery period: bidding (entry) or claiming (results), with time left.</summary>
    private static void DrawPhase(LotteryStatus? status)
    {
        if (status is not { } s)
        {
            ImGui.TextColored(Dim, "Lottery period unknown (no recent plot data)");
            return;
        }
        var bidding = s.Phase == LottoPhase.Entry;
        ImGui.TextColored(bidding ? Warn : ClaimColor, bidding ? "Bidding open" : "Claiming period");
        ImGui.SameLine();
        ImGui.TextColored(Dim, $"{Left(s.UntilUnix)} left");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(bidding
                ? $"Bids can be placed until {Local(s.UntilUnix):g}"
                : $"Winners claim and others collect refunds until {Local(s.UntilUnix):g}");
    }

    private void DrawPhase(OpenPlot plot)
    {
        if (!plot.IsLottery)
        {
            ImGui.TextUnformatted("First come");
            return;
        }
        var (text, color) = plot.LottoPhase switch
        {
            LottoPhase.Entry => ("Entry", SmallColor),
            LottoPhase.Results => ("Results", Warn),
            LottoPhase.Unavailable => ("Closed", Dim),
            _ => ("Unknown", Dim),
        };
        ImGui.TextColored(color, text);
        if (plot.LottoPhaseUntil is { } until)
        {
            ImGui.SameLine();
            if (plot.PhaseExpired)
                ImGui.TextColored(Warn, "(ended, not rescanned)");
            else
                ImGui.TextColored(Dim, $"{Left(until)} left");
            if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Until {Local(until):g}");
        }
    }

    private void DrawMapPanel(PaissaClient paissa)
    {
        var plot = selected is { } key ? paissa.Snapshot.FirstOrDefault(p => p.Key == key) : null;
        if (plot == null)
        {
            ImGui.TextColored(Dim, selected == null ? "Pick a plot to see its ward." : "That plot is no longer open.");
            return;
        }

        var district = HousingData.Get(plot.DistrictId);
        var sub = plot.PlotNumber >= 30;
        ImGui.TextUnformatted($"{district?.Name} ward {plot.WardNumber + 1}{(sub ? ", subdivision" : "")}");
        ImGui.TextColored(Dim, $"Plot {plot.PlotNumber + 1}, {HousingData.SizeName(plot.Size)}, {plot.Price:N0} gil");

        var pins = HousingData.GetPins(plot.DistrictId);
        if (pins.Length < 60)
        {
            ImGui.TextColored(Warn, "No map data for this district.");
            return;
        }

        var first = sub ? 30 : 0;
        var half = pins.Skip(first).Take(30).ToArray();
        var min = new Vector2(half.Min(x => x.Pixel.X), half.Min(x => x.Pixel.Y));
        var max = new Vector2(half.Max(x => x.Pixel.X), half.Max(x => x.Pixel.Y));
        // Pad, then square the crop so the map isn't stretched.
        const float pad = 70f;
        min -= new Vector2(pad);
        max += new Vector2(pad);
        var extent = Math.Max(max.X - min.X, max.Y - min.Y);
        var center = (min + max) / 2f;
        min = center - new Vector2(extent / 2f);
        max = center + new Vector2(extent / 2f);

        var avail = ImGui.GetContentRegionAvail();
        var side = Math.Min(avail.X, avail.Y);
        if (side < 50) return;
        var origin = ImGui.GetCursorScreenPos();
        var scale = side / extent;
        Vector2 ToScreen(Vector2 px) => origin + (px - min) * scale;

        var draw = ImGui.GetWindowDrawList();
        var mapPath = half.FirstOrDefault(x => !string.IsNullOrEmpty(x.MapPath)).MapPath;
        if (string.IsNullOrEmpty(mapPath)) return;
        var texture = Plugin.Textures.GetFromGame(mapPath).GetWrapOrEmpty();
        draw.AddImage(texture.Handle, origin, origin + new Vector2(side), min / 2048f, max / 2048f);
        ImGui.Dummy(new Vector2(side));

        var openHere = paissa.Snapshot
            .Where(p => p.DistrictId == plot.DistrictId && p.WardNumber == plot.WardNumber && (p.PlotNumber >= 30) == sub)
            .ToDictionary(p => p.PlotNumber);

        var mouse = ImGui.GetMousePos();
        var radius = Math.Max(6f, 8f * ImGuiHelpers.GlobalScale);
        OpenPlot? hovered = null;
        var hoveredNumber = -1;
        for (var i = 0; i < 30; i++)
        {
            var number = first + i;
            var pos = ToScreen(half[i].Pixel);
            var label = (number + 1).ToString();
            var labelSize = ImGui.CalcTextSize(label);
            if (openHere.TryGetValue(number, out var open))
            {
                var color = SizeColor(open.Size);
                if (open != plot && !Passes(open)) color = color with { W = 0.45f };
                draw.AddCircleFilled(pos, radius, ImGui.GetColorU32(color));
                draw.AddCircle(pos, radius, ImGui.GetColorU32(new Vector4(0, 0, 0, 0.8f)), 0, 1.5f);
                draw.AddText(pos - labelSize / 2f, ImGui.GetColorU32(new Vector4(0, 0, 0, 1)), label);
                if (number == plot.PlotNumber)
                    draw.AddCircle(pos, radius + 4f, ImGui.GetColorU32(new Vector4(1, 1, 1, 1)), 0, 2.5f);
            }
            else
            {
                draw.AddCircleFilled(pos, radius * 0.45f, ImGui.GetColorU32(new Vector4(0.1f, 0.1f, 0.1f, 0.55f)));
            }
            if (ImGui.IsWindowHovered() && Vector2.Distance(mouse, pos) <= radius + 2f)
            {
                hovered = open;
                hoveredNumber = number;
            }
        }

        if (hoveredNumber >= 0)
        {
            if (hovered != null)
            {
                ImGui.SetTooltip($"Plot {hovered.PlotNumber + 1}, {HousingData.SizeName(hovered.Size)}\n{hovered.Price:N0} gil, {WhoText(hovered)}\n" +
                                 $"Entries: {hovered.LottoEntries?.ToString() ?? "?"}\nClick to select");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) selected = hovered.Key;
            }
            else
            {
                ImGui.SetTooltip($"Plot {hoveredNumber + 1} (owned)");
            }
        }

        ImGui.Spacing();
        if (ImGui.Button($"Go to plot {plot.PlotNumber + 1}")) plugin.SendGo(plot);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(plugin.DescribeGo(plot));
    }

    private static string WhoText(OpenPlot p) => (p.AllowsIndividual, p.AllowsFc) switch
    {
        (true, true) => "Both",
        (true, false) => "Private",
        (false, true) => "FC",
        _ => "?",
    };

    private static Vector4 SizeColor(int size) => size switch { 0 => SmallColor, 1 => MediumColor, 2 => LargeColor, _ => Dim };

    private static DateTime Local(double unix) => DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000)).LocalDateTime;

    private static string Ago(double unix)
    {
        var span = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000));
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
        return $"{(int)span.TotalDays}d ago";
    }

    private static string Left(long unix)
    {
        var span = DateTimeOffset.FromUnixTimeSeconds(unix) - DateTimeOffset.UtcNow;
        if (span.TotalHours < 1) return $"{Math.Max(0, (int)span.TotalMinutes)}m";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h {span.Minutes}m";
        return $"{(int)span.TotalDays}d {span.Hours}h";
    }

    private static bool IconButton(FontAwesomeIcon icon, string id)
    {
        using var font = ImRaii.PushFont(UiBuilder.IconFont);
        return ImGui.Button($"{icon.ToIconString()}##{id}", new Vector2(ImGui.GetFrameHeight()));
    }
}
