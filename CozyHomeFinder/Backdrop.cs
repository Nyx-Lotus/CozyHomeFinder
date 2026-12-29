using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// What's behind everything: the glows that drift slowly and the small specks, the see-through panels on top of them, and the
/// open tab that's joined to its page. Only the glows fade, everything else is one even colour. A flat theme has none of the light.
/// </summary>
internal static class Backdrop
{
    private static Palette P => Chassis.P;
    private static float S => ImGuiHelpers.GlobalScale;
    private static float Time => Chassis.Reduce ? 0 : (float)(ImGui.GetTime() % 100000);
    private static uint C(Vector4 c, float alpha) => ImGui.GetColorU32(c with { W = alpha });
    // The window being drawn, for Glass: its panels sit in child windows, which only know their own place.
    private static Vector2 behindMin, behindMax;

    // ───────────────────────────── the window ─────────────────────────────
    // Every speck has its own path, speed, height, size, brightness and start, picked once, so they never move as a group.
    private readonly record struct Speck(float X, float Size, float Bright, float Seconds, float Start, float Drift, float Climb, float Sway, float SwaySeconds);
    private static readonly Speck[] specks = Enumerable.Range(0, 13).Select(_ => new Speck(
        Between(0.01f, 0.99f), Between(1.2f, 3.4f), Between(0.25f, 0.75f), Between(22, 64), Between(0, 1),
        Between(-70, 70), Between(260, 660), Between(4, 26), Between(5, 14))).ToArray();
    private static float Between(float a, float b) => a + (b - a) * Random.Shared.NextSingle();

    /// <summary>The window's background and edge, below its title bar.</summary>
    public static void Draw(ImDrawListPtr d, Vector2 min, Vector2 max)
    {
        var r = 8 * S; behindMin = min; behindMax = max;
        d.PushClipRect(min, max, false); // the window's own clip stops short of its edges
        d.AddRectFilled(min, max, C(P.Base, 1), r, ImDrawFlags.RoundCornersBottom);
        var inset = new Vector2(1.5f * S); // keeps the light off the rounded corners' outside
        d.PushClipRect(min + inset, max - inset, true);
        if (!P.Flat) Scene(d, min, max, false);
        d.PopClipRect();
        d.AddRect(min, max, C(Vector4.Lerp(P.Line, P.Text, 0.15f), P.Flat ? 1 : 0.55f), r, ImDrawFlags.RoundCornersBottom);
        d.PopClipRect();
    }

    /// <summary>The glows and specks. With <paramref name="soft"/> it starts from the base colour again and the specks are blurred.</summary>
    private static void Scene(ImDrawListPtr d, Vector2 min, Vector2 max, bool soft)
    {
        var size = max - min; var t = Time;
        if (soft) d.AddRectFilled(min, max, C(P.Base, 1));
        var big = Math.Max(1, MathF.Max(size.X / 860, size.Y / 600) / S); // a window dragged larger gets larger glows, not dark corners
        Glow(d, min, size, P.GlowA, 0.30f, 300 * big, 0.26f, 0.14f, 26, 0, t);
        Glow(d, min, size, P.GlowB, 0.32f, 295 * big, 0.78f, 0.30f, 32, 2.1f, t);
        Glow(d, min, size, P.GlowA, 0.18f, 260 * big, 0.54f, 0.98f, 38, 4.2f, t);
        if (!Chassis.Reduce) foreach (var speck in specks) Draw(d, min, size, speck, t, soft);
    }
    private static void Glow(ImDrawListPtr d, Vector2 origin, Vector2 size, Vector4 color, float strength, float radius, float fx, float fy, float period, float phase, float t)
    {
        var w = MathF.Tau * t / period + phase;
        var center = origin + new Vector2(size.X * (fx + 0.12f * MathF.Sin(w)), size.Y * (fy + 0.10f * MathF.Cos(w * 0.8f)));
        SoftGlow(d, center, radius * S, color, strength);
    }
    private static void Draw(ImDrawListPtr d, Vector2 origin, Vector2 size, Speck speck, float t, bool soft)
    {
        var part = t / speck.Seconds + speck.Start; part -= MathF.Floor(part);
        // Fades in quickly, dims slowly while it climbs, and is gone at the top.
        var bright = speck.Bright * (part < 0.12f ? part / 0.12f : part < 0.7f ? 1 - 0.3f * (part - 0.12f) / 0.58f : 0.7f * (1 - part) / 0.3f);
        var x = speck.X * size.X + (speck.Drift * part + speck.Sway * MathF.Sin(MathF.PI * t / speck.SwaySeconds + speck.Start * 6)) * S;
        var y = size.Y + 4 * S - speck.Climb * part * Math.Max(S, size.Y / 600);
        var at = origin + new Vector2(x, y); var color = Vector4.Lerp(P.Text, P.Accent, 0.6f); var r = speck.Size / 2 * S;
        if (soft) { SoftGlow(d, at, r + 7 * S, color, bright * 0.45f, 14); return; }
        SoftGlow(d, at, r + 5 * S, P.Accent, bright * 0.5f, 12);
        d.AddCircleFilled(at, r, C(color, bright), 10);
    }

    // Glow rings as (radius fraction, alpha fraction), from the centre (full alpha) out to nothing at the edge.
    private static readonly (float R, float A)[] rings = [(0.45f, 0.42f), (0.75f, 0.12f), (1f, 0f)];
    /// <summary>
    /// A soft round glow drawn as one gradient mesh, so each pixel is blended once. Stacking see-through circles instead would
    /// round every one of them to the game's 8-bit colours, which tints dim glows olive or red.
    /// </summary>
    private static void SoftGlow(ImDrawListPtr d, Vector2 center, float radius, Vector4 color, float alpha, int segments = 40)
    {
        if (alpha <= 0.001f || radius < 1) return;
        var uv = ImGui.GetFontTexUvWhitePixel();
        d.PrimReserve(segments * 3 + (rings.Length - 1) * segments * 6, 1 + rings.Length * segments);
        var start = d.VtxCurrentIdx; // after the reserve, which may start a new vertex block
        d.PrimWriteVtx(center, uv, C(color, alpha));
        foreach (var (reach, strength) in rings)
        {
            var col = C(color, alpha * strength);
            for (var s = 0; s < segments; s++)
            {
                var a = MathF.Tau * s / segments;
                d.PrimWriteVtx(center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (radius * reach), uv, col);
            }
        }
        for (var s = 0; s < segments; s++)
        {
            var n = (s + 1) % segments;
            d.PrimWriteIdx((ushort)start); d.PrimWriteIdx((ushort)(start + 1 + s)); d.PrimWriteIdx((ushort)(start + 1 + n));
        }
        for (var ring = 0; ring < rings.Length - 1; ring++)
        {
            var inner = start + 1 + (uint)(ring * segments); var outer = inner + (uint)segments;
            for (var s = 0; s < segments; s++)
            {
                var n = (uint)((s + 1) % segments); var i = (uint)s;
                d.PrimWriteIdx((ushort)(inner + i)); d.PrimWriteIdx((ushort)(outer + i)); d.PrimWriteIdx((ushort)(outer + n));
                d.PrimWriteIdx((ushort)(inner + i)); d.PrimWriteIdx((ushort)(outer + n)); d.PrimWriteIdx((ushort)(inner + n));
            }
        }
    }

    // ───────────────────────────── see-through panels ─────────────────────────────
    /// <summary>
    /// A see-through panel: the window's background lightly blurred, a thin wash of colour, and a light edge.
    /// The blur is our own. Dalamud's shrinks the picture to an eighth before it blurs, so even its weakest setting wipes out the
    /// specks. Everything behind a panel is drawn by <see cref="Scene"/> and only the specks are sharp, so painting it once more
    /// over itself, with soft specks, is the blurred picture.
    /// <paramref name="tab"/> is the open tab standing on the panel, if any: one line goes around both.
    /// </summary>
    public static void Glass(ImDrawListPtr d, Vector2 min, Vector2 max, TabShape? tab = null)
    {
        var r = 7 * S;
        if (P.Flat) { d.AddRectFilled(min, max, C(P.Surface, 1), r); return; }
        d.PushClipRect(min, max, true);
        Scene(d, behindMin, behindMax, true);
        d.PopClipRect();
        d.AddRectFilled(min, max, C(P.Surface, Wash), r);
        var line = C(P.Text, 0.15f); var shine = C(P.Text, 0.10f); float left = min.X + r, right = max.X - r;
        if (tab is not { } open)
        {
            d.AddRect(min, max, line, r);
            d.AddLine(new(left, min.Y + 1), new(right, min.Y + 1), shine);
            return;
        }
        // Up one side of the tab, down the other, then around the panel and back.
        var a = min + new Vector2(0.5f); var b = max - new Vector2(0.5f);
        TabPath(d, open with { Bottom = min.Y });
        d.PathArcTo(new(b.X - r, a.Y + r), r, -MathF.PI / 2, 0, 8); d.PathArcTo(b - new Vector2(r), r, 0, MathF.PI / 2, 8);
        d.PathArcTo(new(a.X + r, b.Y - r), r, MathF.PI / 2, MathF.PI, 8); d.PathArcTo(a + new Vector2(r), r, MathF.PI, MathF.PI * 1.5f, 8);
        d.PathStroke(line, ImDrawFlags.Closed, 1);
        d.AddLine(new(left, min.Y + 1), new(open.Left - TabFoot * S, min.Y + 1), shine);
        d.AddLine(new(open.Right + TabFoot * S, min.Y + 1), new(right, min.Y + 1), shine);
    }
    private const float Wash = 0.36f;
    /// <summary>What a table's heading row lays over its panel.</summary>
    public static Vector4 HeaderFill => P.HeaderBar with { W = 0.55f };

    // ───────────────────────────── the open tab ─────────────────────────────
    // It has no box of its own: it's part of the page or panel under it, and one line runs around both. At its foot the line curves
    // outward into the edge below. Both fills go row by row on whole pixels and stop where the page or panel starts: a gap or an
    // overlap there would show as a line, because the colours are see-through.
    /// <summary>Where the open tab is, on whole pixels. <c>Bottom</c> is the top of what it belongs to.</summary>
    public readonly record struct TabShape(float Left, float Right, float Top, float Bottom)
    {
        public static TabShape Of(float left, float right, float top, float bottom) => new(MathF.Round(left), MathF.Round(right), MathF.Round(top), MathF.Round(bottom));
    }
    /// <summary>How far the foot curves out on each side, and how round the top corners are, before scaling.</summary>
    private const float TabFoot = 6, TabCorner = 7;

    /// <summary>How far the tab's side is from straight in one row of pixels: above 0 it's further in (the round top corners), below 0 further out (the foot).</summary>
    private static float TabInset(TabShape tab, float y)
    {
        float r = TabCorner * S, f = TabFoot * S, down = y + 0.5f - tab.Top, up = tab.Bottom - y - 0.5f;
        return down < r ? r - MathF.Sqrt(r * r - (r - down) * (r - down)) : up < f ? MathF.Sqrt(f * f - (f - up) * (f - up)) - f : 0;
    }
    /// <summary>One row of pixels from one place to another. A pixel that's only partly covered gets part of the colour, which smooths the curves.</summary>
    private static void Row(ImDrawListPtr d, float from, float to, float y, Vector4 color)
    {
        float first = MathF.Ceiling(from), last = MathF.Floor(to);
        if (last > first) d.AddRectFilled(new(first, y), new(last, y + 1), C(color, color.W));
        if (first > from) d.AddRectFilled(new(first - 1, y), new(first, y + 1), C(color, color.W * (first - from)));
        if (to > last) d.AddRectFilled(new(last, y), new(last + 1, y + 1), C(color, color.W * (to - last)));
    }
    /// <summary>Fills a tab that stands on a <see cref="Glass"/> panel in the panel's colours. <paramref name="header"/>: a table's heading row is right under it.</summary>
    public static void FillTab(ImDrawListPtr d, TabShape tab, bool header)
    {
        Fill(P.Flat ? P.Surface : P.Surface with { W = Wash });
        if (header && !P.Flat) Fill(HeaderFill);
        void Fill(Vector4 color) { for (var y = tab.Top; y < tab.Bottom; y++) { var inset = TabInset(tab, y); Row(d, tab.Left + inset, tab.Right - inset, y, color); } }
    }
    /// <summary>A dark bar with a line along its bottom edge. The open tab is left out of both, so the window's background runs up into it.</summary>
    public static void Bar(ImDrawListPtr d, Vector2 min, Vector2 max, TabShape tab)
    {
        var color = P.Well; var line = tab.Bottom + 0.5f;
        d.AddRectFilled(min, new(max.X, tab.Top), C(color, color.W));
        for (var y = tab.Top; y < tab.Bottom; y++) { var inset = TabInset(tab, y); Row(d, min.X, tab.Left + inset, y, color); Row(d, tab.Right - inset, max.X, y, color); }
        d.PathLineTo(new(min.X, line)); TabPath(d, tab); d.PathLineTo(new(max.X, line)); d.PathStroke(C(P.Line, 1), ImDrawFlags.None, 1);
    }
    /// <summary>Adds the tab's outline to the line being drawn, from the foot at its left to the one at its right.</summary>
    private static void TabPath(ImDrawListPtr d, TabShape tab)
    {
        float r = TabCorner * S, f = TabFoot * S, left = tab.Left + 0.5f, right = tab.Right - 0.5f, top = tab.Top + 0.5f, bottom = tab.Bottom + 0.5f; // pixel centres, so the line is crisp
        d.PathArcTo(new(left - f, bottom - f), f, MathF.PI / 2, 0, 8); d.PathArcTo(new(left + r, top + r), r, MathF.PI, MathF.PI * 1.5f, 8);
        d.PathArcTo(new(right - r, top + r), r, MathF.PI * 1.5f, MathF.PI * 2, 8); d.PathArcTo(new(right + f, bottom - f), f, MathF.PI, MathF.PI / 2, 8);
    }
}
