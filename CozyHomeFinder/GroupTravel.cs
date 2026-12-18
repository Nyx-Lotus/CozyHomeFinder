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

    /// <summary>
    /// Go calls this with the line it is about to post, so the copy of it that comes back to us in the channel isn't
    /// followed as if someone else had posted it (that sent us to the plot a second time).
    /// </summary>
    public void NoteOwnPost(string shareLine)
    {
        if (Parse(shareLine) is not { } own) return;
        lastFollowed = own.Command;
        lastFollowedAt = DateTime.UtcNow;
    }

    private static (string Command, string District, string Ward, string Plot)? Parse(string text)
    {
        if (!text.Contains(Tag)) return null;
        var match = Line.Match(text);
        if (!match.Success) return null;

        var district = match.Groups["district"].Value;
        var lifestreamDistrict = HousingData.Districts.First(d => d.Name.Replace("The ", "") == district).LifestreamName;
        var ward = match.Groups["ward"].Value;
        var plot = match.Groups["plot"].Value;
        return ($"/li {match.Groups["world"].Value} {lifestreamDistrict} {ward} {plot}", district, ward, plot);
    }

    private void OnChat(IHandleableChatMessage message)
    {
        try
        {
            if (!plugin.Config.GroupTravel || !Listens(message.LogKind, plugin.Config.GroupChannel)) return;
            // SourceKind can't tell us whether we sent the line: the game only fills it in for battle and system
            // messages, not party, FC or linkshell chat. NoteOwnPost covers our own lines instead.
            if (Parse(message.Message.TextValue) is not { } line) return;
            var (command, district, ward, plot) = line;

            // Our own Go's line, linkshell echoes and double posts shouldn't send us twice.
            if (command == lastFollowed && DateTime.UtcNow - lastFollowedAt < TimeSpan.FromSeconds(10)) return;
            lastFollowed = command;
            lastFollowedAt = DateTime.UtcNow;

            var who = message.Sender.TextValue;
            Plugin.Framework.RunOnFrameworkThread(() =>
            {
                if (Plugin.Commands.ProcessCommand(command))
                    Plugin.Chat.Print($"[CozyHomeFinder] Following {who} to {district} ward {ward} plot {plot}.");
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
