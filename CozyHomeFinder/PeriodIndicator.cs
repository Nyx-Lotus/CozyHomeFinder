using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// The lottery period at the top of the Plots page, in the style picked in Settings: a seal whose ring drains, a bar of the whole
/// nine days, or a row of days. Bidding is in the accent colour and claiming in the theme's green.
/// </summary>
internal static class PeriodIndicator
{
    private const float EntryDays = 5, ResultsDays = 4, Day = 86400;
    private static float S => ImGuiHelpers.GlobalScale;
    private static Palette P => Chassis.P;
    private static uint U(Vector4 c) => Look.U(c);

    public static float Height(PhaseStyle style) => style switch { PhaseStyle.Calendar => 44, PhaseStyle.CycleBar => 34, _ => 38 } * S;

    /// <summary>Draws it with its left edge at <paramref name="at"/>, and shows when the period ends while the mouse is on it.</summary>
    public static void Draw(PhaseStyle style, LotteryStatus? status, Vector2 at)
    {
        var right = style switch { PhaseStyle.Calendar => Calendar(at, status), PhaseStyle.CycleBar => Bar(at, status), _ => Seal(at, status) };
        ImGui.SetCursorScreenPos(at); ImGui.Dummy(new Vector2(right - at.X, Height(style)));
        if (status is not { } s || !ImGui.IsItemHovered()) return;
        var until = DateTimeOffset.FromUnixTimeSeconds(s.UntilUnix).LocalDateTime;
        Chassis.Tip(s.Phase == LottoPhase.Entry
            ? $"Bids can be placed at a plot's placard until {until:g}."
            : $"Bidding is closed. Winners claim their plot and everyone else collects their refund until {until:g}.");
    }

    private static bool Claiming(LotteryStatus? status) => status is { Phase: LottoPhase.Results };
    private static string Title(LotteryStatus? status) => status == null ? "Period unknown" : Claiming(status) ? "Claiming" : "Bidding open";
    private static float SecondsLeft(LotteryStatus s) => s.UntilUnix - DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static float Seal(Vector2 at, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList(); var claiming = Claiming(status); var r = 15 * S; var center = at + new Vector2(19 * S);
        d.AddCircleFilled(center, r, U(P.Surface), 40); d.AddCircle(center, r, U(P.Line), 40, 3.5f * S);
        if (status is { } s && Math.Clamp(SecondsLeft(s) / ((claiming ? ResultsDays : EntryDays) * Day), 0, 1) is var left and > 0.001f)
        {
            d.PathArcTo(center, r, -MathF.PI / 2, -MathF.PI / 2 + left * MathF.Tau, 48);
            d.PathStroke(U(claiming ? P.Live : P.Accent), ImDrawFlags.None, 3.5f * S);
        }
        var letter = status == null ? "?" : claiming ? "C" : "B";
        Chassis.DrawText(d, Chassis.Strong, center.X - Chassis.Measure(Chassis.Strong, letter).X / 2, center.Y, P.Text, letter);
        var under = status is not { } known ? "No recent plot data" : claiming ? $"Winners claim at the placard, {Left(known.UntilUnix)} left" : $"Entry period ends in {Left(known.UntilUnix)}";
        var x = at.X + 48 * S;
        return Math.Max(Chassis.DrawText(d, Chassis.Title, x, at.Y + 10 * S, P.Text, Title(status)), Chassis.DrawText(d, Chassis.Small, x, at.Y + 29 * S, P.PageMuted, under));
    }

    private static float Bar(Vector2 at, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList(); var claiming = Claiming(status); float wide = 340 * S, gap = 4 * S, tall = 9 * S, y = at.Y + 22 * S, right = at.X + wide;
        var end = status is { } known ? $", ends in {Left(known.UntilUnix)}" : "";
        var claim = "Claiming" + (claiming ? end : "");
        Chassis.DrawText(d, Chassis.Small, at.X, at.Y + 8 * S, status != null && !claiming ? P.Accent : P.PageMuted, status == null ? "Period unknown" : "Bidding" + (claiming ? "" : end));
        Chassis.DrawText(d, Chassis.Small, right - Chassis.Measure(Chassis.Small, claim).X, at.Y + 8 * S, claiming ? P.Live : P.PageMuted, claim);
        var bids = (wide - gap) * EntryDays / (EntryDays + ResultsDays); var second = at.X + bids + gap;
        d.AddRectFilled(new(at.X, y), new(at.X + bids, y + tall), U(P.Line), 3 * S); d.AddRectFilled(new(second, y), new(right, y + tall), U(P.Line), 3 * S);
        if (status is not { } s) return right;
        var part = Math.Clamp(1 - SecondsLeft(s) / ((claiming ? ResultsDays : EntryDays) * Day), 0, 1);
        var from = claiming ? second : at.X; var now = from + part * (claiming ? right - second : bids);
        if (now - from > 1) d.AddRectFilled(new(from, y), new(now, y + tall), U(claiming ? P.Live : P.Accent), Math.Min(3 * S, (now - from) / 2));
        d.AddRectFilled(new(now - 1.5f * S, y - 4 * S), new(now + 1.5f * S, y + tall + 4 * S), U(P.Text), 1.5f * S);
        return right;
    }

    private static float Calendar(Vector2 at, LotteryStatus? status)
    {
        var d = ImGui.GetWindowDrawList(); var claiming = Claiming(status); var cell = 32 * S; var r = 12 * S;
        // The nine days start five days before bidding ends. Without data it's an empty row from today.
        var start = status is { } s ? DateTimeOffset.FromUnixTimeSeconds(s.UntilUnix).ToLocalTime().AddDays(claiming ? -(EntryDays + ResultsDays) : -EntryDays) : DateTimeOffset.Now;
        var today = status == null ? -1 : (int)Math.Floor((DateTimeOffset.Now - start).TotalDays);
        for (var i = 0; i < 9; i++)
        {
            var date = start.AddDays(i); var center = new Vector2(at.X + cell * (i + 0.5f), at.Y + 30 * S); var color = i < EntryDays ? P.Accent : P.Live; var past = i <= today;
            var name = date.ToString("ddd", CultureInfo.InvariantCulture); var number = date.Day.ToString();
            Chassis.DrawText(d, Chassis.Small, center.X - Chassis.Measure(Chassis.Small, name).X / 2, at.Y + 7 * S, i == today ? P.Text : P.PageMuted, name);
            if (past) d.AddCircleFilled(center, r, U(color), 32); else d.AddCircle(center, r - 0.75f * S, U(color with { W = 0.55f }), 32, 1.5f * S);
            if (i == today) d.AddCircle(center, r + 2 * S, U(P.Text), 32, 2 * S);
            Chassis.DrawText(d, Chassis.Small, center.X - Chassis.Measure(Chassis.Small, number).X / 2, center.Y, past ? P.AccentInk : P.PageMuted, number);
        }
        var x = at.X + cell * 9 + 12 * S;
        var end = Chassis.DrawText(d, Chassis.Strong, x, at.Y + 14 * S, P.Text, Title(status));
        return status is { } known ? Math.Max(end, Chassis.DrawText(d, Chassis.Small, x, at.Y + 32 * S, P.PageMuted, $"{Left(known.UntilUnix)} left")) : end;
    }

    public static string Left(long unix)
    {
        var span = DateTimeOffset.FromUnixTimeSeconds(unix) - DateTimeOffset.UtcNow;
        if (span.TotalHours < 1) return $"{Math.Max(0, (int)span.TotalMinutes)}m";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours}h {span.Minutes}m";
        return $"{(int)span.TotalDays}d {span.Hours}h";
    }
}
