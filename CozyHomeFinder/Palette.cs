using System.Numerics;

namespace CozyHomeFinder;

/// <summary>
/// The colours of one theme. Every control takes its states (hover, pressed, disabled) from these, so a theme changes
/// everything at once. <see cref="GlowA"/> and <see cref="GlowB"/> are the lights that drift behind the window, and the two
/// colours of its dot in Settings. A <see cref="Flat"/> theme is only plain areas of colour: no glows, specks, see-through
/// tables or outlines.
/// </summary>
internal sealed record Palette(
    string Name,
    Vector4 Base, Vector4 Rail, Vector4 Surface, Vector4 Raised, Vector4 Line,
    Vector4 Text, Vector4 Muted,
    Vector4 Accent, Vector4 AccentInk, Vector4 Secondary,
    Vector4 Live, Vector4 Warn, Vector4 Danger,
    Vector4 GlowA, Vector4 GlowB,
    bool Flat = false)
{
    private static Vector4 Mix(Vector4 a, Vector4 b, float much) => Vector4.Lerp(a, b, much);
    private static Vector4 Hex(uint rgb) => new(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1);

    /// <summary>The strip with the pages, and other sunken parts: darker than the page.</summary>
    public Vector4 Well => Mix(Base, new(0, 0, 0, 1), 0.35f) with { W = 0.8f };
    /// <summary>Plain buttons.</summary>
    public Vector4 Field => Mix(Line, Raised, 0.7f);
    /// <summary>The chosen one in a row of choices.</summary>
    public Vector4 Chosen => Mix(Field, Text, 0.1f);
    /// <summary>The bar along the top of tables and boxes, and the line under it: the plain line colour with a little accent.</summary>
    public Vector4 HeaderBar => Flat ? Surface : Mix(Base, Surface, 0.38f);
    public Vector4 HeaderLine => Flat ? Line : Mix(Line, Accent, 0.26f);
    /// <summary>The row under the mouse: one even colour, only slightly see-through. A fainter one would let the glows through and look like a gradient.</summary>
    public Vector4 RowHover => Mix(Surface, Accent, PinkOnTeal ? 0.24f : 0.17f) with { W = 0.8f };

    /// <summary>The picked row: even too, and strong enough to find at a glance.</summary>
    public Vector4 RowPicked => Mix(Surface, Accent, PinkOnTeal ? 0.62f : 0.46f) with { W = 0.8f };

    /// <summary>Grey text right on the window's background, without a panel: a little lighter, because the glows are brightest there.</summary>
    public Vector4 PageMuted => Mix(Muted, Text, 0.25f);

    // Miku's pink, red and teal are hard to read as small text on teal, so there such text is white or lighter, and links are small buttons.
    public bool PinkOnTeal => Name == "Miku";
    public Vector4 AccentText => PinkOnTeal ? Text : Accent;
    public Vector4 DangerText => PinkOnTeal ? Mix(Danger, Vector4.One, 0.5f) : Danger;
    /// <summary>The colour to write something in, for one of this theme's colours.</summary>
    public Vector4 Ink(Vector4 color) => color == Accent ? AccentText : color == Danger ? DangerText : PinkOnTeal && color == Secondary ? Mix(Secondary, Text, 0.4f) : color;

    /// <summary>Midnight blue, moonlight silver and a lotus-pink accent.</summary>
    public static readonly Palette Nyx = new("Nyx",
        Base: Hex(0x0A0B19), Rail: Hex(0x10121C), Surface: Hex(0x10162B), Raised: Hex(0x171E3D), Line: Hex(0x212A54),
        Text: Hex(0xECEAF4), Muted: Hex(0x9794BB),
        Accent: Hex(0xFF62A9), AccentInk: Hex(0x2A0E1E), Secondary: Hex(0xC9D1EE),
        Live: Hex(0x72D8D9), Warn: Hex(0xEDBE6C), Danger: Hex(0xF07A7A),
        GlowA: Hex(0xFF62A9), GlowB: Hex(0x573BFF));

    /// <summary>Warm black with champagne gold, for a jewellery-case feel.</summary>
    public static readonly Palette Aurum = new("Aurum",
        Base: Hex(0x0B0A08), Rail: Hex(0x0F0D0A), Surface: Hex(0x16130E), Raised: Hex(0x211C14), Line: Hex(0x3A3223),
        Text: Hex(0xF3EDDF), Muted: Hex(0xAFA58E),
        Accent: Hex(0xDDB66C), AccentInk: Hex(0x1F1606), Secondary: Hex(0xEADBB8),
        Live: Hex(0x8FD6B8), Warn: Hex(0xF0B862), Danger: Hex(0xE98068),
        GlowA: Hex(0xDDB66C), GlowB: Hex(0xB86B3A));

    /// <summary>Plum and hot pink.</summary>
    public static readonly Palette Plum = new("Plum",
        Base: Hex(0x0F0811), Rail: Hex(0x130B14), Surface: Hex(0x1C101C), Raised: Hex(0x291727), Line: Hex(0x3F233A),
        Text: Hex(0xF7EBF5), Muted: Hex(0xAE94AB),
        Accent: Hex(0xFF54AD), AccentInk: Hex(0x26061A), Secondary: Hex(0xEDBDDD),
        Live: Hex(0x7FDCC4), Warn: Hex(0xF2C06E), Danger: Hex(0xFF7B86),
        GlowA: Hex(0xFF54AD), GlowB: Hex(0x9645FF));

    /// <summary>Near-black with aetheryte cyan.</summary>
    public static readonly Palette Aether = new("Aether",
        Base: Hex(0x06090B), Rail: Hex(0x090D10), Surface: Hex(0x0E1418), Raised: Hex(0x16212A), Line: Hex(0x22323B),
        Text: Hex(0xE4F5F7), Muted: Hex(0x8AA5AC),
        Accent: Hex(0x3FDFE6), AccentInk: Hex(0x021719), Secondary: Hex(0xA6E8EE),
        Live: Hex(0x6FE3B4), Warn: Hex(0xF2C36B), Danger: Hex(0xF2747C),
        GlowA: Hex(0x2BD3DC), GlowB: Hex(0x1C78A6));

    /// <summary>Warm near-black with one orange accent, and flat.</summary>
    public static readonly Palette Charcoal = new("Charcoal",
        Base: Hex(0x171514), Rail: Hex(0x1B1918), Surface: Hex(0x211E1C), Raised: Hex(0x2D2927), Line: Hex(0x393431),
        Text: Hex(0xF4F1EE), Muted: Hex(0xA89F99),
        Accent: Hex(0xFF9A45), AccentInk: Hex(0x2A1400), Secondary: Hex(0xE6D8CC),
        Live: Hex(0x62D6A0), Warn: Hex(0xF2C14E), Danger: Hex(0xF5806E),
        GlowA: Hex(0xFF9A45), GlowB: Hex(0x4A4340),
        Flat: true);

    /// <summary>
    /// Miku: a deep teal base built on her teal (#39C5BB, hue 175°) with her hair-tie pink as the accent: buttons, selection
    /// and switches pink, the rest teal, and both glowing behind the window.
    /// The pink is #E12885 brightened to #FF6EB4 so it reads on the dark teal (5.2:1 on the base).
    /// </summary>
    public static readonly Palette Miku = new("Miku",
        Base: Hex(0x0B3436), Rail: Hex(0x0D3A3C), Surface: Hex(0x114446), Raised: Hex(0x175154), Line: Hex(0x246A6B),
        Text: Hex(0xEAFBF9), Muted: Hex(0xA3D3CF),
        Accent: Hex(0xFF6EB4), AccentInk: Hex(0x2E0717), Secondary: Hex(0x39C5BB),
        Live: Hex(0xA6F0C2), Warn: Hex(0xF5C96A), Danger: Hex(0xFF7A5C),
        GlowA: Hex(0x39C5BB), GlowB: Hex(0xE12885));

    public static readonly Palette[] All = [Nyx, Aurum, Plum, Aether, Charcoal, Miku];

    private static (string Name, bool Plain, Palette Palette) last = ("", false, Nyx);
    /// <summary>The theme with this name, which is how the settings file keeps it. <paramref name="plain"/> makes any theme a <see cref="Flat"/> one.</summary>
    public static Palette Find(string name, bool plain)
    {
        if (last.Name == name && last.Plain == plain) return last.Palette;
        var found = All.FirstOrDefault(x => x.Name == name) ?? Nyx;
        last = (name, plain, plain ? found with { Flat = true } : found);
        return last.Palette;
    }
}
