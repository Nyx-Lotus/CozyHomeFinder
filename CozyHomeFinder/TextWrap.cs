using System.Text;

namespace CozyHomeFinder;

/// <summary>
/// Breaks text into lines no wider than a set width. ImGui's own tooltip never wraps, so a long one came out as a single strip
/// that could be wider than the screen. Measuring is passed in, so this works without the game (and can be checked).
/// </summary>
internal static class TextWrap
{
    /// <summary>
    /// Wraps each line of <paramref name="text"/> at spaces. Line breaks already in it stay, and a list line ("  • Iron Ore")
    /// carries on under its own text. A single word that's too wide (a folder path) is cut where it has to be.
    /// </summary>
    public static string Wrap(string text, float width, Func<string, float> measure)
    {
        if (text.Length == 0 || width <= 0) return text;
        var lines = new List<string>();
        foreach (var line in text.Replace("\r", "").Split('\n')) WrapLine(line, width, measure, lines);
        return string.Join("\n", lines);
    }

    private static void WrapLine(string line, float width, Func<string, float> measure, List<string> lines)
    {
        if (measure(line) <= width) { lines.Add(line); return; }
        var start = line.Length - line.TrimStart(' ').Length;
        var indent = line[..start];
        var hanging = line.AsSpan(start).StartsWith("•") ? indent + "   " : indent;
        var current = new StringBuilder(indent);
        var empty = true;
        foreach (var word in line[start..].Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = word;
            if (!empty)
            {
                if (measure($"{current} {rest}") <= width) { current.Append(' ').Append(rest); continue; }
                lines.Add(current.ToString());
                current.Clear().Append(hanging);
            }
            while (measure(current + rest) > width)
            {
                var take = rest.Length;
                while (take > 1 && measure(current + rest[..take]) > width) take--;
                if (take == rest.Length) break; // one character left: it goes in however wide it is
                lines.Add(current + rest[..take]);
                rest = rest[take..];
                current.Clear().Append(hanging);
            }
            current.Append(rest);
            empty = false;
        }
        if (!empty) lines.Add(current.ToString());
    }
}
