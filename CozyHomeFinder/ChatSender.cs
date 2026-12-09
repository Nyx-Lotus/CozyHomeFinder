using System.Text;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace CozyHomeFinder;

/// <summary>Sends a line through the game's chat box, as if typed. Must run on the framework thread.</summary>
public static unsafe class ChatSender
{
    private const AllowedEntities Allowed =
        AllowedEntities.UppercaseLetters | AllowedEntities.LowercaseLetters | AllowedEntities.Numbers |
        AllowedEntities.SpecialCharacters | AllowedEntities.CharacterList | AllowedEntities.OtherCharacters |
        AllowedEntities.Payloads | AllowedEntities.Unknown9;

    /// <summary>Returns null on success, or why the line wasn't sent.</summary>
    public static string? Send(string line)
    {
        line = line.Trim();
        if (line.Length == 0) return "The line is empty.";
        if (line.Contains('\n') || line.Contains('\r')) return "The line has a line break in it.";
        if (Encoding.UTF8.GetByteCount(line) > 500) return "The line is longer than chat allows.";

        var ui = UIModule.Instance();
        if (ui == null) return "The game UI isn't ready.";

        var str = Utf8String.FromString(line);
        try
        {
            str->SanitizeString(Allowed, null);
            var cleaned = str->ToString();
            if (cleaned != line) return "The game would have changed the line, so it wasn't sent.";
            ui->ProcessChatBoxEntry(str, nint.Zero, false);
            return null;
        }
        finally
        {
            str->Dtor(true);
        }
    }
}
