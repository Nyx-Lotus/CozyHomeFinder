using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace CozyHomeFinder;

/// <summary>
/// The window: a strip with its two pages and the world's status, then the page. Plots has the lottery period, your bids, and the
/// ward map beside the list. Settings is in SettingsPage.cs. The look is shared with CozyMarket and CozyCrafter (see <see cref="Look"/>).
/// </summary>
public sealed partial class MainWindow : Window, IDisposable
{
    private readonly Plugin plugin;
    private Configuration Config => plugin.Config;
    private bool showSettings;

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

    // The list's columns, in order. Sorting remembers one of these.
    private const int ByDistrict = 0, ByWard = 1, ByPlot = 2, BySize = 3, ByPrice = 4, ByWho = 5, ByBids = 6;
    private readonly Tables.Sorting sort = new() { Column = ByBids };

    private const float RowHeight = 36, HandleWidth = 14, NarrowestList = 515, NarrowestMap = 160;
    private static float S => ImGuiHelpers.GlobalScale;
    private static Palette P => Chassis.P;
    private static uint U(Vector4 color) => Look.U(color);
    private static uint U(Vector4 color, float alpha) => Look.U(color, alpha);
    private static string Icon(FontAwesomeIcon icon) => icon.ToIconString();

    public MainWindow(Plugin plugin) : base("CozyHomeFinder###CozyHomeFinderMain", ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(720, 420), MaximumSize = new Vector2(4000, 4000) };
        Size = new Vector2(860, 600);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public void Dispose() { }

    public void ShowPlots() { showSettings = false; IsOpen = true; }
    public void ShowSettings() { showSettings = true; IsOpen = true; }
    public void ToggleSettings() { if (IsOpen && showSettings) IsOpen = false; else ShowSettings(); }

    private IDisposable? look;
    public override void PreDraw()
    {
        look = Look.Use(Config);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero); // the strip reaches the window's edges
    }
    public override void PostDraw()
    {
        ImGui.PopStyleVar();
        look?.Dispose();
        look = null;
    }

    public override void Draw()
    {
        var paissa = plugin.Paissa;
        RefreshShown(paissa);
        // Below Dalamud's title bar, so its name and buttons stay visible.
        var origin = ImGui.GetWindowPos();
        Backdrop.Draw(ImGui.GetWindowDrawList(), origin + new Vector2(0, ImGui.GetCursorStartPos().Y), origin + ImGui.GetWindowSize());
        DrawStrip(paissa);

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 9) * S);
        ImGui.BeginChild(showSettings ? "SettingsPage" : "PlotsPage", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding | (showSettings ? ImGuiWindowFlags.None : ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse));
        ImGui.PopStyleVar();
        // Tooltips and menus take their padding from here. The window's own is 0.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 9) * S);
        if (showSettings) DrawSettingsPage();
        else if (paissa.WorldId == 0) Look.Centered(ImGui.GetCursorScreenPos(), ImGui.GetCursorScreenPos() + ImGui.GetContentRegionAvail(), "Log in to see open plots on your character's home world.");
        else DrawPlotsPage(paissa);
        ImGui.PopStyleVar();
        ImGui.EndChild();
    }

    // ───────────────────────────── the strip ─────────────────────────────

    /// <summary>The two pages, and at the right the world, whether its list is live, and the buttons for the list and the map.</summary>
    private void DrawStrip(PaissaClient paissa)
    {
        var d = ImGui.GetWindowDrawList(); var min = ImGui.GetCursorScreenPos(); var max = min + new Vector2(ImGui.GetContentRegionAvail().X, 40 * S); var middle = min.Y + 20 * S;
        const string plots = "Plots##TabPlots", settings = "Settings##TabSettings"; var gap = 4 * S;
        // The strip is dark except at the open tab, and one line runs along its bottom edge and around that tab.
        var open = min.X + 10 * S + (showSettings ? Chassis.TabWidth(plots) + gap : 0);
        Backdrop.Bar(d, min, max, Backdrop.TabShape.Of(open, open + Chassis.TabWidth(showSettings ? settings : plots), middle - 15 * S, MathF.Round(max.Y) - 1));
        ImGui.SetCursorScreenPos(new(min.X + 10 * S, middle - 15 * S));
        if (Chassis.Tab(plots, Icon(FontAwesomeIcon.Home), !showSettings)) showSettings = false;
        ImGui.SameLine(0, gap);
        if (Chassis.Tab(settings, Icon(FontAwesomeIcon.Cog), showSettings)) showSettings = true;
        var tabs = ImGui.GetItemRectMax().X;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 9) * S);
        var x = max.X - 10 * S;
        void Place() { x -= 26 * S; ImGui.SetCursorScreenPos(new(x, middle - 13 * S)); }
        if (!showSettings)
        {
            Place();
            if (Look.IconButton("##map", Icon(FontAwesomeIcon.Map), Config.ShowMap ? "Hide the ward map" : "Show the ward map", Config.ShowMap)) { Config.ShowMap = !Config.ShowMap; Config.Save(); }
            x -= gap;
        }
        if (paissa.WorldId != 0)
        {
            Place();
            if (Look.IconButton("##refresh", Icon(FontAwesomeIcon.SyncAlt), paissa.CanRefresh ? "Fetch the whole list again (live updates keep it current on their own)" : "Fetched recently") && paissa.CanRefresh)
                paissa.RequestRefresh();
            x -= 6 * S;
        }
        var text = paissa.WorldId == 0 ? "Not logged in" : $"{paissa.WorldName}, {(paissa.Live ? $"{paissa.Snapshot.Count} open" : paissa.Status)}";
        var wide = Chassis.Measure(Chassis.Small, text).X; var dot = paissa.WorldId == 0 ? 0 : 15 * S;
        if (x - wide - dot > tabs + 8 * S)
        {
            Chassis.DrawText(d, Chassis.Small, x - wide, middle, P.Muted, text);
            if (dot > 0)
            {
                var center = new Vector2(x - wide - 10 * S, middle);
                if (paissa.Live) Chassis.Pulse(d, center, P.Live); else d.AddCircleFilled(center, 3.5f * S, U(P.Warn), 16);
                if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(new(center.X - 6 * S, middle - 10 * S), new(x, middle + 10 * S)))
                    Chassis.Tip(paissa.LastError ?? (paissa.Live ? $"Live from PaissaDB. {shown.Count} of {paissa.Snapshot.Count} open plots match your filters." : paissa.Status));
            }
        }
        ImGui.PopStyleVar();
        ImGui.SetCursorScreenPos(new(min.X, max.Y)); ImGui.Dummy(Vector2.Zero); ImGui.SetCursorScreenPos(new(min.X, max.Y));
    }

    // ───────────────────────────── the Plots page ─────────────────────────────

    private void DrawPlotsPage(PaissaClient paissa)
    {
        var at = ImGui.GetCursorScreenPos(); var end = at + ImGui.GetContentRegionAvail(); var gap = 8 * S;
        at.Y = DrawTopRow(paissa, at, end.X) + gap;
        at.Y = DrawYourBids(paissa, at, end);

        var size = end - at;
        if (size.X < 100 * S || size.Y < 60 * S) return;
        if (!Config.ShowMap) { DrawList(paissa, at, size); return; }

        // The list keeps the room its columns and tabs need, and the map gets at most the rest.
        var most = Math.Max(NarrowestMap * S, size.X - (HandleWidth + NarrowestList) * S);
        var map = new Vector2(Math.Clamp(Config.MapWidth * S, NarrowestMap * S, most), size.Y);
        var list = size with { X = size.X - map.X - HandleWidth * S };
        if (Config.MapOnLeft)
        {
            DrawMap(paissa, at, map);
            Handle(at + new Vector2(map.X, 0), size.Y, map.X, most, +1);
            DrawList(paissa, at + new Vector2(map.X + HandleWidth * S, 0), list);
        }
        else
        {
            DrawList(paissa, at, list);
            Handle(at + new Vector2(list.X, 0), size.Y, map.X, most, -1);
            DrawMap(paissa, at + new Vector2(list.X + HandleWidth * S, 0), map);
        }
    }

    /// <summary>The gap between the map and the list; drag it to resize the map. direction: +1 when the map is on the left.</summary>
    private void Handle(Vector2 pos, float height, float width, float most, int direction)
    {
        ImGui.SetCursorScreenPos(pos);
        ImGui.InvisibleButton("##split", new Vector2(HandleWidth * S, height));
        var hot = ImGui.IsItemHovered() || ImGui.IsItemActive();
        if (hot) ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
        // From the width it has now, which can be less than the saved one in a small window.
        if (ImGui.IsItemActive() && ImGui.GetIO().MouseDelta.X != 0)
            Config.MapWidth = Math.Clamp(width + direction * ImGui.GetIO().MouseDelta.X, NarrowestMap * S, most) / S;
        if (ImGui.IsItemDeactivated()) Config.Save();
        var center = pos + new Vector2(HandleWidth * S, height) / 2;
        ImGui.GetWindowDrawList().AddRectFilled(center - new Vector2(1.5f, 18) * S, center + new Vector2(1.5f, 18) * S, U(hot ? P.Accent : Look.Mix(P.Line, P.Muted, 0.3f)), 1.5f * S);
    }

    /// <summary>The lottery period, and the switch for this character's reminders. Returns where it ends.</summary>
    private float DrawTopRow(PaissaClient paissa, Vector2 at, float right)
    {
        var d = ImGui.GetWindowDrawList(); var tall = PeriodIndicator.Height(Config.PhaseStyle); var middle = at.Y + tall / 2;
        PeriodIndicator.Draw(Config.PhaseStyle, LotteryStatus.From(paissa.Snapshot), at);
        var characterId = Plugin.PlayerState.ContentId;
        if (characterId == 0) return at.Y + tall;

        const string label = "Looking to buy";
        var looking = Config.RemindersEnabled(characterId);
        var x = right - 34 * S;
        ImGui.SetCursorScreenPos(new(x, middle - ImGui.GetFrameHeight() / 2));
        if (Chassis.Toggle("##reminders", ref looking)) { Config.LotteryRemindersByCharacter[characterId] = looking; Config.Save(); }
        x -= 9 * S + Chassis.Measure(Chassis.Body, label).X;
        Chassis.DrawText(d, Chassis.Body, x, middle, P.Text, label);
        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(new(x, middle - 11 * S), new(right, middle + 11 * S)))
            Chassis.Tip("Remind me to bid and check results for a claim or refund on this character only.");

        if (!looking || claimingNow || !Config.SkipsPeriod(characterId, plugin.Bids.PeriodEnd())) return at.Y + tall;
        x -= 14 * S + Chassis.ButtonWidth("Undo");
        ImGui.SetCursorScreenPos(new(x, middle - 11 * S));
        if (Chassis.Button("Undo##skip", height: 22)) { Config.SkippedPeriods.Remove(characterId); Config.Save(); }
        if (ImGui.IsItemHovered()) Chassis.Tip("Remind me to bid this period after all.");
        const string skipping = "Skipping this period";
        x -= 8 * S + Chassis.Measure(Chassis.Small, skipping).X;
        if (x > PeriodEdge(at)) Chassis.DrawText(d, Chassis.Small, x, middle, P.PageMuted, skipping);
        return at.Y + tall;
    }
    // The widest the period gets is about this, so the words beside it are left out before they'd run into it.
    private static float PeriodEdge(Vector2 at) => at.X + 390 * S;

    // ───────────────────────────── your bids ─────────────────────────────

    /// <summary>
    /// This period's bids across your characters, pinned above the list so they stay in view whatever it shows, with the bid count
    /// (live while PaissaDB lists the plot, last known after) and Teleport to check the result at the placard. Returns where they end.
    /// </summary>
    private float DrawYourBids(PaissaClient paissa, Vector2 at, Vector2 end)
    {
        var bids = plugin.Bids.Current;
        if (bids.Count == 0) return at.Y;
        const float row = 40, gap = 6;
        // Many characters' bids scroll, so the list keeps most of the page.
        var needed = (bids.Count * (row + gap) - gap) * S; var room = Math.Max(row * S, (end.Y - at.Y) * 0.4f); var scrolls = needed > room;
        ImGui.SetCursorScreenPos(at);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(7 * S, gap * S));
        ImGui.BeginChild("##yourbids", new Vector2(end.X - at.X, Math.Min(needed, room)), false, scrolls ? ImGuiWindowFlags.None : ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        var width = ImGui.GetContentRegionAvail().X;
        foreach (var bid in bids)
        {
            ImGui.PushID($"{bid.CharacterId}{bid.Key}");
            DrawBid(paissa, bid, new Vector2(width, row * S));
            ImGui.PopID();
        }
        ImGui.EndChild();
        ImGui.PopStyleVar();
        return at.Y + Math.Min(needed, room) + 8 * S;
    }

    private void DrawBid(PaissaClient paissa, BidRecord bid, Vector2 size)
    {
        var d = ImGui.GetWindowDrawList(); var min = ImGui.GetCursorScreenPos(); var max = min + size; var middle = (min.Y + max.Y) / 2;
        var plot = paissa.Snapshot.FirstOrDefault(p => p.Key == bid.Key && bid.WorldId == paissa.WorldId) ?? bid.AsPlot();
        var clicked = ImGui.InvisibleButton("##bid", size); ImGui.SetItemAllowOverlap();
        var hovered = ImGui.IsItemHovered();
        if (clicked) selected = bid.Key;

        var fill = Look.Mix(P.Surface, P.Accent, selected == bid.Key ? 0.28f : hovered ? 0.18f : 0.10f);
        d.AddRectFilled(min, max, U(fill), Chassis.Corner * S);
        if (!P.Flat) d.AddRect(min, max, U(P.Accent, 0.45f), Chassis.Corner * S);

        // The buttons, from the right.
        var x = max.X - 8 * S; var controls = false;
        const string teleport = "Teleport";
        x -= Chassis.ButtonWidth(teleport);
        ImGui.SetCursorScreenPos(new(x, middle - Chassis.ButtonHeight * S / 2));
        if (Chassis.Button(teleport, primary: claimingNow && !bid.Checked)) { selected = bid.Key; plugin.SendGo(plot); }
        if (ImGui.IsItemHovered()) { controls = true; Chassis.Tip(plugin.DescribeGo(plot)); }
        x -= 30 * S;
        ImGui.SetCursorScreenPos(new(x, middle - 13 * S));
        var unmark = Look.IconButton("##unmark", Icon(FontAwesomeIcon.Times), "Unmark this bid"); controls |= ImGui.IsItemHovered();
        if (claimingNow)
        {
            x -= 30 * S;
            ImGui.SetCursorScreenPos(new(x, middle - 13 * S));
            if (Look.IconButton("##checked", Icon(FontAwesomeIcon.Check), bid.Checked ? "Result checked (click to undo)"
                    : "Mark the result as checked, which stops the reminder. Claiming your refund at the placard clears the bid by itself.", bid.Checked))
            {
                bid.Checked = !bid.Checked;
                Config.Save();
            }
            controls |= ImGui.IsItemHovered();
        }

        var district = HousingData.Get(bid.DistrictId)?.Name.Replace("The ", "") ?? "?";
        var details = new[]
        {
            bid.Size >= 0 ? HousingData.SizeName(bid.Size).ToLowerInvariant() : "",
            bid.Entries is { } n ? $"{n} bid{(n == 1 ? "" : "s")}" : "bids unknown",
            bid.LotteryNumber is { } number ? $"number {number}" : "",
            bid.WorldId != paissa.WorldId ? bid.WorldName : "",
        };
        var whose = bid.CharacterId == Plugin.PlayerState.ContentId ? "Your bid" : bid.CharacterName;
        d.PushClipRect(min, new(x - 6 * S, max.Y), true);
        Chassis.DrawIcon(d, new(min.X + 18 * S, middle), 13 * S, P.Accent, Icon(FontAwesomeIcon.Bookmark));
        var after = Chassis.DrawText(d, Chassis.Strong, min.X + 32 * S, middle, P.Text, $"{district}, ward {bid.Ward + 1}, plot {bid.Plot + 1}");
        Chassis.DrawText(d, Chassis.Small, after + 9 * S, middle, Look.Mix(P.Muted, P.Text, 0.25f), $"{whose}: {string.Join(", ", details.Where(t => t.Length > 0))}");
        d.PopClipRect();

        if (hovered && !controls)
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            Chassis.Tip((bid.Confirmed ? "Read from the game's lottery status (/timers)" : bid.Automatic ? "Detected from the lottery deposit at the placard" : "Marked by hand")
                        + $" on {bid.BidAtUtc.ToLocalTime():g}");
        }
        ImGui.SetCursorScreenPos(min); ImGui.Dummy(size);
        if (unmark) plugin.Bids.Unmark(bid);
    }

    // ───────────────────────────── the list ─────────────────────────────

    private void DrawList(PaissaClient paissa, Vector2 at, Vector2 size)
    {
        ImGui.PushID("list");
        var end = at + size;
        ImGui.SetCursorScreenPos(at);
        var top = DrawFilters(at, end.X) + 7 * S + Chassis.PanelTabHeight * S;
        top = MathF.Round(top);
        var open = DrawDistrictTabs(at.X + 12 * S, top);

        // In a wider window the columns get more room, not only the first one.
        var more = Math.Clamp((size.X / S - 540) / 7, 0, 26);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, new Vector2(4.5f * S, 0));
        ImGui.SetCursorScreenPos(new(at.X, top));
        if (Tables.Begin("##plots", new Vector2(size.X, end.Y - top), open, sort,
                ("District", 0, false), ("Ward", 36 + more, true), ("Plot", 32 + more, true), ("Size", 52 + more, false),
                ("Price", 74 + more, true), ("Who", 46 + more, false), ("Bids", 36 + more, true), ("", 70 + more, false)))
        {
            foreach (var plot in shown)
            {
                if (Tables.Row(RowHeight)) DrawRow(plot);
                Tables.EndRow();
            }
            Tables.End();
        }
        ImGui.PopStyleVar();
        if (shown.Count == 0)
            Look.Centered(new(at.X, top + Tables.RowHeight * S), end, paissa.Snapshot.Count == 0 ? "No open plots loaded yet."
                : claimingNow && Config.OnlyBiddableNow ? "Claiming period: no plots take bids until the next entry period."
                : "No plots match these filters.");
        ImGui.PopID();
    }

    private void DrawRow(OpenPlot plot)
    {
        var picked = selected == plot.Key;
        var (clicked, hovered) = Tables.RowButton(picked);
        if (clicked) selected = plot.Key;

        // On the picked row's colour, grey and the size colours would be hard to read, so those move toward the text colour.
        var size = Look.SizeColor(plot.Size);
        Tables.Text(HousingData.Get(plot.DistrictId)?.Name.Replace("The ", "") ?? plot.DistrictId.ToString(), P.Text);
        ImGui.TableNextColumn(); Tables.Text((plot.WardNumber + 1).ToString(), P.Text, true);
        ImGui.TableNextColumn(); Tables.Text((plot.PlotNumber + 1).ToString(), P.Text, true);
        ImGui.TableNextColumn(); Tables.Text(HousingData.SizeName(plot.Size), picked ? Look.Mix(size, P.Text, 0.55f) : size);
        ImGui.TableNextColumn(); Tables.Text(plot.Price.ToString("N0"), P.Text, true);
        ImGui.TableNextColumn(); Tables.Text(WhoText(plot), picked ? P.Text : P.Muted);
        ImGui.TableNextColumn(); Tables.Text(plot.LottoEntries?.ToString() ?? (plot.IsLottery ? "?" : "-"), P.Text, true);

        // The bookmark marks or unmarks this plot as the logged-in character's bid for this period.
        ImGui.TableNextColumn();
        var go = Chassis.ButtonWidth("Go"); var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        var mine = plugin.Bids.IsMine(plot); var controls = false;
        Tables.Center(22 * S); ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = right - go - 25 * S });
        if (Look.IconButton("##bookmark", Icon(FontAwesomeIcon.Bookmark), mine ? "Your bid this period. Click to unmark." : "Mark as your bid this period", mine, 22, !picked))
        {
            if (mine && plugin.Bids.Mine is { } bid) plugin.Bids.Unmark(bid);
            else plugin.Bids.Mark(plot, automatic: false);
        }
        controls |= ImGui.IsItemHovered();
        Tables.Center(22 * S); ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() with { X = right - go });
        if (Chassis.Button("Go", primary: picked, height: 22)) { selected = plot.Key; plugin.SendGo(plot); }
        if (ImGui.IsItemHovered()) { controls = true; Chassis.Tip(plugin.DescribeGo(plot)); }
        if (ImGui.BeginPopupContextItem("##go"))
        {
            if (ImGui.Selectable("Copy the Lifestream command")) ImGui.SetClipboardText(plugin.LifestreamLine(plot));
            ImGui.EndPopup();
        }
        if (!hovered || controls) return;
        ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        Chassis.Tip(RowTooltip(plot));
    }

    private static string RowTooltip(OpenPlot p)
    {
        var phase = !p.IsLottery ? "First come, first served"
            : p.LottoPhase switch
            {
                LottoPhase.Entry when p.PhaseExpired => "Entry period ended (not rescanned since)",
                LottoPhase.Entry => $"Taking bids for {PeriodIndicator.Left(p.LottoPhaseUntil ?? 0)}",
                LottoPhase.Results => "Results period: no new bids",
                LottoPhase.Unavailable => "Closed until the next entry period",
                _ => "Lottery phase unknown",
            };
        var sub = p.PlotNumber >= 30 ? "Subdivision\n" : "";
        return $"{sub}{phase}\nLast seen {Ago(p.LastUpdatedTime)} by a PaissaDB contributor";
    }

    // ───────────────────────────── filters ─────────────────────────────

    /// <summary>Sizes, who can bid, and biddable now. They go on to a second line in a narrow window. Returns where they end.</summary>
    private float DrawFilters(Vector2 at, float right)
    {
        var d = ImGui.GetWindowDrawList(); var changed = false; var x = at.X; var y = at.Y; var tall = Chassis.ButtonHeight * S;
        void Place(float wide) { if (x > at.X && x + wide > right) { x = at.X; y += tall + 3 * S; } ImGui.SetCursorScreenPos(new(x, y)); x += wide + 2 * S; }
        void Filter(string name, bool on, string tip, Action<bool> set)
        {
            Place(Chassis.FilterWidth(name, "", false));
            if (Chassis.Filter(name, "", "", on)) { set(!on); changed = true; }
            if (ImGui.IsItemHovered()) Chassis.Tip(tip);
        }
        void Divider() { d.AddLine(new(x + 5 * S, y + 6 * S), new(x + 5 * S, y + tall - 6 * S), U(P.Line)); x += 11 * S; }

        Filter("Small", Config.ShowSmall, "Small plots", v => Config.ShowSmall = v);
        Filter("Medium", Config.ShowMedium, "Medium plots", v => Config.ShowMedium = v);
        Filter("Large", Config.ShowLarge, "Large plots", v => Config.ShowLarge = v);
        Divider();
        Filter("Private", Config.ShowPrivate, "Plots individuals can bid on", v => Config.ShowPrivate = v);
        Filter("FC", Config.ShowFc, "Plots free companies can bid on", v => Config.ShowFc = v);
        Divider();
        using (Chassis.In(Chassis.Small))
        {
            const string label = "Biddable now"; var now = Config.OnlyBiddableNow;
            x += 4 * S; Place(22 * S + ImGui.CalcTextSize(label).X);
            ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() + new Vector2(0, 2 * S));
            if (Chassis.Check(label, ref now)) { Config.OnlyBiddableNow = now; changed = true; }
        }
        if (ImGui.IsItemHovered()) Chassis.Tip("Hide plots in the results period or closed until the next entry period");
        if (changed) Config.Save();
        return y + tall;
    }

    /// <summary>All, or one district. They stand on the list, and the open one is joined to it.</summary>
    private Backdrop.TabShape? DrawDistrictTabs(float x, float bottom)
    {
        Backdrop.TabShape? open = null; var all = Config.HiddenDistricts.Count == 0; var changed = false;
        if (Chassis.PanelTab("##tab0", "All", x, bottom, all, true, ref open)) { Config.HiddenDistricts.Clear(); changed = true; }
        x += Chassis.PanelTabWidth("All");
        foreach (var district in HousingData.Districts)
        {
            var name = district.Name.Replace("The ", "");
            if (Chassis.PanelTab($"##tab{district.TerritoryId}", name, x, bottom, !all && !Config.HiddenDistricts.Contains(district.TerritoryId), true, ref open))
            {
                Config.ShowOnly(district.TerritoryId);
                changed = true;
            }
            x += Chassis.PanelTabWidth(name);
        }
        if (changed) Config.Save();
        return open;
    }

    private int FilterHash() => HashCode.Combine(
        string.Join(",", Config.HiddenDistricts.Order()),
        HashCode.Combine(Config.ShowSmall, Config.ShowMedium, Config.ShowLarge),
        HashCode.Combine(Config.ShowPrivate, Config.ShowFc, Config.OnlyBiddableNow),
        sort.Column, sort.Ascending, claimingNow);

    /// <summary>True while the world is in its results (claiming) period, when no plot takes bids.</summary>
    private bool claimingNow;

    private void RefreshShown(PaissaClient paissa)
    {
        claimingNow = LotteryStatus.From(paissa.Snapshot) is { Phase: LottoPhase.Results };
        var hash = FilterHash();
        if (paissa.Version == seenVersion && hash == seenFilterHash) return;
        seenVersion = paissa.Version;
        plugin.Bids.Refresh(paissa.Snapshot, paissa.WorldId);
        seenFilterHash = hash;

        var q = paissa.Snapshot.Where(Passes);
        IOrderedEnumerable<OpenPlot> ordered = sort.Column switch
        {
            ByDistrict => Order(q, x => x.DistrictId),
            ByWard => Order(q, x => x.WardNumber),
            ByPlot => Order(q, x => x.PlotNumber),
            BySize => Order(q, x => x.Size),
            ByPrice => Order(q, x => x.Price),
            ByWho => Order(q, x => (int)x.PurchaseSystem),
            _ => Order(q, x => x.LottoEntries ?? int.MaxValue),
        };
        shown = ordered.ThenBy(x => x.DistrictId).ThenBy(x => x.WardNumber).ThenBy(x => x.PlotNumber).ToList();
    }

    private IOrderedEnumerable<OpenPlot> Order<T>(IEnumerable<OpenPlot> q, Func<OpenPlot, T> key) =>
        sort.Ascending ? q.OrderBy(key) : q.OrderByDescending(key);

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

    private void DrawMap(PaissaClient paissa, Vector2 min, Vector2 size)
    {
        var d = ImGui.GetWindowDrawList(); var max = min + size;
        var plot = selected is { } key
            ? paissa.Snapshot.FirstOrDefault(p => p.Key == key) ?? plugin.Bids.Current.FirstOrDefault(b => b.Key == key)?.AsPlot()
            : null;
        var pins = plot == null ? [] : HousingData.GetPins(plot.DistrictId);
        if (plot == null || pins.Length < 60)
        {
            Backdrop.Glass(d, min, max);
            Look.Centered(min, max, plot != null ? "No map data for this district." : selected == null ? "Pick a plot to see its ward." : "That plot is no longer open.");
            return;
        }
        // The map fills the whole panel, edge to edge. The plot's details are already in the list beside it.
        var rounding = 7 * S;
        ImGui.PushClipRect(min, max, true);
        d.AddRectFilled(min, max, U(Look.Mix(P.Base, P.Line, 0.6f)), rounding);
        DrawWard(paissa, plot, pins, min, size, rounding);
        ImGui.PopClipRect();
        if (!P.Flat) d.AddRect(min, max, U(P.Text, 0.15f), rounding);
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
            d.AddImageRounded(texture.Handle, mapPos, mapPos + size, min / 2048f, max / 2048f, U(new Vector4(1, 1, 1, 1)), rounding);
            // Warm the map toward the palette so it sits in the theme rather than looking like a screenshot.
            d.AddRectFilled(mapPos, mapPos + size, U(P.Base with { W = 0.28f }), rounding);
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
            d.AddCircleFilled(p, boardR, U(P.Base, 0.75f), 24);
            d.AddImage(boardIcon.Handle, p - boardHalf, p + boardHalf);
            if (overMap && Vector2.Distance(mouse, p) <= boardR) boardHovered = true;
        }

        OpenPlot? hovered = null;
        var hoveredNumber = -1;
        using (Chassis.In(Chassis.SmallStrong))
        {
            for (var i = 0; i < 30; i++)
            {
                var number = first + i;
                var p = ToScreen(half[i].Pixel);
                if (openHere.TryGetValue(number, out var open))
                {
                    var isPicked = number == plot.PlotNumber;
                    var color = isPicked ? P.Accent : Look.SizeColor(open.Size);
                    if (!isPicked && !Passes(open)) color = color with { W = 0.45f };
                    if (isPicked)
                    {
                        // The picked plot wears the theme's accent, with a soft halo so it's found at a glance.
                        d.AddCircleFilled(p, radius + 9 * S, U(P.Accent, 0.22f), 32);
                        d.AddCircle(p, radius + 5 * S, U(P.Accent), 32, 2.5f * S);
                    }
                    d.AddCircleFilled(p, radius, U(color), 24);
                    d.AddCircle(p, radius, U(P.AccentInk), 24, 2f * S);
                    var label = (number + 1).ToString();
                    var ls = ImGui.CalcTextSize(label);
                    d.AddText(new Vector2(MathF.Round(p.X - ls.X / 2f), MathF.Round(p.Y - ls.Y / 2f)), U(P.AccentInk), label);
                }
                else
                {
                    d.AddCircleFilled(p, radius * 0.45f, U(P.Base, 0.7f), 12);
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
            var label = mapZoom > 1.001f ? $"{mapZoom:0.0}×  Reset" : "Reset";
            var wide = Chassis.Measure(Chassis.Small, label).X + 18 * S;
            var bMin = new Vector2(mapPos.X + size.X - 9 * S - wide, mapPos.Y + 9 * S);
            var bMax = bMin + new Vector2(wide, 22 * S);
            resetHovered = overMap && mouse.X >= bMin.X && mouse.Y >= bMin.Y && mouse.X <= bMax.X && mouse.Y <= bMax.Y;
            d.AddRectFilled(bMin, bMax, U(resetHovered ? P.Chosen : P.Field), Chassis.Corner * S);
            if (!P.Flat) d.AddRect(bMin, bMax, U(P.Line), Chassis.Corner * S);
            Chassis.DrawText(d, Chassis.Small, bMin.X + 9 * S, (bMin.Y + bMax.Y) / 2, P.Text, label);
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
            if (boardHovered) Chassis.Tip("Market board");
            return;
        }
        if (hovered != null)
        {
            Chassis.Tip($"Plot {hovered.PlotNumber + 1}, {HousingData.SizeName(hovered.Size).ToLowerInvariant()}\n{hovered.Price:N0} gil, {WhoText(hovered)}\n" +
                             $"Bids: {hovered.LottoEntries?.ToString() ?? "?"}\nClick to select");
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) selected = hovered.Key;
        }
        else
        {
            Chassis.Tip($"Plot {hoveredNumber + 1} (owned)");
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

    private static string Ago(double unix)
    {
        var span = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds((long)(unix * 1000));
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes}m ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h ago";
        return $"{(int)span.TotalDays}d ago";
    }
}
