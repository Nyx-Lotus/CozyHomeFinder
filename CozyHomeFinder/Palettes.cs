using System.Numerics;

namespace CozyHomeFinder;

/// <summary>
/// The base colours of one theme. These are CozyMarket's six themes with the same names and values, so the two plugins
/// match. <see cref="Theme.Apply"/> turns a palette into every colour CozyHomeFinder draws (rules, rows, the map print,
/// the seal and the cycle bar), so a theme changes the whole window at once.
/// </summary>
public sealed record Palette(
    string Name, string Blurb,
    Vector4 Base, Vector4 Rail, Vector4 Surface, Vector4 Raised, Vector4 Line,
    Vector4 Text, Vector4 Muted, Vector4 Faint,
    Vector4 Accent, Vector4 AccentInk, Vector4 Secondary,
    Vector4 Live, Vector4 Warn,
    Vector4 GlowA, Vector4 GlowB, Vector4 GlowC, bool Steam = false)
{
    private static Vector4 Hex(uint rgb, float a = 1f) => Theme.Hex(rgb, a);

    public static readonly Palette Nyx = new("Nyx", "Midnight ink, moonlight silver and a lotus-pink accent",
        Base: Hex(0x0D0E16), Rail: Hex(0x10121C), Surface: Hex(0x161925, 0.80f), Raised: Hex(0x1F2335), Line: Hex(0x2C3149),
        Text: Hex(0xECEAF4), Muted: Hex(0x9D9BB4), Faint: Hex(0x676581),
        Accent: Hex(0xF08DBA), AccentInk: Hex(0x2A0E1E), Secondary: Hex(0xC9D1EE),
        Live: Hex(0x72D8D9), Warn: Hex(0xEDBE6C),
        GlowA: Hex(0xF08DBA), GlowB: Hex(0x7B68EE), GlowC: Hex(0x5E86E8));

    public static readonly Palette Aurum = new("Aurum", "Warm black with champagne gold",
        Base: Hex(0x0B0A08), Rail: Hex(0x0F0D0A), Surface: Hex(0x16130E, 0.82f), Raised: Hex(0x211C14), Line: Hex(0x3A3223),
        Text: Hex(0xF3EDDF), Muted: Hex(0xAFA58E), Faint: Hex(0x726A58),
        Accent: Hex(0xDDB66C), AccentInk: Hex(0x1F1606), Secondary: Hex(0xEADBB8),
        Live: Hex(0x8FD6B8), Warn: Hex(0xF0B862),
        GlowA: Hex(0xDDB66C), GlowB: Hex(0xB86B3A), GlowC: Hex(0x8C7A4E));

    public static readonly Palette Plum = new("Plum", "Deep plum and hot pink",
        Base: Hex(0x0F0910), Rail: Hex(0x130B14), Surface: Hex(0x1B111B, 0.82f), Raised: Hex(0x281826), Line: Hex(0x3D2539),
        Text: Hex(0xF7EBF5), Muted: Hex(0xAD95AA), Faint: Hex(0x75606F),
        Accent: Hex(0xFF5CB1), AccentInk: Hex(0x26061A), Secondary: Hex(0xEDBDDD),
        Live: Hex(0x7FDCC4), Warn: Hex(0xF2C06E),
        GlowA: Hex(0xFF5CB1), GlowB: Hex(0x9A4DFF), GlowC: Hex(0xFF8A6B));

    public static readonly Palette Aether = new("Aether", "Near-black with aetheryte cyan",
        Base: Hex(0x06090B), Rail: Hex(0x090D10), Surface: Hex(0x0E1418, 0.82f), Raised: Hex(0x16212A), Line: Hex(0x22323B),
        Text: Hex(0xE4F5F7), Muted: Hex(0x8AA5AC), Faint: Hex(0x56707A),
        Accent: Hex(0x3FDFE6), AccentInk: Hex(0x021719), Secondary: Hex(0xA6E8EE),
        Live: Hex(0x6FE3B4), Warn: Hex(0xF2C36B),
        GlowA: Hex(0x2BD3DC), GlowB: Hex(0x1C78A6), GlowC: Hex(0x34E0B6));

    /// <summary>
    /// Espresso browns, cream and caramel. CozyHomeFinder keeps its own hand-tuned espresso set (the Ledger &amp; Seal
    /// mockup) rather than deriving it, so <see cref="Theme.Apply"/> special-cases it; these values are CozyMarket's
    /// and only feed the few colours the hand-tuned set leaves out.
    /// </summary>
    public static readonly Palette Espresso = new("Espresso", "Espresso browns, cream and caramel",
        Base: Hex(0x1A130E), Rail: Hex(0x1E1610), Surface: Hex(0x271D15, 0.84f), Raised: Hex(0x33261B), Line: Hex(0x4A3827),
        Text: Hex(0xF2E6D2), Muted: Hex(0xBDA78A), Faint: Hex(0x85715B),
        Accent: Hex(0xD9A066), AccentInk: Hex(0x26170A), Secondary: Hex(0xE8D4B2),
        Live: Hex(0xA8C99A), Warn: Hex(0xE8B85C),
        GlowA: Hex(0xD9A066), GlowB: Hex(0x8C5A36), GlowC: Hex(0xF2E6D2), Steam: true);

    public static readonly Palette Miku = new("Miku", "Deep teal with Miku's hair-tie pink",
        Base: Hex(0x0B3436), Rail: Hex(0x0D3A3C), Surface: Hex(0x114446, 0.82f), Raised: Hex(0x175154), Line: Hex(0x246A6B),
        Text: Hex(0xEAFBF9), Muted: Hex(0xA3D3CF), Faint: Hex(0x6AA19D),
        Accent: Hex(0xFF6EB4), AccentInk: Hex(0x2E0717), Secondary: Hex(0x39C5BB),
        Live: Hex(0xA6F0C2), Warn: Hex(0xF5C96A),
        GlowA: Hex(0x39C5BB), GlowB: Hex(0xE12885), GlowC: Hex(0x86CECB));

    public static readonly Palette[] All = [Espresso, Nyx, Aurum, Plum, Aether, Miku];

    public static Palette Find(string name) => All.FirstOrDefault(p => p.Name == name) ?? Espresso;
}
