using System.Text.RegularExpressions;
using Dalamud.Game.Chat;
using Dalamud.Game.Text;

namespace CozyHomeFinder;

/// <summary>
/// Group travel: when on, Go also posts a short line in the chosen channel, and any line like it that someone else
/// posts in that channel sends you to the same plot. Everyone who has CozyHomeFinder with group travel on, and can
/// see that channel, goes together. Nothing happens for players without the plugin; they just see the address.
/// </summary>
public sealed class GroupTravel : IDisposable
{
    public static readonly (string Command, string Name)[] Channels =
        new[] { ("/p", "Party"), ("/fc", "Free Company") }
        .Concat(Enumerable.Range(1, 8).Select(i => ($"/cwl{i}", $"Cross-world Linkshell {i}")))
        .Concat(Enumerable.Range(1, 8).Select(i => ($"/l{i}", $"Linkshell {i}")))
        .ToArray();

    private const string Tag = "[CozyHomeFinder]";
    private static readonly Regex Line = new(
        @"\[CozyHomeFinder\] Heading to (?<world>[A-Za-z']+), (?<district>Mist|Lavender Beds|Goblet|Shirogane|Empyreum) ward (?<ward>\d{1,2}) plot (?<plot>\d{1,2})",
        RegexOptions.Compiled);

    private readonly Plugin plugin;
    private string lastFollowed = "";
    private DateTime lastFollowedAt = DateTime.MinValue;

    public GroupTravel(Plugin plugin)
    {
        this.plugin = plugin;
        Plugin.Chat.ChatMessage += OnChat;
    }

    public void Dispose() => Plugin.Chat.ChatMessage -= OnChat;

    /// <summary>The line Go posts: readable by anyone, and recognised by CozyHomeFinder.</summary>
    public string ShareLine(OpenPlot plot)
    {
        var district = HousingData.Get(plot.DistrictId)?.Name.Replace("The ", "") ?? "?";
        return $"{plugin.Config.GroupChannel} {Tag} Heading to {plugin.Paissa.WorldName}, {district} ward {plot.WardNumber + 1} plot {plot.PlotNumber + 1} ({HousingData.SizeName(plot.Size)})";
    }

    private void OnChat(IHandleableChatMessage message)
    {
        try
        {
            if (!plugin.Config.GroupTravel || !Listens(message.LogKind, plugin.Config.GroupChannel)) return;
            if (message.SourceKind == XivChatRelationKind.LocalPlayer) return; // our own Go already moved us

            var text = message.Message.TextValue;
            if (!text.Contains(Tag)) return;
            var match = Line.Match(text);
            if (!match.Success) return;

            var district = match.Groups["district"].Value;
            var lifestreamDistrict = HousingData.Districts.First(d => d.Name.Replace("The ", "") == district).LifestreamName;
            var command = $"/li {match.Groups["world"].Value} {lifestreamDistrict} {match.Groups["ward"].Value} {match.Groups["plot"].Value}";

            // Linkshell echoes and double posts shouldn't send us twice.
            if (command == lastFollowed && DateTime.UtcNow - lastFollowedAt < TimeSpan.FromSeconds(10)) return;
            lastFollowed = command;
            lastFollowedAt = DateTime.UtcNow;

            var who = message.Sender.TextValue;
            Plugin.Framework.RunOnFrameworkThread(() =>
            {
                if (Plugin.Commands.ProcessCommand(command))
                    Plugin.Chat.Print($"[CozyHomeFinder] Following {who} to {district} ward {match.Groups["ward"].Value} plot {match.Groups["plot"].Value}.");
                else
                    Plugin.Chat.PrintError("[CozyHomeFinder] Couldn't follow: Lifestream isn't installed or isn't loaded.");
            });
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug(ex, "Group travel: couldn't read a chat line");
        }
    }

    private static bool Listens(XivChatType kind, string channel) => channel switch
    {
        "/p" => kind is XivChatType.Party or XivChatType.CrossParty,
        "/fc" => kind == XivChatType.FreeCompany,
        // The enum's linkshell values aren't all consecutive (CWLS 1 sits apart from 2-8), so match by name.
        _ when channel.StartsWith("/cwl") => kind.ToString() == $"CrossLinkShell{channel[4..]}",
        _ when channel.StartsWith("/l") => kind.ToString() == $"Ls{channel[2..]}",
        _ => false,
    };
}
