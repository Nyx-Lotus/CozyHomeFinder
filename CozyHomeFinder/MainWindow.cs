using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

/// <summary>
/// The main window in the Ledger &amp; Seal look: a header with the wordmark and the lottery period, ledger-tab
/// filters, ruled plot rows, and the ward map as a framed print beside them. Everything is custom drawn
/// (see <see cref="Theme"/>); ImGui supplies the input.
/// </summary>
public sealed class MainWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Config;

    private int seenVersion = -1;
    private int seenFilterHash;
    private List<OpenPlot> shown = new();
    private PlotKey? selected;
    private Column sortColumn = Column.Bids;
    private bool sortAscending = true;
    private float listInkedAt;
    private bool hadPlots;

    private enum Column { District, Ward, Plot, Size, Price, Who, Bids }
    private static readonly (Column Col, string Name, float Weight)[] Columns =
    {
        (Column.District, "District", 2.3f), (Column.Ward, "Ward", 0.85f), (Column.Plot, "Plot", 0.85f),
        (Column.Size, "Size", 1.15f), (Column.Price, "Price", 1.75f), (Column.Who, "Who", 1.1f), (Column.Bids, "Bids", 0.9f),
    };

    private static float S => Theme.S;

    public MainWindow(Plugin plugin) : base("CozyHomeFinder###CozyHomeFinderMain",
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(880, 520), MaximumSize = new Vector2(4000, 4000) };
        Size = new Vector2(1100, 680);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose() { }

    public override void OnOpen()
    {
        Theme.OpenedAt = Theme.Now;
        listInkedAt = Theme.Now;
    }

    public override void PreDraw() => Theme.PushStyle(fullBleed: true);
    public override void PostDraw() => Theme.PopStyle();

    public override void Draw()
    {
        using var font = Theme.Body.Push();
        var paissa = plugin.Paissa;
        RefreshShown(paissa);

        var winPos = ImGui.GetWindowPos();
        var winSize = ImGui.GetWindowSize();
        var pad = 24f * S;
        var headerH = 88f * S;
        DrawHeader(paissa, winPos, winSize, headerH, pad);

        var bodyTop = winPos.Y + headerH + 16 * S;
        var bodyBottom = winPos.Y + winSize.Y - 18 * S;
        var avail = winSize.X - pad * 2;

        if (paissa.WorldId == 0)
        {
            Theme.TextAt(Theme.Heading, new Vector2(winPos.X + pad, bodyTop + 10 * S), Theme.Muted, "Log in to see open plots on your character's home world.");
            return;
        }

        var mapW = Config.ShowMap ? Math.Clamp(Config.MapWidth * S, 260 * S, avail * 0.45f) : 0f;
        var gutter = Config.ShowMap ? 22f * S : 0f;
        var listW = avail - mapW - gutter;
        var listPos = new Vector2(winPos.X + pad, bodyTop);

        DrawList(paissa, listPos, listW, bodyBottom);
        if (Config.ShowMap) DrawMap(paissa, new Vector2(listPos.X + listW + gutter, bodyTop), mapW, bodyBottom);
    }

    // ───────────────────────────── header ─────────────────────────────

    private void DrawHeader(PaissaClient paissa, Vector2 winPos, Vector2 winSize, float headerH, float pad)
    {
        var d = ImGui.GetWindowDrawList();
        var top = winPos;
        var bottom = winPos + new Vector2(winSize.X, headerH);
        d.AddRectFilled(top, bottom, Theme.U(Theme.HeaderBg), 14f * S, ImDrawFlags.RoundCornersTop);
        d.AddLine(new Vector2(top.X, bottom.Y), bottom, Theme.U(Theme.Line), S);

        var titlePos = winPos + new Vector2(pad, 16 * S);
        var titleSize = Theme.TextAt(Theme.Title, titlePos, Theme.Text, "CozyHomeFinder");
        var subY = titlePos.Y + titleSize.Y + 4 * S;
        var x = titlePos.X;
        if (paissa.WorldId != 0)
        {
            x += Theme.Tracked(new Vector2(x, subY), $"{paissa.WorldName} · {paissa.Snapshot.Count} open · {shown.Count} shown · ", Theme.Muted);
            var statusColor = paissa.Live ? Theme.Live : Theme.Warn;
            var w = Theme.Tracked(new Vector2(x, subY), paissa.Live ? "Live" : paissa.Status, statusColor);
            if (paissa.LastError != null && ImGui.IsMouseHoveringRect(new Vector2(x, subY), new Vector2(x + w, subY + 14 * S)))
                ImGui.SetTooltip(paissa.LastError);
        }
        else
        {
            Theme.Tracked(new Vector2(x, subY), "Not logged in", Theme.Muted);
        }

        // Icons on the right, then the lottery period to their left.
        var iconY = winPos.Y + (headerH - 30 * S) / 2f;
        var ix = winPos.X + winSize.X - pad - 30 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Times.ToIconString(), "close", "Close")) IsOpen = false;
        ix -= 34 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Cog.ToIconString(), "settings", "Settings")) plugin.OpenSettings();
        ix -= 34 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Map.ToIconString(), "map", Config.ShowMap ? "Hide the ward map" : "Show the ward map"))
        {
            Config.ShowMap = !Config.ShowMap;
            Config.Save();
        }
        ix -= 34 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        var canRefresh = paissa.WorldId != 0 && paissa.CanRefresh;
        if (Theme.IconButton(FontAwesomeIcon.SyncAlt.ToIconString(), "refresh",
                canRefresh ? "Fetch the whole list again (live updates keep it current on their own)" : "Fetched recently") && canRefresh)
            paissa.RequestRefresh();

        if (paissa.WorldId == 0) return;
        var status = LotteryStatus.From(paissa.Snapshot);
        var indicatorSize = Config.PhaseStyle == PhaseStyle.Seal ? Theme.SealSize(status) : Theme.CycleSize;
        var indicatorPos = new Vector2(ix - 20 * S - indicatorSize.X, winPos.Y + (headerH - indicatorSize.Y) / 2f);
        if (Config.PhaseStyle == PhaseStyle.Seal) Theme.Seal(indicatorPos, status);
        else Theme.CycleBar(indicatorPos, status);

        if (status is { } s && ImGui.IsMouseHoveringRect(indicatorPos, indicatorPos + indicatorSize))
            ImGui.SetTooltip(s.Phase == LottoPhase.Entry
                ? $"Bids can be placed at a plot's placard until {Local(s.UntilUnix):g}."
                : $"Bidding is closed. Winners claim their plot and everyone else collects their refund until {Local(s.UntilUnix):g}.");
    }

    // ───────────────────────────── list ─────────────────────────────

    private void DrawList(PaissaClient paissa, Vector2 pos, float width, float bottom)
    {
        ImGui.SetCursorScreenPos(pos);
        DrawFilters();

        var headerY = ImGui.GetCursorScreenPos().Y + 6 * S;
        var goW = 70f * S;
        var colW = width - goW;
        var totalWeight = Columns.Sum(c => c.Weight);
        var xs = new float[Columns.Length];
        var cx = pos.X + 4 * S;
        for (var i = 0; i < Columns.Length; i++) { xs[i] = cx; cx += colW * Columns[i].Weight / totalWeight; }

        for (var i = 0; i < Columns.Length; i++)
        {
            var (col, name, _) = Columns[i];
            var label = sortColumn == col ? $"{name} {(sortAscending ? "↑" : "↓")}" : name;
            var lw = Theme.MeasureTracked(label);
            ImGui.SetCursorScreenPos(new Vector2(xs[i], headerY));
            if (ImGui.InvisibleButton($"sort{name}", new Vector2(Math.Max(lw, 10 * S), 16 * S)))
            {
                if (sortColumn == col) sortAscending = !sortAscending;
                else { sortColumn = col; sortAscending = true; }
            }
            var hovered = ImGui.IsItemHovered();
            if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            Theme.Tracked(new Vector2(xs[i], headerY), label, sortColumn == col ? Theme.Numeral : hovered ? Theme.Muted : Theme.Faint);
        }
        var ruleY = headerY + 22 * S;
        Theme.InkRule(new Vector2(pos.X, ruleY), width, Theme.Rule, listInkedAt);

        var rowsTop = ruleY + 6 * S;
        ImGui.SetCursorScreenPos(new Vector2(pos.X, rowsTop));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.BeginChild("##rows", new Vector2(width, Math.Max(40 * S, bottom - rowsTop)), false))
        {
            if (shown.Count == 0)
            {
                var msg = paissa.Snapshot.Count == 0 ? "No open plots loaded yet." : "No plots match these filters.";
                Theme.TextAt(Theme.Heading, ImGui.GetCursorScreenPos() + new Vector2(4, 14) * S, Theme.Muted, msg);
            }
            else
            {
                for (var i = 0; i < shown.Count; i++) DrawRow(shown[i], i, width, goW, xs, pos.X);
                ImGui.Dummy(new Vector2(1, 8 * S));
            }
        }
        ImGui.EndChild();
        ImGui.PopStyleVar(2);
    }

    private void DrawRow(OpenPlot plot, int index, float width, float goW, float[] xs, float listX)
    {
        var rowH = 42f * S;
        var pos = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        var isSelected = selected == plot.Key;
        var hovered = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(pos, pos + new Vector2(width - goW, rowH));
        if (isSelected || hovered)
            d.AddRectFilled(pos + new Vector2(0, 2 * S), pos + new Vector2(width, rowH - 2 * S), Theme.U(isSelected ? Theme.RowSelected : Theme.RowHover), 8f * S);

        var dx = pos.X - listX; // the child starts where the list does
        float Center(IFontHandle f, string t) => pos.Y + (rowH - Theme.Measure(f, t).Y) / 2f;
        var district = HousingData.Get(plot.DistrictId)?.Name ?? plot.DistrictId.ToString();
        var ward = (plot.WardNumber + 1).ToString();
        var plotNo = (plot.PlotNumber + 1).ToString();
        Theme.TextAt(Theme.Body, new Vector2(xs[0] + dx, Center(Theme.Body, district)), Theme.Text, district);
        Theme.TextAt(Theme.Numerals, new Vector2(xs[1] + dx, Center(Theme.Numerals, ward)), Theme.Numeral, ward);
        Theme.TextAt(Theme.Numerals, new Vector2(xs[2] + dx, Center(Theme.Numerals, plotNo)), Theme.Numeral, plotNo);
        Theme.TextAt(Theme.Body, new Vector2(xs[3] + dx, Center(Theme.Body, "S")), Theme.SizeColor(plot.Size), HousingData.SizeName(plot.Size));
        Theme.TextAt(Theme.Body, new Vector2(xs[4] + dx, Center(Theme.Body, "0")), Theme.Text, plot.Price.ToString("N0"));
        Theme.TextAt(Theme.Body, new Vector2(xs[5] + dx, Center(Theme.Body, "W")), Theme.Muted, WhoText(plot));
        Theme.TextAt(Theme.Body, new Vector2(xs[6] + dx, Center(Theme.Body, "0")), Theme.Text, plot.LottoEntries?.ToString() ?? (plot.IsLottery ? "?" : "-"));

        Theme.InkDashes(new Vector2(pos.X, pos.Y + rowH - 0.5f * S), width, Theme.Dash, listInkedAt, Math.Min(index, 20) * 0.035f);

        ImGui.SetCursorScreenPos(pos);
        if (ImGui.InvisibleButton($"row{plot.Key}", new Vector2(width - goW, rowH))) selected = plot.Key;
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            ImGui.SetTooltip(RowTooltip(plot));
        }

        var pill = new Vector2(56, 28) * S;
        ImGui.SetCursorScreenPos(pos + new Vector2(width - goW + (goW - pill.X) / 2f, (rowH - pill.Y) / 2f));
        if (Theme.Pill($"go{plot.Key}", "Go", pill))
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

        ImGui.SetCursorScreenPos(pos + new Vector2(0, rowH));
    }

    private static string RowTooltip(OpenPlot p)
    {
        var phase = !p.IsLottery ? "First come, first served"
            : p.LottoPhase switch
            {
                LottoPhase.Entry when p.PhaseExpired => "Entry period ended (not rescanned since)",
                LottoPhase.Entry => $"Taking bids for {Theme.Left(p.LottoPhaseUntil ?? 0)}",
                LottoPhase.Results => "Results period: no new bids",
                LottoPhase.Unavailable => "Closed until the next entry period",
                _ => "Lottery phase unknown",
            };
        var sub = p.PlotNumber >= 30 ? "Subdivision\n" : "";
        return $"{sub}{phase}\nLast seen {Ago(p.LastUpdatedTime)} by a PaissaDB contributor";
    }

    // ───────────────────────────── filters ─────────────────────────────

    private void DrawFilters()
    {
        var changed = false;
        var gap = 16f * S;
        var allOn = Config.HiddenDistricts.Count == 0;
        if (Theme.Tab("All districts", allOn, "tab-all")) { Config.HiddenDistricts.Clear(); changed = true; }
        foreach (var d in HousingData.Districts)
        {
            ImGui.SameLine(0, gap);
            var on = !allOn && !Config.HiddenDistricts.Contains(d.TerritoryId);
            if (Theme.Tab(d.Name.Replace("The ", ""), on, $"tab{d.TerritoryId}"))
            {
                if (allOn)
                {
                    // From "all", picking a district shows just that one.
                    Config.HiddenDistricts = HousingData.Districts.Where(x => x.TerritoryId != d.TerritoryId).Select(x => x.TerritoryId).ToHashSet();
                }
                else if (on) Config.HiddenDistricts.Add(d.TerritoryId);
                else Config.HiddenDistricts.Remove(d.TerritoryId);
                if (Config.HiddenDistricts.Count >= HousingData.Districts.Length) Config.HiddenDistricts.Clear();
                changed = true;
            }
        }

        // Second line: size, who can bid, and whether bidding is open.
        if (Theme.Tab("Small", Config.ShowSmall, "sz-s")) { Config.ShowSmall = !Config.ShowSmall; changed = true; }
        ImGui.SameLine(0, gap);
        if (Theme.Tab("Medium", Config.ShowMedium, "sz-m")) { Config.ShowMedium = !Config.ShowMedium; changed = true; }
        ImGui.SameLine(0, gap);
        if (Theme.Tab("Large", Config.ShowLarge, "sz-l")) { Config.ShowLarge = !Config.ShowLarge; changed = true; }

        Divider(gap);
        if (Theme.Tab("Private", Config.ShowPrivate, "who-p")) { Config.ShowPrivate = !Config.ShowPrivate; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Plots individuals can bid on");
        ImGui.SameLine(0, gap);
        if (Theme.Tab("FC", Config.ShowFc, "who-fc")) { Config.ShowFc = !Config.ShowFc; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Plots free companies can bid on");

        Divider(gap);
        if (Theme.Tab("Biddable now", Config.OnlyBiddableNow, "bid-now")) { Config.OnlyBiddableNow = !Config.OnlyBiddableNow; changed = true; }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Hide plots in the results period or closed until the next entry period");

        if (changed) Config.Save();
    }

    private static void Divider(float gap)
    {
        ImGui.SameLine(0, gap);
        var p = ImGui.GetCursorScreenPos();
        var h = ImGui.GetTextLineHeight();
        ImGui.GetWindowDrawList().AddLine(p + new Vector2(0, 2 * S), p + new Vector2(0, h), Theme.U(Theme.Rule), S);
        ImGui.Dummy(new Vector2(1, h));
        ImGui.SameLine(0, gap);
    }

    private int FilterHash() => HashCode.Combine(
        string.Join(",", Config.HiddenDistricts.Order()),
        HashCode.Combine(Config.ShowSmall, Config.ShowMedium, Config.ShowLarge),
        HashCode.Combine(Config.ShowPrivate, Config.ShowFc, Config.OnlyBiddableNow),
        sortColumn, sortAscending);

    private void RefreshShown(PaissaClient paissa)
    {
        var hash = FilterHash();
        var hasPlots = paissa.Snapshot.Count > 0;
        // Re-ink the rules when the view changes or the first list arrives, not on every live update.
        if (hash != seenFilterHash || (hasPlots && !hadPlots)) listInkedAt = Theme.Now;
        hadPlots = hasPlots;
        if (paissa.Version == seenVersion && hash == seenFilterHash) return;
        seenVersion = paissa.Version;
        seenFilterHash = hash;

        var q = paissa.Snapshot.Where(Passes);
        IOrderedEnumerable<OpenPlot> ordered = sortColumn switch
        {
            Column.District => Order(q, x => x.DistrictId),
            Column.Ward => Order(q, x => x.WardNumber),
            Column.Plot => Order(q, x => x.PlotNumber),
            Column.Size => Order(q, x => x.Size),
            Column.Price => Order(q, x => x.Price),
            Column.Who => Order(q, x => (int)x.PurchaseSystem),
            _ => Order(q, x => x.LottoEntries ?? int.MaxValue),
        };
        shown = ordered.ThenBy(x => x.DistrictId).ThenBy(x => x.WardNumber).ThenBy(x => x.PlotNumber).ToList();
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

    // ───────────────────────────── map ─────────────────────────────

    private void DrawMap(PaissaClient paissa, Vector2 pos, float width, float bottom)
    {
        var d = ImGui.GetWindowDrawList();
        var plot = selected is { } key ? paissa.Snapshot.FirstOrDefault(p => p.Key == key) : null;
        if (plot == null)
        {
            var msg = selected == null ? "Pick a plot to see its ward." : "That plot is no longer open.";
            d.AddRect(pos, new Vector2(pos.X + width, pos.Y + width), Theme.U(Theme.Line), 6f * S, ImDrawFlags.None, S);
            var ms = Theme.Measure(Theme.Heading, msg);
            Theme.TextAt(Theme.Heading, pos + new Vector2((width - ms.X) / 2f, (width - ms.Y) / 2f), Theme.Faint, msg);
            return;
        }

        var pins = HousingData.GetPins(plot.DistrictId);
        var district = HousingData.Get(plot.DistrictId);
        var sub = plot.PlotNumber >= 30;
        var inset = 10f * S;
        var captionText = $"{district?.Name.Replace("The ", "")}, ward {plot.WardNumber + 1}{(sub ? " sub" : "")} · plot {plot.PlotNumber + 1}";
        var captionH = Theme.Measure(Theme.Heading, captionText).Y;

        // Room left for details and the button decides how big the print can be.
        var below = 110f * S;
        var side = Math.Min(width - inset * 2, bottom - pos.Y - below - inset * 3 - captionH);
        side = Math.Max(side, 120 * S);
        var paperW = side + inset * 2;
        var paperH = inset + side + 8 * S + captionH + inset;
        var paperPos = pos + new Vector2((width - paperW) / 2f, 0);

        // The print: a cream mat with a soft shadow under it.
        for (var i = 3; i >= 1; i--)
            d.AddRectFilled(paperPos + new Vector2(0, 2 * i) * S, paperPos + new Vector2(paperW, paperH) + new Vector2(0, 2 * i) * S, Theme.U(new Vector4(0, 0, 0, 0.18f)), 5f * S);
        d.AddRectFilled(paperPos, paperPos + new Vector2(paperW, paperH), Theme.U(Theme.Paper), 4f * S);
        var mapPos = paperPos + new Vector2(inset, inset);
        d.AddRectFilled(mapPos, mapPos + new Vector2(side), Theme.U(Theme.Hex(0x3A2C1F)));

        if (pins.Length >= 60) DrawWard(paissa, plot, pins, mapPos, side);
        else Theme.TextAt(Theme.Body, mapPos + new Vector2(10, 10) * S, Theme.Warn, "No map data for this district.");

        Theme.TextAt(Theme.Heading, new Vector2(mapPos.X + 2 * S, mapPos.Y + side + 8 * S), Theme.PaperInk, captionText);

        var y = paperPos.Y + paperH + 14 * S;
        var line1 = $"{HousingData.SizeName(plot.Size)} · {plot.Price:N0} gil · {WhoText(plot).ToLowerInvariant()}";
        var bids = plot.LottoEntries is { } n ? $"{n} bid{(n == 1 ? "" : "s")}" : plot.IsLottery ? "bids unknown" : "first come";
        var line2 = $"{bids} · seen {Ago(plot.LastUpdatedTime)}";
        y += Theme.TextAt(Theme.Body, new Vector2(pos.X, y), Theme.Muted, line1).Y + 2 * S;
        y += Theme.TextAt(Theme.Body, new Vector2(pos.X, y), Theme.Muted, line2).Y + 12 * S;

        ImGui.SetCursorScreenPos(new Vector2(pos.X, y));
        if (Theme.Pill("go-map", $"Go to plot {plot.PlotNumber + 1}", new Vector2(width, 40 * S))) plugin.SendGo(plot);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(plugin.DescribeGo(plot));
    }

    private void DrawWard(PaissaClient paissa, OpenPlot plot, PlotPin[] pins, Vector2 mapPos, float side)
    {
        var d = ImGui.GetWindowDrawList();
        var sub = plot.PlotNumber >= 30;
        var first = sub ? 30 : 0;
        var half = pins.Skip(first).Take(30).ToArray();

        var min = new Vector2(half.Min(x => x.Pixel.X), half.Min(x => x.Pixel.Y));
        var max = new Vector2(half.Max(x => x.Pixel.X), half.Max(x => x.Pixel.Y));
        const float padPx = 70f;
        min -= new Vector2(padPx);
        max += new Vector2(padPx);
        var extent = Math.Max(max.X - min.X, max.Y - min.Y);
        var center = (min + max) / 2f;
        min = center - new Vector2(extent / 2f);
        max = center + new Vector2(extent / 2f);
        var scale = side / extent;
        Vector2 ToScreen(Vector2 px) => mapPos + (px - min) * scale;

        var mapPath = half.FirstOrDefault(x => !string.IsNullOrEmpty(x.MapPath)).MapPath;
        if (!string.IsNullOrEmpty(mapPath))
        {
            var texture = Plugin.Textures.GetFromGame(mapPath).GetWrapOrEmpty();
            d.AddImage(texture.Handle, mapPos, mapPos + new Vector2(side), min / 2048f, max / 2048f);
            // Warm the map towards the palette so it reads as a print, not a screenshot.
            d.AddRectFilled(mapPos, mapPos + new Vector2(side), Theme.U(Theme.Hex(0x2A1A0E, 0.28f)));
        }

        var openHere = paissa.Snapshot
            .Where(p => p.DistrictId == plot.DistrictId && p.WardNumber == plot.WardNumber && (p.PlotNumber >= 30) == sub)
            .ToDictionary(p => p.PlotNumber);

        var mouse = ImGui.GetMousePos();
        var radius = Math.Max(7f, 10f * S);
        OpenPlot? hovered = null;
        var hoveredNumber = -1;
        using (Theme.Label.Push())
        {
            for (var i = 0; i < 30; i++)
            {
                var number = first + i;
                var p = ToScreen(half[i].Pixel);
                if (openHere.TryGetValue(number, out var open))
                {
                    var color = Theme.SizeColor(open.Size);
                    if (open != plot && !Passes(open)) color = color with { W = 0.45f };
                    d.AddCircleFilled(p, radius, Theme.U(color), 24);
                    d.AddCircle(p, radius, Theme.U(Theme.Ink), 24, 2f * S);
                    var label = (number + 1).ToString();
                    var ls = ImGui.CalcTextSize(label);
                    d.AddText(p - ls / 2f, Theme.U(Theme.Ink), label);
                    if (number == plot.PlotNumber)
                        d.AddCircle(p, radius + 5 * S, Theme.U(Theme.ClayText), 32, 2.5f * S);
                }
                else
                {
                    d.AddCircleFilled(p, radius * 0.45f, Theme.U(Theme.Hex(0x1A120B, 0.7f)), 12);
                }
                if (ImGui.IsWindowHovered() && Vector2.Distance(mouse, p) <= radius + 2f)
                {
                    hovered = open;
                    hoveredNumber = number;
                }
            }
        }

        if (hoveredNumber < 0) return;
        if (hovered != null)
        {
            ImGui.SetTooltip($"Plot {hovered.PlotNumber + 1} · {HousingData.SizeName(hovered.Size)}\n{hovered.Price:N0} gil · {WhoText(hovered)}\n" +
                             $"Bids: {hovered.LottoEntries?.ToString() ?? "?"}\nClick to select");
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) selected = hovered.Key;
        }
        else
        {
            ImGui.SetTooltip($"Plot {hoveredNumber + 1} (owned)");
        }
    }

    // ───────────────────────────── text helpers ─────────────────────────────

    private static string WhoText(OpenPlot p) => (p.AllowsIndividual, p.AllowsFc) switch
    {
        (true, true) => "Both",
        (true, false) => "Private",
        (false, true) => "FC",
        _ => "?",
    };

    private static DateTime Local(double unix) => DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000)).LocalDateTime;

    private static string Ago(double unix)
    {
        var span = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000));
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
        return $"{(int)span.TotalDays}d ago";
    }
}
