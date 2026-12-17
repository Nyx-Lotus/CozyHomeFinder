using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiNotification;
using Dalamud.Interface.ImGuiNotification.EventArgs;

namespace CozyHomeFinder;

/// <summary>
/// Pop-ups like CozyMarket's: on login (and when the period turns while you're on), a reminder that the entry period is
/// open until this character has a bid marked, and during results a reminder to go check the result until it's marked as
/// checked. Each shows once per login.
/// </summary>
public sealed class Reminders : IDisposable
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan SettleAfterLogin = TimeSpan.FromSeconds(8);

    private readonly Plugin plugin;
    private readonly HashSet<string> shownThisLogin = new();
    private ulong character;
    private DateTime nextCheck = DateTime.MaxValue;
    private IActiveNotification? showing;

    public Reminders(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Plugin.Framework.Update -= OnUpdate;
        showing?.DismissNow();
    }

    private void OnUpdate(Dalamud.Plugin.Services.IFramework framework)
    {
        var id = LotteryClock.HomeWorldId != 0 ? Plugin.PlayerState.ContentId : 0;
        if (id != character)
        {
            // A new login (or a character switch): every reminder may show again.
            character = id;
            shownThisLogin.Clear();
            if (id == 0) { nextCheck = DateTime.MaxValue; return; }
            nextCheck = DateTime.UtcNow + SettleAfterLogin;
            FetchPeriod(LotteryClock.HomeWorldId);
        }
        if (id == 0 || DateTime.UtcNow < nextCheck) return;
        nextCheck = DateTime.UtcNow + CheckEvery;
        if (plugin.Config.LotteryReminders) Check();
    }

    /// <summary>Asks PaissaDB for the period on login, so the reminder doesn't depend on the plot list having been opened.</summary>
    private void FetchPeriod(int worldId)
    {
        _ = Task.Run(async () =>
        {
            var status = await plugin.Paissa.FetchStatusAsync(worldId);
            if (status is { } s) await Plugin.Framework.RunOnFrameworkThread(() => plugin.Lottery.Remember(worldId, s));
        });
    }

    private void Check()
    {
        var world = LotteryClock.HomeWorldId;
        if (plugin.Lottery.For(world) is not { } status) return;
        var end = LotteryClock.EntryEnd(status);
        var bid = plugin.Bids.MineFor(end);
        var who = Plugin.PlayerState.CharacterName;

        if (status.Phase == LottoPhase.Entry && bid == null)
        {
            Show($"bid:{end}", "Housing lottery is open",
                $"Entries on {LotteryClock.HomeWorldName} close {When(status.UntilUnix)}, and {who} hasn't bid yet.",
                NotificationType.Info, args =>
                {
                    if (ImGui.Button("See open plots")) { plugin.OpenMain(); args.Notification.DismissNow(); }
                });
        }
        else if (status.Phase == LottoPhase.Results && bid is { Checked: false } b)
        {
            var district = HousingData.Get(b.DistrictId)?.Name.Replace("The ", "") ?? "?";
            Show($"claim:{end}", "Lottery results are in",
                $"Check whether {who} won {district} ward {b.Ward + 1} plot {b.Plot + 1} at its placard, by {When(status.UntilUnix)}.",
                NotificationType.Info, args =>
                {
                    if (ImGui.Button("Go check")) { plugin.SendGo(b.AsPlot()); args.Notification.DismissNow(); }
                    ImGui.SameLine();
                    if (ImGui.Button("Already checked")) { plugin.Bids.MarkChecked(b); args.Notification.DismissNow(); }
                });
        }
    }

    private void Show(string key, string title, string message, NotificationType type, Action<INotificationDrawArgs> actions)
    {
        if (!shownThisLogin.Add(key)) return;
        Plugin.Chat.Print($"[CozyHomeFinder] {message}");
        try { FFXIVClientStructs.FFXIV.Client.UI.UIGlobals.PlayChatSoundEffect(6); } catch (Exception ex) { Plugin.Log.Debug(ex, "No alert sound"); }
        try
        {
            showing?.DismissNow();
            showing = Plugin.Notifications.AddNotification(new Notification
            {
                Title = title, Content = message, Type = type,
                InitialDuration = TimeSpan.FromSeconds(30), Minimized = false,
            });
            showing.DrawActions += actions;
        }
        catch (Exception ex) { Plugin.Log.Debug(ex, "No notification"); }
    }

    private static string When(long unix)
    {
        var local = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
        var days = (local.Date - DateTime.Now.Date).Days;
        var day = days switch { 0 => "today", 1 => "tomorrow", _ => local.ToString("dddd") };
        return $"{day} at {local:h:mm tt}";
    }
}
