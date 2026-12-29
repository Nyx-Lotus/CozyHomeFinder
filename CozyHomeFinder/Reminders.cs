using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// A sticky alert card, silent (no sound, no chat line). After login:
/// while entries are open and this character has no bid marked, and during results until its bid is marked as checked.
/// It goes away by itself once that's done, with Dismiss until the next login, or with Skip this period until the next entry
/// period. Hidden in duties and cutscenes.
/// </summary>
public sealed class Reminders : IDisposable
{
    private static readonly TimeSpan SettleAfterLogin = TimeSpan.FromSeconds(8);

    private readonly Plugin plugin;
    private readonly HashSet<string> dismissed = new();
    private ulong character;
    private DateTime showFrom = DateTime.MaxValue;
    private Alert? current;
    private DateTime nextEvaluate;

    private sealed record Alert(string Key, string Title, string Detail, bool Results, BidRecord? Bid, long EntryEnd);

    public Reminders(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.PluginInterface.UiBuilder.Draw += Draw;
    }

    public void Dispose() => Plugin.PluginInterface.UiBuilder.Draw -= Draw;

    private void Draw()
    {
        var id = LotteryClock.HomeWorldId != 0 ? Plugin.PlayerState.ContentId : 0;
        if (id != character)
        {
            // A new login (or a character switch): dismissed alerts may show again.
            character = id;
            dismissed.Clear();
            current = null;
            showFrom = id == 0 ? DateTime.MaxValue : DateTime.UtcNow + SettleAfterLogin;
            if (id != 0) FetchPeriod(LotteryClock.HomeWorldId);
        }
        if (!plugin.Config.RemindersEnabled(id) || DateTime.UtcNow < showFrom) return;
        if (DateTime.UtcNow >= nextEvaluate)
        {
            nextEvaluate = DateTime.UtcNow.AddSeconds(1);
            current = Evaluate();
        }
        if (current == null || Busy()) return;
        DrawAlert(current);
    }

    /// <summary>Asks PaissaDB for the period on login, so the alert doesn't depend on the plot list having been opened.</summary>
    private void FetchPeriod(int worldId)
    {
        _ = Task.Run(async () =>
        {
            var status = await plugin.Paissa.FetchStatusAsync(worldId);
            if (status is { } s) await Plugin.Framework.RunOnFrameworkThread(() => plugin.Lottery.Remember(worldId, s));
        });
    }

    private static bool Busy() =>
        Plugin.Condition[ConditionFlag.BoundByDuty] || Plugin.Condition[ConditionFlag.BoundByDuty56] || Plugin.Condition[ConditionFlag.BoundByDuty95] ||
        Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent] || Plugin.Condition[ConditionFlag.WatchingCutscene] || Plugin.Condition[ConditionFlag.WatchingCutscene78];

    private Alert? Evaluate()
    {
        if (plugin.Lottery.For(LotteryClock.HomeWorldId) is not { } status) return null;
        var end = LotteryClock.EntryEnd(status);
        var bid = plugin.Bids.MineFor(end);
        var who = Plugin.PlayerState.CharacterName;

        Alert? alert = null;
        if (status.Phase == LottoPhase.Entry && bid == null && !plugin.Config.SkipsPeriod(Plugin.PlayerState.ContentId, end))
            alert = new Alert($"bid:{end}", $"Housing lottery is open on {LotteryClock.HomeWorldName}",
                $"{who} hasn't bid yet, entries close {When(status.UntilUnix)}", false, null, end);
        else if (status.Phase == LottoPhase.Results && bid is { Checked: false } b)
        {
            var district = HousingData.Get(b.DistrictId)?.Name.Replace("The ", "") ?? "?";
            alert = new Alert($"claim:{end}", "Lottery results are in",
                $"{who}'s bid: {district} ward {b.Ward + 1} plot {b.Plot + 1}" + (b.LotteryNumber is { } n ? $" (number {n})" : "") +
                $", check by {When(status.UntilUnix)}", true, b, end);
        }
        return alert == null || dismissed.Contains(alert.Key) ? null : alert;
    }

    private void DrawAlert(Alert alert)
    {
        using var look = Look.Use(plugin.Config);
        var s = ImGuiHelpers.GlobalScale; var p = Chassis.P; var pad = new Vector2(16, 13) * s; var gap = 8 * s;
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.WorkPos + new Vector2(viewport.WorkSize.X / 2, viewport.WorkSize.Y * 0.10f), ImGuiCond.Appearing, new Vector2(0.5f, 0));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Look.Mix(p.Surface, p.Accent, 0.08f));
        ImGui.PushStyleColor(ImGuiCol.Border, p.Flat ? p.Line : Look.Mix(p.Line, p.Accent, 0.6f));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, pad);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.AlwaysAutoResize |
                                       ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings;
        if (ImGui.Begin("##CozyHomeFinderAlert", flags))
        {
            // Each line is centered on the widest one: icon and title, the detail, then the buttons.
            const string teleport = "Teleport", check = "Checked", plots = "See plots", skip = "Skip this period", dismiss = "Dismiss";
            var (first, second) = alert.Results ? (teleport, check) : (plots, skip);
            var titleRow = 27 * s + Chassis.Measure(Chassis.Title, alert.Title).X;
            var detail = Chassis.Measure(Chassis.Small, alert.Detail).X;
            var buttons = Chassis.ButtonWidth(first) + Chassis.ButtonWidth(second) + Chassis.ButtonWidth(dismiss) + gap * 2;
            var width = Math.Max(Math.Max(titleRow, detail) + 24 * s, Math.Max(buttons, 400 * s));

            var d = ImGui.GetWindowDrawList(); var at = ImGui.GetCursorScreenPos(); var x = at.X + (width - titleRow) / 2;
            Chassis.DrawIcon(d, new(x + 9 * s, at.Y + 11 * s), 17 * s, p.Accent, (alert.Results ? FontAwesomeIcon.Trophy : FontAwesomeIcon.Home).ToIconString());
            Chassis.DrawText(d, Chassis.Title, x + 27 * s, at.Y + 11 * s, p.Text, alert.Title);
            Chassis.DrawText(d, Chassis.Small, at.X + (width - detail) / 2, at.Y + 33 * s, Look.Mix(p.Muted, p.Text, 0.25f), alert.Detail);
            ImGui.Dummy(new Vector2(width, 45 * s));
            ImGui.SetCursorScreenPos(new(at.X + (width - buttons) / 2, at.Y + 53 * s));

            if (alert.Results && alert.Bid is { } bid)
            {
                if (Chassis.Button(first, primary: true)) plugin.SendGo(bid.AsPlot());
                if (ImGui.IsItemHovered()) Chassis.Tip(plugin.DescribeGo(bid.AsPlot()));
                ImGui.SameLine(0, gap);
                if (Chassis.Button(second)) { plugin.Bids.MarkChecked(bid); current = null; }
                if (ImGui.IsItemHovered()) Chassis.Tip("You've seen the result: stops this alert for this lottery");
            }
            else
            {
                if (Chassis.Button(first, primary: true)) plugin.OpenMain();
                ImGui.SameLine(0, gap);
                if (Chassis.Button(second))
                {
                    plugin.Config.SkippedPeriods[Plugin.PlayerState.ContentId] = alert.EntryEnd;
                    plugin.Config.Save();
                    current = null;
                }
                if (ImGui.IsItemHovered()) Chassis.Tip("Nothing you like? No more reminders to bid on this character until the next entry period.");
            }
            ImGui.SameLine(0, gap);
            if (Chassis.Button(dismiss)) { dismissed.Add(alert.Key); current = null; }
            if (ImGui.IsItemHovered()) Chassis.Tip("Hide it until your next login");
        }
        ImGui.End();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);
    }

    private static string When(long unix)
    {
        var local = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
        var days = (local.Date - DateTime.Now.Date).Days;
        var day = days switch { 0 => "today", 1 => "tomorrow", _ => local.ToString("dddd") };
        return $"{day} {local:h:mm tt}";
    }
}
