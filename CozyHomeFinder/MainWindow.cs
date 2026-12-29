using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Textures;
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

    // Ward map view: zoom 1 frames the whole ward; pan is in map-texture pixels from that framing's center.
    private (int District, int Ward, bool Sub)? mapView;
    private float mapZoom = 1f;
    private Vector2 mapPan;
    private bool mapDragging;
    private const float MaxMapZoom = 6f;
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
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(900, 560), MaximumSize = new Vector2(4000, 4000) };
        Size = new Vector2(1200, 760);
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
        var pad = 22f * S;
        var headerH = 96f * S;
        DrawHeader(paissa, winPos, winSize, headerH, pad);

        var bodyPos = winPos + new Vector2(pad, headerH + 18 * S);
        var body = new Vector2(winSize.X - pad * 2, winSize.Y - headerH - 18 * S - pad);
        if (body.X < 100 || body.Y < 100) return;

        ImGui.SetCursorScreenPos(bodyPos);
        if (paissa.WorldId == 0)
        {
            if (Theme.BeginCard("##empty", body))
                CenteredMessage("Log in to see open plots on your character's home world.");
            Theme.EndCard();
            return;
        }

        if (!Config.ShowMap)
        {
            if (Theme.BeginCard("##list", body)) DrawList(paissa);
            Theme.EndCard();
            return;
        }

        var handleW = 16f * S;
        var mapW = Math.Clamp(Config.MapWidth * S, 300 * S, Math.Max(300 * S, body.X * 0.55f));
        var listW = body.X - mapW - handleW;

        if (Config.MapOnLeft)
        {
            if (Theme.BeginCard("##map", new Vector2(mapW, body.Y))) DrawMap(paissa);
            Theme.EndCard();
            ImGui.SameLine(0, 0);
            Handle(handleW, body.Y, +1);
            ImGui.SameLine(0, 0);
            if (Theme.BeginCard("##list", new Vector2(listW, body.Y))) DrawList(paissa);
            Theme.EndCard();
        }
        else
        {
            if (Theme.BeginCard("##list", new Vector2(listW, body.Y))) DrawList(paissa);
            Theme.EndCard();
            ImGui.SameLine(0, 0);
            Handle(handleW, body.Y, -1);
            ImGui.SameLine(0, 0);
            if (Theme.BeginCard("##map", new Vector2(mapW, body.Y))) DrawMap(paissa);
            Theme.EndCard();
        }
    }

    /// <summary>The gap between the cards; drag it to resize the map. direction: +1 when the map is on the left.</summary>
    private void Handle(float width, float height, int direction)
    {
        var pos = ImGui.GetCursorScreenPos();
        ImGui.InvisibleButton("##split", new Vector2(width, height));
        var hot = ImGui.IsItemHovered() || ImGui.IsItemActive();
        if (hot) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        if (ImGui.IsItemActive() && ImGui.GetIO().MouseDelta.X != 0)
            Config.MapWidth = Math.Clamp(Config.MapWidth + direction * ImGui.GetIO().MouseDelta.X / S, 300f, 1200f);
        if (ImGui.IsItemDeactivated()) Config.Save();

        var d = ImGui.GetWindowDrawList();
        var cx = pos.X + width / 2f;
        var cy = pos.Y + height / 2f;
        d.AddLine(new Vector2(cx, cy - 18 * S), new Vector2(cx, cy + 18 * S), Theme.U(hot ? Theme.Accent : Theme.Rule), 3f * S);
    }

    private static void CenteredMessage(string message)
    {
        var region = ImGui.GetContentRegionAvail();
        var size = Theme.Measure(Theme.Heading, message);
        var pos = ImGui.GetCursorScreenPos() + new Vector2(Math.Max(0, (region.X - size.X) / 2f), Math.Max(0, (region.Y - size.Y) / 2f));
        Theme.TextAt(Theme.Heading, pos, Theme.Faint, message);
    }

    // ───────────────────────────── header ─────────────────────────────

    private void DrawHeader(PaissaClient paissa, Vector2 winPos, Vector2 winSize, float headerH, float pad)
    {
        var d = ImGui.GetWindowDrawList();
        var top = winPos;
        var bottom = winPos + new Vector2(winSize.X, headerH);
        if (Effects.Enabled)
        {
            // The backdrop's glows show through a translucent header; a travelling light runs along its lower edge.
            Effects.Backdrop(winPos, winPos + winSize, 14f * S);
            d.AddRectFilled(top, bottom, Theme.U(Theme.HeaderBg, 0.72f), 14f * S, ImDrawFlags.RoundCornersTop);
            Effects.LightLine(new Vector2(top.X + pad, bottom.Y), new Vector2(bottom.X - pad, bottom.Y), 0.9f, 0.05f);
        }
        else
        {
            d.AddRectFilled(top, bottom, Theme.U(Theme.HeaderBg), 14f * S, ImDrawFlags.RoundCornersTop);
            d.AddLine(new Vector2(top.X, bottom.Y), bottom, Theme.U(Theme.Line), S);
        }

        var titlePos = winPos + new Vector2(pad, 20 * S);
        var titleSize = Theme.TextAt(Theme.Title, titlePos, Theme.Text, "CozyHomeFinder");
        var subY = titlePos.Y + titleSize.Y + 4 * S;
        var x = titlePos.X;
        if (paissa.WorldId != 0)
        {
            x += Theme.Tracked(new Vector2(x, subY), $"{paissa.WorldName} · {paissa.Snapshot.Count} open · {shown.Count} shown · ", Theme.Muted);
            var statusColor = paissa.Live ? Theme.Live : Theme.Warn;
            if (Effects.Enabled && paissa.Live)
            {
                // A breathing dot ahead of "Live".
                Effects.Pulse(new Vector2(x + 4 * S, subY + 7 * S), Theme.Live, 3);
                x += 14 * S;
            }
            var w = Theme.Tracked(new Vector2(x, subY), paissa.Live ? "Live" : paissa.Status, statusColor);
            if (paissa.LastError != null && ImGui.IsMouseHoveringRect(new Vector2(x, subY), new Vector2(x + w, subY + 14 * S)))
                Theme.Tooltip(paissa.LastError);
        }
        else
        {
            Theme.Tracked(new Vector2(x, subY), "Not logged in", Theme.Muted);
        }

        // Icons on the right, then the lottery period to their left.
        var iconY = winPos.Y + (headerH - 34 * S) / 2f;
        var ix = winPos.X + winSize.X - pad - 34 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Times.ToIconString(), "close", "Close")) IsOpen = false;
        ix -= 46 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Cog.ToIconString(), "settings", "Settings")) plugin.OpenSettings();
        ix -= 46 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        if (Theme.IconButton(FontAwesomeIcon.Map.ToIconString(), "map", Config.ShowMap ? "Hide the ward map" : "Show the ward map"))
        {
            Config.ShowMap = !Config.ShowMap;
            Config.Save();
        }
        ix -= 46 * S;
        ImGui.SetCursorScreenPos(new Vector2(ix, iconY));
        var canRefresh = paissa.WorldId != 0 && paissa.CanRefresh;
        if (Theme.IconButton(FontAwesomeIcon.SyncAlt.ToIconString(), "refresh",
                canRefresh ? "Fetch the whole list again (live updates keep it current on their own)" : "Fetched recently") && canRefresh)
            paissa.RequestRefresh();

        if (paissa.WorldId == 0) return;
        var status = LotteryStatus.From(paissa.Snapshot);
        var indicatorSize = Config.PhaseStyle switch
        {
            PhaseStyle.Seal => Theme.SealSize(status),
            PhaseStyle.Calendar => Theme.CalendarSize,
            _ => Theme.CycleSize,
        };
        var indicatorPos = new Vector2(ix - 20 * S - indicatorSize.X, winPos.Y + (headerH - indicatorSize.Y) / 2f);
        switch (Config.PhaseStyle)
        {
            case PhaseStyle.Seal: Theme.Seal(indicatorPos, status); break;
            case PhaseStyle.Calendar: Theme.Calendar(indicatorPos, status); break;
            default: Theme.CycleBar(indicatorPos, status); break;
        }

        if (status is { } s && ImGui.IsMouseHoveringRect(indicatorPos, indicatorPos + indicatorSize))
            Theme.Tooltip(s.Phase == LottoPhase.Entry
                ? $"Bids can be placed at a plot's placard until {Local(s.UntilUnix):g}."
                : $"Bidding is closed. Winners claim their plot and everyone else collects their refund until {Local(s.UntilUnix):g}.");
    }

    // ───────────────────────────── list ─────────────────────────────

    private void DrawList(PaissaClient paissa)
    {
        var characterId = Plugin.PlayerState.ContentId;
        if (characterId != 0)
        {
            var looking = Config.RemindersEnabled(characterId);
            if (Effects.Toggle("Looking to buy##reminders", ref looking))
            {
                Config.LotteryRemindersByCharacter[characterId] = looking;
                Config.Save();
            }
            if (ImGui.IsItemHovered())
                Theme.Tooltip("Remind me to bid and check results for a claim or refund on this character only.");
            if (looking && !claimingNow && Config.SkipsPeriod(characterId, plugin.Bids.PeriodEnd()))
            {
                ImGui.SameLine(0, 14 * S);
                ImGui.AlignTextToFramePadding();
                ImGui.TextColored(Theme.Muted, "Skipping this period");
                ImGui.SameLine(0, 8 * S);
                if (Theme.Tab("Undo", true, "undo-skip"))
                {
                    Config.SkippedPeriods.Remove(characterId);
                    Config.Save();
                }
                if (ImGui.IsItemHovered()) Theme.Tooltip("Remind me to bid this period after all.");
            }
        }
        DrawYourBids(paissa);
        DrawFilters();
        ImGui.Dummy(new Vector2(1, 6 * S));

        var pos = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var goW = 124f * S;
        var colW = width - goW;
        var totalWeight = Columns.Sum(c => c.Weight);
        var xs = new float[Columns.Length];
        var cx = 6 * S;
        for (var i = 0; i < Columns.Length; i++) { xs[i] = cx; cx += colW * Columns[i].Weight / totalWeight; }

        for (var i = 0; i < Columns.Length; i++)
        {
            var (col, name, _) = Columns[i];
            var label = sortColumn == col ? $"{name} {(sortAscending ? "↑" : "↓")}" : name;
            var lw = Theme.MeasureTracked(label);
            var at = new Vector2(pos.X + xs[i], pos.Y);
            ImGui.SetCursorScreenPos(at);
            if (ImGui.InvisibleButton($"sort{name}", new Vector2(Math.Max(lw, 10 * S), 18 * S)))
            {
                if (sortColumn == col) sortAscending = !sortAscending;
                else { sortColumn = col; sortAscending = true; }
            }
            var hovered = ImGui.IsItemHovered();
            if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            Theme.Tracked(at, label, sortColumn == col ? Theme.Numeral : hovered ? Theme.Muted : Theme.Faint);
        }
        var ruleY = pos.Y + 26 * S;
        Theme.InkRule(new Vector2(pos.X, ruleY), width, Theme.Rule, listInkedAt);

        ImGui.SetCursorScreenPos(new Vector2(pos.X, ruleY + 6 * S));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        if (ImGui.BeginChild("##rows", new Vector2(width, Math.Max(40 * S, ImGui.GetContentRegionAvail().Y)), false))
        {
            if (shown.Count == 0)
                CenteredMessage(paissa.Snapshot.Count == 0 ? "No open plots loaded yet."
                    : claimingNow && Config.OnlyBiddableNow ? "Claiming period: no plots take bids until the next entry period."
                    : "No plots match these filters.");
            else
            {
                var rowsWidth = ImGui.GetContentRegionAvail().X;
                for (var i = 0; i < shown.Count; i++) DrawRow(shown[i], i, rowsWidth, goW, xs);
                ImGui.Dummy(new Vector2(1, 8 * S));
            }
        }
        ImGui.EndChild();
        ImGui.PopStyleVar(2);
    }

    private void DrawRow(OpenPlot plot, int index, float width, float goW, float[] xs)
    {
        var rowH = 50f * S;
        var pos = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        var isSelected = selected == plot.Key;
        var hovered = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(pos, pos + new Vector2(width - goW, rowH));
        if (isSelected)
        {
            // The picked row wears the theme's accent: a wash with a fine accent edge.
            var a = pos + new Vector2(0, 3 * S);
            var b = pos + new Vector2(width, rowH - 3 * S);
            d.AddRectFilled(a, b, Theme.U(Theme.Accent, hovered ? 0.34f : 0.28f), 10f * S);
            d.AddRect(a, b, Theme.U(Theme.Accent, 0.7f), 10f * S, ImDrawFlags.None, 1.2f * S);
        }
        else if (hovered)
            d.AddRectFilled(pos + new Vector2(0, 3 * S), pos + new Vector2(width, rowH - 3 * S), Theme.U(Theme.RowHover), 10f * S);

        float Center(IFontHandle f, string t) => pos.Y + (rowH - Theme.Measure(f, t).Y) / 2f;
        var district = HousingData.Get(plot.DistrictId)?.Name ?? plot.DistrictId.ToString();
        var ward = (plot.WardNumber + 1).ToString();
        var plotNo = (plot.PlotNumber + 1).ToString();
        // Clip each cell to its column so long text never runs into the next one.
        void Cell(int i, IFontHandle f, Vector4 color, string text)
        {
            var left = pos.X + xs[i];
            var right = i + 1 < xs.Length ? pos.X + xs[i + 1] - 8 * S : pos.X + width - goW;
            d.PushClipRect(new Vector2(left, pos.Y), new Vector2(right, pos.Y + rowH), true);
            Theme.TextAt(f, new Vector2(left, Center(f, text)), color, text);
            d.PopClipRect();
        }
        // On the accent wash the teal numerals and muted text would go murky, so the whole row reads in the text color.
        var numeral = isSelected ? Theme.Text : Theme.Numeral;
        Cell(0, Theme.Body, Theme.Text, district);
        Cell(1, Theme.Numerals, numeral, ward);
        Cell(2, Theme.Numerals, numeral, plotNo);
        Cell(3, Theme.Body, isSelected ? Vector4.Lerp(Theme.SizeColor(plot.Size), Theme.Text, 0.55f) : Theme.SizeColor(plot.Size), HousingData.SizeName(plot.Size));
        Cell(4, Theme.Body, Theme.Text, plot.Price.ToString("N0"));
        Cell(5, Theme.Body, isSelected ? Theme.Text : Theme.Muted, WhoText(plot));
        Cell(6, Theme.Body, Theme.Text, plot.LottoEntries?.ToString() ?? (plot.IsLottery ? "?" : "-"));

        Theme.InkDashes(new Vector2(pos.X, pos.Y + rowH - 0.5f * S), width, Theme.Dash, listInkedAt, Math.Min(index, 20) * 0.035f);

        ImGui.SetCursorScreenPos(pos);
        if (ImGui.InvisibleButton($"row{plot.Key}", new Vector2(width - goW, rowH))) selected = plot.Key;
        if (ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            Theme.Tooltip(RowTooltip(plot));
        }

        // Bookmark: mark or unmark this plot as the logged-in character's bid for this period.
        var mine = plugin.Bids.IsMine(plot);
        ImGui.SetCursorScreenPos(pos + new Vector2(width - goW + 4 * S, (rowH - 34 * S) / 2f));
        if (Theme.IconButton(FontAwesomeIcon.Bookmark.ToIconString(), $"bid{plot.Key}",
                mine ? "Your bid this period. Click to unmark." : "Mark as your bid this period", mine))
        {
            if (mine && plugin.Bids.Mine is { } b) plugin.Bids.Unmark(b);
            else plugin.Bids.Mark(plot, automatic: false);
        }

        var pill = new Vector2(68, 34) * S;
        ImGui.SetCursorScreenPos(pos + new Vector2(width - pill.X - 6 * S, (rowH - pill.Y) / 2f));
        if (Theme.Pill($"go{plot.Key}", "Go", pill))
        {
            selected = plot.Key;
            plugin.SendGo(plot);
        }
        if (ImGui.IsItemHovered()) Theme.Tooltip(plugin.DescribeGo(plot));
        if (ImGui.BeginPopupContextItem($"##goctx{plot.Key}"))
        {
            if (ImGui.Selectable("Copy the Lifestream command")) ImGui.SetClipboardText(plugin.LifestreamLine(plot));
            ImGui.EndPopup();
        }

        ImGui.SetCursorScreenPos(pos + new Vector2(0, rowH));
    }

    /// <summary>
    /// This period's bids across your characters, pinned above the filters so they stay in view whatever the list shows,
    /// with the bid count (live while PaissaDB lists the plot, last known after) and Go to check the result at the placard.
    /// </summary>
    private void DrawYourBids(PaissaClient paissa)
    {
        var bids = plugin.Bids.Current;
        if (bids.Count == 0) return;
        var width = ImGui.GetContentRegionAvail().X;
        Theme.Tracked(ImGui.GetCursorScreenPos(), claimingNow ? "Your bids · check results at the placard" : "Your bids", Theme.Muted, 1.6f);
        ImGui.Dummy(new Vector2(1, 20 * S));

        var d = ImGui.GetWindowDrawList();
        foreach (var bid in bids)
        {
            var pos = ImGui.GetCursorScreenPos();
            var rowH = 44f * S;
            var plot = paissa.Snapshot.FirstOrDefault(p => p.Key == bid.Key && bid.WorldId == paissa.WorldId) ?? bid.AsPlot();
            var isSelected = selected == bid.Key;
            var hovered = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(pos, pos + new Vector2(width - (claimingNow ? 206 : 160) * S, rowH));
            var bg = hovered ? Theme.RowHover : Theme.FrameBg;
            d.AddRectFilled(pos, pos + new Vector2(width, rowH), Theme.U(bg, 0.85f), 10 * S);
            if (isSelected) d.AddRectFilled(pos, pos + new Vector2(width, rowH), Theme.U(Theme.Accent, 0.28f), 10 * S);
            d.AddRect(pos, pos + new Vector2(width, rowH), Theme.U(Theme.Accent, 0.55f), 10 * S, ImDrawFlags.None, S);

            var district = HousingData.Get(bid.DistrictId)?.Name.Replace("The ", "") ?? "?";
            var title = $"{district} · ward {bid.Ward + 1} · plot {bid.Plot + 1}";
            var size = bid.Size >= 0 ? HousingData.SizeName(bid.Size) : "";
            var bidsText = bid.Entries is { } n ? $"{n} bid{(n == 1 ? "" : "s")}" : "bids unknown";
            var number = bid.LotteryNumber is { } ln ? $"your number {ln}" : "";
            var sub = string.Join(" · ", new[] { size, bidsText, number, bid.CharacterName, bid.WorldId != paissa.WorldId ? bid.WorldName : "" }.Where(x => x.Length > 0));
            var titleH = Theme.Measure(Theme.Body, title).Y;
            var subH = Theme.Measure(Theme.Label, sub).Y;
            var ty = pos.Y + (rowH - titleH - subH - 2 * S) / 2f;
            using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
                d.AddText(new Vector2(pos.X + 12 * S, pos.Y + (rowH - ImGui.GetTextLineHeight()) / 2f), Theme.U(Theme.Accent), FontAwesomeIcon.Bookmark.ToIconString());
            Theme.TextAt(Theme.Body, new Vector2(pos.X + 36 * S, ty), Theme.Text, title);
            Theme.TextAt(Theme.Label, new Vector2(pos.X + 36 * S, ty + titleH + 2 * S), isSelected ? Vector4.Lerp(Theme.Muted, Theme.Text, 0.6f) : Theme.Muted, sub);

            ImGui.SetCursorScreenPos(pos);
            if (ImGui.InvisibleButton($"bidrow{bid.CharacterId}{bid.Key}", new Vector2(width - (claimingNow ? 206 : 160) * S, rowH))) selected = bid.Key;
            if (ImGui.IsItemHovered())
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                Theme.Tooltip((bid.Confirmed ? "Read from the game's lottery status (/timers)"
                                  : bid.Automatic ? "Detected from the lottery deposit at the placard" : "Marked by hand")
                                 + $" on {bid.BidAtUtc.ToLocalTime():g}");
            }

            ImGui.SetCursorScreenPos(pos + new Vector2(width - 150 * S, (rowH - 34 * S) / 2f));
            if (Theme.IconButton(FontAwesomeIcon.Times.ToIconString(), $"unbid{bid.CharacterId}{bid.Key}", "Unmark this bid")) { plugin.Bids.Unmark(bid); break; }
            if (claimingNow)
            {
                ImGui.SetCursorScreenPos(pos + new Vector2(width - 196 * S, (rowH - 34 * S) / 2f));
                if (Theme.IconButton(FontAwesomeIcon.Check.ToIconString(), $"checked{bid.CharacterId}{bid.Key}",
                        bid.Checked ? "Result checked (click to undo)" : "Mark the result as checked, which stops the reminder", bid.Checked))
                {
                    bid.Checked = !bid.Checked;
                    plugin.Config.Save();
                }
            }
            var pill = new Vector2(100, 32) * S;
            ImGui.SetCursorScreenPos(pos + new Vector2(width - pill.X - 6 * S, (rowH - pill.Y) / 2f));
            if (Theme.Pill($"gobid{bid.CharacterId}{bid.Key}", "Teleport", pill))
            {
                selected = bid.Key;
                plugin.SendGo(plot);
            }
            if (ImGui.IsItemHovered()) Theme.Tooltip(plugin.DescribeGo(plot));
            ImGui.SetCursorScreenPos(pos + new Vector2(0, rowH + 6 * S));
        }
        ImGui.Dummy(new Vector2(width, 8 * S));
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
        var gap = 12f * S;
        var first = true;

        bool Tab(string text, bool on, string id)
        {
            Theme.Flow(Theme.TabWidth(text), gap, first);
            first = false;
            return Theme.Tab(text, on, id);
        }

        void Divider()
        {
            Theme.Flow(1, gap, first);
            var p = ImGui.GetCursorScreenPos();
            var h = Theme.Measure(Theme.TabFont, "A").Y;
            ImGui.GetWindowDrawList().AddLine(p + new Vector2(0, 3 * S), p + new Vector2(0, h), Theme.U(Theme.Rule), S);
            ImGui.Dummy(new Vector2(1, h));
        }

        var allOn = Config.HiddenDistricts.Count == 0;
        if (Tab("All", allOn, "tab-all")) { Config.HiddenDistricts.Clear(); changed = true; }
        foreach (var d in HousingData.Districts)
        {
            var on = !allOn && !Config.HiddenDistricts.Contains(d.TerritoryId);
            if (Tab(d.Name.Replace("The ", ""), on, $"tab{d.TerritoryId}"))
            {
                // From "all", picking a district shows just that one.
                if (allOn) Config.HiddenDistricts = HousingData.Districts.Where(x => x.TerritoryId != d.TerritoryId).Select(x => x.TerritoryId).ToHashSet();
                else if (on) Config.HiddenDistricts.Add(d.TerritoryId);
                else Config.HiddenDistricts.Remove(d.TerritoryId);
                if (Config.HiddenDistricts.Count >= HousingData.Districts.Length) Config.HiddenDistricts.Clear();
                changed = true;
            }
        }

        Divider();
        if (Tab("S", Config.ShowSmall, "sz-s")) { Config.ShowSmall = !Config.ShowSmall; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Small plots");
        if (Tab("M", Config.ShowMedium, "sz-m")) { Config.ShowMedium = !Config.ShowMedium; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Medium plots");
        if (Tab("L", Config.ShowLarge, "sz-l")) { Config.ShowLarge = !Config.ShowLarge; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Large plots");

        Divider();
        if (Tab("Private", Config.ShowPrivate, "who-p")) { Config.ShowPrivate = !Config.ShowPrivate; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Plots individuals can bid on");
        if (Tab("FC", Config.ShowFc, "who-fc")) { Config.ShowFc = !Config.ShowFc; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Plots free companies can bid on");

        Divider();
        if (Tab("Biddable now", Config.OnlyBiddableNow, "bid-now")) { Config.OnlyBiddableNow = !Config.OnlyBiddableNow; changed = true; }
        if (ImGui.IsItemHovered()) Theme.Tooltip("Hide plots in the results period or closed until the next entry period");

        if (changed) Config.Save();
    }

    private int FilterHash() => HashCode.Combine(
        string.Join(",", Config.HiddenDistricts.Order()),
        HashCode.Combine(Config.ShowSmall, Config.ShowMedium, Config.ShowLarge),
        HashCode.Combine(Config.ShowPrivate, Config.ShowFc, Config.OnlyBiddableNow),
        sortColumn, sortAscending, claimingNow);

    /// <summary>True while the world is in its results (claiming) period, when no plot takes bids.</summary>
    private bool claimingNow;

    private void RefreshShown(PaissaClient paissa)
    {
        claimingNow = LotteryStatus.From(paissa.Snapshot) is { Phase: LottoPhase.Results };
        var hash = FilterHash();
        var hasPlots = paissa.Snapshot.Count > 0;
        // Re-ink the rules when the view changes or the first list arrives, not on every live update.
        if (hash != seenFilterHash || (hasPlots && !hadPlots)) listInkedAt = Theme.Now;
        hadPlots = hasPlots;
        if (paissa.Version == seenVersion && hash == seenFilterHash) return;
        seenVersion = paissa.Version;
        plugin.Bids.Refresh(paissa.Snapshot, paissa.WorldId);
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

    private void DrawMap(PaissaClient paissa)
    {
        var plot = selected is { } key
            ? paissa.Snapshot.FirstOrDefault(p => p.Key == key) ?? plugin.Bids.Current.FirstOrDefault(b => b.Key == key)?.AsPlot()
            : null;
        if (plot == null)
        {
            CenteredMessage(selected == null ? "Pick a plot to see its ward." : "That plot is no longer open.");
            return;
        }

        // The map fills the whole card, edge to edge. The plot's details are already in the list beside it.
        var d = ImGui.GetWindowDrawList();
        var cardMin = ImGui.GetWindowPos() + new Vector2(1, 1);
        var cardMax = ImGui.GetWindowPos() + ImGui.GetWindowSize() - new Vector2(1, 1);
        var rounding = 13f * S;
        var pins = HousingData.GetPins(plot.DistrictId);

        d.PushClipRect(cardMin, cardMax, false);
        d.AddRectFilled(cardMin, cardMax, Theme.U(Theme.MapBg), rounding);
        if (pins.Length >= 60) DrawWard(paissa, plot, pins, cardMin, cardMax - cardMin, rounding);
        else Theme.TextAt(Theme.Body, cardMin + new Vector2(16, 16) * S, Theme.Warn, "No map data for this district.");
        d.PopClipRect();
    }

    /// <summary>
    /// Draws the ward's map texture into a rectangle of any shape, framed around the whole ward (its 30 plots and its
    /// market boards), and pins the open plots and market boards on it.
    /// </summary>
    private void DrawWard(PaissaClient paissa, OpenPlot plot, PlotPin[] pins, Vector2 mapPos, Vector2 size, float rounding)
    {
        var d = ImGui.GetWindowDrawList();
        var sub = plot.PlotNumber >= 30;
        var first = sub ? 30 : 0;
        var half = pins.Skip(first).Take(30).ToArray();

        var boards = HousingData.GetMarketBoards(half.FirstOrDefault(x => x.MapId != 0).MapId);

        var points = half.Select(x => x.Pixel).Concat(boards).ToArray();
        var min = new Vector2(points.Min(x => x.X), points.Min(x => x.Y));
        var max = new Vector2(points.Max(x => x.X), points.Max(x => x.Y));
        // Pins mark the middle of each lot, and the houses spread well past them, so leave a generous margin.
        const float padPx = 130f;
        min -= new Vector2(padPx);
        max += new Vector2(padPx);
        // Widen whichever side is short so the crop matches the card's shape and the map isn't stretched.
        var aspect = size.X / Math.Max(1f, size.Y);
        var span = max - min;
        if (span.X / span.Y < aspect) span.X = span.Y * aspect; else span.Y = span.X / aspect;
        // Never ask for more than the texture holds.
        if (span.X > 2048f) span *= 2048f / span.X;
        if (span.Y > 2048f) span *= 2048f / span.Y;
        var fitCenter = (min + max) / 2f;

        // A different ward starts back at the whole-ward framing.
        var viewKey = (plot.DistrictId, plot.WardNumber, sub);
        if (mapView != viewKey) { mapView = viewKey; mapZoom = 1f; mapPan = Vector2.Zero; mapDragging = false; }

        var mouse = ImGui.GetMousePos();
        var io = ImGui.GetIO();
        // An invisible button over the map owns the mouse, so dragging here pans the map instead of moving the window.
        ImGui.SetCursorScreenPos(mapPos);
        ImGui.InvisibleButton("##wardmap", Vector2.Max(size, Vector2.One));
        var overMap = ImGui.IsItemHovered();
        var mapHeld = ImGui.IsItemActive();

        // Wheel zooms around the cursor, so the spot under it stays put.
        if (overMap && io.MouseWheel != 0f)
        {
            var oldSpan = span / mapZoom;
            var oldMin = fitCenter + mapPan - oldSpan / 2f;
            var under = oldMin + (mouse - mapPos) / (size.X / oldSpan.X);
            mapZoom = Math.Clamp(mapZoom * MathF.Pow(1.2f, io.MouseWheel), 1f, MaxMapZoom);
            var newSpan = span / mapZoom;
            var newMin = under - (mouse - mapPos) / (size.X / newSpan.X);
            mapPan = newMin + newSpan / 2f - fitCenter;
        }

        // Left-drag pans. Double-click puts the view back.
        mapDragging = mapHeld;
        if (mapDragging && io.MouseDelta != Vector2.Zero)
            mapPan -= io.MouseDelta / (size.X / (span.X / mapZoom));
        if (overMap && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left)) { mapZoom = 1f; mapPan = Vector2.Zero; }

        span /= mapZoom;
        var center = Vector2.Clamp(fitCenter + mapPan, span / 2f, new Vector2(2048f) - span / 2f);
        mapPan = center - fitCenter;
        min = center - span / 2f;
        max = center + span / 2f;
        var scale = size.X / span.X;
        Vector2 ToScreen(Vector2 px) => mapPos + (px - min) * scale;

        var mapPath = half.FirstOrDefault(x => !string.IsNullOrEmpty(x.MapPath)).MapPath;
        if (!string.IsNullOrEmpty(mapPath))
        {
            var texture = Plugin.Textures.GetFromGame(mapPath).GetWrapOrEmpty();
            d.AddImageRounded(texture.Handle, mapPos, mapPos + size, min / 2048f, max / 2048f, Theme.U(new Vector4(1, 1, 1, 1)), rounding);
            // Warm the map toward the palette so it sits in the theme rather than looking like a screenshot.
            d.AddRectFilled(mapPos, mapPos + size, Theme.U(Theme.MapTint), rounding);
        }

        var openHere = paissa.Snapshot
            .Where(p => p.DistrictId == plot.DistrictId && p.WardNumber == plot.WardNumber && (p.PlotNumber >= 30) == sub)
            .ToDictionary(p => p.PlotNumber);

        var radius = Math.Max(8f, 12f * S);

        // Market boards, under the plot pins.
        var boardIcon = Plugin.Textures.GetFromGameIcon(new GameIconLookup(HousingData.MarketBoardIcon)).GetWrapOrEmpty();
        // The icon is square, so it sits inside the bubble with its corners clear of the edge.
        var boardR = radius * 1.3f;
        var boardHalf = new Vector2(boardR * 0.68f);
        var boardHovered = false;
        foreach (var board in boards)
        {
            var p = ToScreen(board);
            d.AddCircleFilled(p, boardR, Theme.U(Theme.Base, 0.75f), 24);
            d.AddImage(boardIcon.Handle, p - boardHalf, p + boardHalf);
            if (overMap && Vector2.Distance(mouse, p) <= boardR) boardHovered = true;
        }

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
                    var isPicked = number == plot.PlotNumber;
                    var color = isPicked ? Theme.Accent : Theme.SizeColor(open.Size);
                    if (!isPicked && !Passes(open)) color = color with { W = 0.45f };
                    if (isPicked)
                    {
                        // The picked plot wears the theme's accent, with a soft halo so it's found at a glance.
                        d.AddCircleFilled(p, radius + 9 * S, Theme.U(Theme.Accent, 0.22f), 32);
                        d.AddCircle(p, radius + 5 * S, Theme.U(Theme.Accent), 32, 2.5f * S);
                    }
                    d.AddCircleFilled(p, radius, Theme.U(color), 24);
                    d.AddCircle(p, radius, Theme.U(Theme.Ink), 24, 2f * S);
                    var label = (number + 1).ToString();
                    var ls = ImGui.CalcTextSize(label);
                    d.AddText(p - ls / 2f, Theme.U(Theme.Ink), label);
                }
                else
                {
                    d.AddCircleFilled(p, radius * 0.45f, Theme.U(Theme.PinHole), 12);
                }
                if (overMap && Vector2.Distance(mouse, p) <= radius + 2f)
                {
                    hovered = open;
                    hoveredNumber = number;
                }
            }
        }

        // Once zoomed or moved, a small reset button sits in the corner.
        var moved = mapZoom > 1.001f || mapPan.LengthSquared() > 1f;
        var resetHovered = false;
        if (moved)
        {
            var label = mapZoom > 1.001f ? $"{mapZoom:0.#}×  ·  Reset" : "Reset";
            var ts = Theme.Measure(Theme.Label, label);
            var pad = new Vector2(10, 5) * S;
            var bMax = new Vector2(mapPos.X + size.X - 12 * S, mapPos.Y + 12 * S + ts.Y + pad.Y * 2);
            var bMin = new Vector2(bMax.X - ts.X - pad.X * 2, mapPos.Y + 12 * S);
            resetHovered = overMap && mouse.X >= bMin.X && mouse.Y >= bMin.Y && mouse.X <= bMax.X && mouse.Y <= bMax.Y;
            d.AddRectFilled(bMin, bMax, Theme.U(Theme.Base, resetHovered ? 0.95f : 0.8f), (bMax.Y - bMin.Y) / 2f);
            Theme.TextAt(Theme.Label, bMin + pad, resetHovered ? Theme.Text : Theme.Muted, label);
            if (resetHovered)
            {
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) { mapZoom = 1f; mapPan = Vector2.Zero; mapDragging = false; }
                return;
            }
        }

        if (mapDragging && ImGui.GetMouseDragDelta(ImGuiMouseButton.Left).LengthSquared() > 16f)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeAll);
            return;
        }

        if (hoveredNumber < 0)
        {
            if (boardHovered) Theme.Tooltip("Market board");
            return;
        }
        if (hovered != null)
        {
            Theme.Tooltip($"Plot {hovered.PlotNumber + 1} · {HousingData.SizeName(hovered.Size)}\n{hovered.Price:N0} gil · {WhoText(hovered)}\n" +
                             $"Bids: {hovered.LottoEntries?.ToString() ?? "?"}\nClick to select");
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) selected = hovered.Key;
        }
        else
        {
            Theme.Tooltip($"Plot {hoveredNumber + 1} (owned)");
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
