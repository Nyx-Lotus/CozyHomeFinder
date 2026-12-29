using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface;

namespace CozyHomeFinder;

/// <summary>
/// A sticky alert card in the style of CozyMarket's Item watch deal alerts, silent (no sound, no chat line). After login:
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
                $"{who} hasn't bid yet · entries close {When(status.UntilUnix)}", false, null, end);
        else if (status.Phase == LottoPhase.Results && bid is { Checked: false } b)
        {
            var district = HousingData.Get(b.DistrictId)?.Name.Replace("The ", "") ?? "?";
            alert = new Alert($"claim:{end}", "Lottery results are in",
                $"{who}'s bid: {district} ward {b.Ward + 1} plot {b.Plot + 1}" + (b.LotteryNumber is { } n ? $" (number {n})" : "") +
                $" · check by {When(status.UntilUnix)}", true, b, end);
        }
        return alert == null || dismissed.Contains(alert.Key) ? null : alert;
    }

    private void DrawAlert(Alert alert)
    {
        var S = Theme.S;
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.WorkPos + new Vector2(viewport.WorkSize.X / 2, viewport.WorkSize.Y * 0.10f), ImGuiCond.Appearing, new Vector2(0.5f, 0));
        Theme.PushStyle(false);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(18, 14) * S);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Vector4.Zero);
        const ImGuiWindowFlags flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.AlwaysAutoResize |
                                       ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings;
        if (ImGui.Begin("##CozyHomeFinderAlert", flags))
        {
            var min = ImGui.GetWindowPos();
            var max = min + ImGui.GetWindowSize();
            Frame(min, max);

            var start = ImGui.GetCursorScreenPos();
            var icon = (alert.Results ? FontAwesomeIcon.Trophy : FontAwesomeIcon.Home).ToIconString();
            Vector2 iconSize;
            using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push()) iconSize = ImGui.CalcTextSize(icon);
            var titleSize = Theme.Measure(Theme.Heading, alert.Title);
            var detailSize = Theme.Measure(Theme.Label, alert.Detail);
            var pill = new Vector2(130, 34) * S;
            var second = new Vector2(alert.Results ? 110 : 150, 34) * S;
            var dismiss = new Vector2(110, 34) * S;
            var gap = 10 * S;

            // Each line is centered on the widest one: icon and title, the detail, then the buttons.
            var titleRow = iconSize.X + gap + titleSize.X;
            var buttonRow = pill.X + gap + second.X + gap + dismiss.X;
            var width = Math.Max(Math.Max(titleRow, detailSize.X), buttonRow);
            var titleX = start.X + (width - titleRow) / 2f;
            var d = ImGui.GetWindowDrawList();
            using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
                d.AddText(new Vector2(titleX, start.Y + (titleSize.Y - iconSize.Y) / 2f), Theme.U(Theme.Accent), icon);
            Theme.TextAt(Theme.Heading, new Vector2(titleX + iconSize.X + gap, start.Y), Theme.Text, alert.Title);
            Theme.TextAt(Theme.Label, new Vector2(start.X + (width - detailSize.X) / 2f, start.Y + titleSize.Y + 3 * S), Theme.Muted, alert.Detail);
            ImGui.Dummy(new Vector2(width, titleSize.Y + detailSize.Y + 14 * S));
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (width - buttonRow) / 2f);

            if (alert.Results && alert.Bid is { } bid)
            {
                if (Theme.Pill("##alertgo", "Teleport", pill)) plugin.SendGo(bid.AsPlot());
                if (ImGui.IsItemHovered()) Theme.Tooltip(plugin.DescribeGo(bid.AsPlot()));
                ImGui.SameLine(0, gap);
                if (Ghost("##alertchecked", "Checked", second)) { plugin.Bids.MarkChecked(bid); current = null; }
                if (ImGui.IsItemHovered()) Theme.Tooltip("You've seen the result: stops this alert for this lottery");
            }
            else
            {
                if (Theme.Pill("##alertopen", "See plots", pill)) plugin.OpenMain();
                ImGui.SameLine(0, gap);
                if (Ghost("##alertskip", "Skip this period", second))
                {
                    plugin.Config.SkippedPeriods[Plugin.PlayerState.ContentId] = alert.EntryEnd;
                    plugin.Config.Save();
                    current = null;
                }
                if (ImGui.IsItemHovered()) Theme.Tooltip("Nothing you like? No more reminders to bid on this character until the next entry period.");
            }
            ImGui.SameLine(0, gap);
            if (Ghost("##alertdismiss", "Dismiss", dismiss)) { dismissed.Add(alert.Key); current = null; }
            if (ImGui.IsItemHovered()) Theme.Tooltip("Hide it until your next login");
        }
        ImGui.End();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(2);
        Theme.PopStyle();
    }

    /// <summary>CozyMarket's alert frame: a dark card with an accent wash at the top, a breathing accent edge and a travelling light.</summary>
    private static void Frame(Vector2 min, Vector2 max)
    {
        var S = Theme.S;
        var d = ImGui.GetWindowDrawList();
        var r = 12 * S;
        d.PushClipRect(min, max, false);
        d.AddRectFilled(min, max, Theme.U(Theme.Base, 0.96f), r);
        var wash = Theme.Current.GlowB;
        d.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + (max.Y - min.Y) * 0.6f),
            Theme.U(Theme.Accent, 0.16f), Theme.U(wash, 0.10f), Theme.U(wash, 0f), Theme.U(Theme.Accent, 0f));
        var pulse = Effects.ReduceMotion || !Effects.Enabled ? 1f : 0.55f + 0.45f * MathF.Sin(Effects.Time * 3.2f);
        d.AddRect(min + new Vector2(1.5f * S), max - new Vector2(1.5f * S), Theme.U(Theme.Accent, 0.25f * pulse), r, ImDrawFlags.None, 3 * S);
        d.AddRect(min, max, Theme.U(Theme.Accent, 0.65f + 0.35f * pulse), r, ImDrawFlags.None, 1.5f * S);
        if (Effects.Enabled) Effects.LightLine(new Vector2(min.X + r, max.Y - 2), new Vector2(max.X - r, max.Y - 2), 0.35f);
        d.PopClipRect();
    }

    /// <summary>A quiet outlined pill, for the secondary buttons.</summary>
    private static bool Ghost(string id, string text, Vector2 size)
    {
        var pos = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var held = ImGui.IsItemActive();
        var d = ImGui.GetWindowDrawList();
        var r = size.Y / 2f;
        d.AddRectFilled(pos, pos + size, Theme.U(held ? Theme.FrameActive : hovered ? Theme.FrameHover : Theme.FrameBg, 0.95f), r);
        d.AddRect(pos, pos + size, Theme.U(hovered ? Theme.Accent : Theme.Line, hovered ? 0.8f : 1f), r, ImDrawFlags.None, Theme.S);
        using (Theme.Button.Push())
        {
            var ts = ImGui.CalcTextSize(text);
            d.AddText(pos + (size - ts) / 2f, Theme.U(hovered ? Theme.Text : Theme.Muted), text);
        }
        return clicked;
    }

    private static string When(long unix)
    {
        var local = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
        var days = (local.Date - DateTime.Now.Date).Days;
        var day = days switch { 0 => "today", 1 => "tomorrow", _ => local.ToString("dddd") };
        return $"{day} {local:h:mm tt}";
    }
}
