using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// CozyMarket's polish, ported: the ambient backdrop (drifting glows, Espresso's steam, motes, vignette), glass card
/// surfaces with a top sheen, hairlines with a travelling light, eased hover/press states, the hover sheen on buttons,
/// pill toggles and the breathing status dot. Colours come from the active <see cref="Palette"/>; all motion stops when
/// Reduce motion is on.
/// </summary>
public static class Effects
{
    /// <summary>On for the effects versions of the themes, off for the plain ones (the flat Ledger look).</summary>
    public static bool Enabled { get; set; } = true;
    public static bool ReduceMotion { get; set; }
    /// <summary>Draw every theme's glows as one smooth gradient mesh (Espresso always does).</summary>
    public static bool SmoothGlows { get; set; }

    private static Palette P => Theme.Current;
    private static float S => ImGuiHelpers.GlobalScale;
    private static uint C(Vector4 c, float alpha = 1f) => ImGui.GetColorU32(c with { W = c.W * alpha });
    public static float Time => ReduceMotion ? 0f : (float)(ImGui.GetTime() % 100000);
    private static float Frac(float v) => v - MathF.Floor(v);

    // ───────────── eased hover / press / toggle states, keyed by ImGui ID ─────────────

    public sealed class State { public float Hover, Press, Toggle; public bool Init, WasHovered; public double SheenAt; public int Frame; }
    private static readonly Dictionary<uint, State> States = new();

    public static State Animate(uint id, bool hovered, bool? on = null, bool pressed = false)
    {
        if (!States.TryGetValue(id, out var s)) States[id] = s = new State();
        if (!s.Init) { s.Toggle = on == true ? 1 : 0; s.Init = true; }
        if (hovered && !s.WasHovered) s.SheenAt = ImGui.GetTime();
        s.WasHovered = hovered;
        s.Frame = ImGui.GetFrameCount();
        var k = ReduceMotion ? 1 : 1 - MathF.Exp(-16 * Math.Min(ImGui.GetIO().DeltaTime, 0.1f));
        s.Hover += ((hovered ? 1 : 0) - s.Hover) * k;
        s.Press += ((pressed ? 1 : 0) - s.Press) * k;
        if (on is { } v) s.Toggle += ((v ? 1 : 0) - s.Toggle) * k;
        var frame = ImGui.GetFrameCount();
        if (frame % 600 == 0)
            foreach (var old in States.Where(x => frame - x.Value.Frame > 600).Select(x => x.Key).ToArray()) States.Remove(old);
        return s;
    }

    // ───────────── backdrop ─────────────

    /// <summary>Ambient light behind a whole window: three slow drifting glows (steam wisps for Espresso), a vignette at
    /// the top and bottom, and faint motes. Draw first, on the window's own draw list, beneath every card.</summary>
    public static void Backdrop(Vector2 min, Vector2 max, float rounding)
    {
        var d = ImGui.GetWindowDrawList();
        var size = max - min;
        d.PushClipRect(min, max, false);
        d.AddRectFilled(min, max, C(Theme.Base), rounding);
        var t = Time;
        var reach = MathF.Max(size.X, size.Y);
        var k = P.Steam ? 1.25f : SmoothGlows ? 1.6f : 1f;
        Glow(d, min, size, reach * 0.55f, P.GlowA, 0.13f * k, 0.30f, 0.25f, t, 26, 0.0f);
        Glow(d, min, size, reach * 0.50f, P.GlowB, 0.10f * k, 0.78f, 0.62f, t, 32, 2.1f);
        Glow(d, min, size, reach * 0.42f, P.GlowC, 0.08f * k, 0.55f, 0.95f, t, 38, 4.2f);
        if (P.Steam) Steam(d, min, size, t);
        // Vignette keeps text contrast at the edges.
        var clear = C(Theme.Base, 0f);
        var edge = C(Theme.Base, 0.75f);
        var band = 90 * S;
        d.AddRectFilledMultiColor(min, new Vector2(max.X, min.Y + band), edge, edge, clear, clear);
        d.AddRectFilledMultiColor(new Vector2(min.X, max.Y - band), max, clear, clear, edge, edge);
        Motes(d, min, size, t);
        d.PopClipRect();
    }

    private static void Glow(ImDrawListPtr d, Vector2 origin, Vector2 size, float radius, Vector4 color, float strength, float fx, float fy, float t, float period, float phase)
    {
        var w = MathF.Tau * t / period + phase;
        var center = origin + new Vector2(size.X * (fx + 0.12f * MathF.Sin(w)), size.Y * (fy + 0.10f * MathF.Cos(w * 0.8f)));
        if (P.Steam || SmoothGlows) { SoftGlow(d, center, radius, color, strength * 0.8f); return; }
        const int layers = 24;
        for (var i = 0; i < layers; i++)
        {
            var f = 1 - i / (float)layers;
            d.AddCircleFilled(center, radius * f, C(color, strength / layers * (0.6f + 0.4f * (1 - f))), 48);
        }
    }

    // Glow rings as (radius fraction, alpha fraction), from the centre (full alpha) out to nothing at the edge.
    private static readonly (float R, float A)[] GlowRings = [(0.45f, 0.42f), (0.75f, 0.12f), (1f, 0f)];

    /// <summary>A soft radial glow drawn as one gradient mesh, so each pixel is blended once (stacked translucent circles
    /// round per channel in the game's 8-bit target and tint dim glows olive or red).</summary>
    private static void SoftGlow(ImDrawListPtr d, Vector2 center, float radius, Vector4 color, float alpha, int segments = 40)
    {
        if (alpha <= 0.001f || radius < 1) return;
        var uv = ImGui.GetFontTexUvWhitePixel();
        var rings = GlowRings.Length;
        d.PrimReserve(segments * 3 + (rings - 1) * segments * 6, 1 + rings * segments);
        var start = d.VtxCurrentIdx;
        d.PrimWriteVtx(center, uv, C(color, alpha));
        for (var ring = 0; ring < rings; ring++)
        {
            var col = C(color, alpha * GlowRings[ring].A);
            var r = radius * GlowRings[ring].R;
            for (var s = 0; s < segments; s++)
            {
                var a = MathF.Tau * s / segments;
                d.PrimWriteVtx(center + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r, uv, col);
            }
        }
        for (var s = 0; s < segments; s++)
        {
            var n = (s + 1) % segments;
            d.PrimWriteIdx((ushort)start); d.PrimWriteIdx((ushort)(start + 1 + s)); d.PrimWriteIdx((ushort)(start + 1 + n));
        }
        for (var ring = 0; ring < rings - 1; ring++)
        {
            var inner = start + 1 + (uint)(ring * segments);
            var outer = inner + (uint)segments;
            for (var s = 0; s < segments; s++)
            {
                var n = (uint)((s + 1) % segments);
                var i = (uint)s;
                d.PrimWriteIdx((ushort)(inner + i)); d.PrimWriteIdx((ushort)(outer + i)); d.PrimWriteIdx((ushort)(outer + n));
                d.PrimWriteIdx((ushort)(inner + i)); d.PrimWriteIdx((ushort)(outer + n)); d.PrimWriteIdx((ushort)(inner + n));
            }
        }
    }

    /// <summary>Espresso's café backdrop: soft cream wisps rising from the bottom, swaying and fading like steam off a cup.</summary>
    private static void Steam(ImDrawListPtr d, Vector2 origin, Vector2 size, float t)
    {
        var span = size.Y * 1.15f;
        for (var i = 0; i < 9; i++)
        {
            var seed = i * 57.31f;
            var life = (Frac(MathF.Sin(seed) * 311.7f) * size.Y + t * (10 + i % 4 * 3) * S) % span;
            var p = life / span;
            var fade = MathF.Pow(MathF.Sin(MathF.PI * Math.Clamp(p, 0, 1)), 1.5f);
            var x = Frac(MathF.Cos(seed) * 733.1f) * size.X + MathF.Sin(t * 0.25f + seed) * 40 * S + MathF.Sin(p * 6 + seed) * 25 * S;
            var radius = (55 + i % 3 * 25) * S * (0.7f + 0.6f * p);
            SoftGlow(d, origin + new Vector2(x, size.Y * 1.05f - life), radius, P.Text, 0.07f * fade);
        }
    }

    private static void Motes(ImDrawListPtr d, Vector2 origin, Vector2 size, float t)
    {
        for (var i = 0; i < (P.Steam ? 14 : 26); i++)
        {
            var seed = i * 92.37f;
            var x = (Frac(MathF.Sin(seed) * 437.58f) * size.X + t * (4 + i % 5) * S) % size.X;
            var y = size.Y - ((Frac(MathF.Cos(seed) * 913.13f) * size.Y + t * (6 + i % 7) * S) % size.Y);
            var twinkle = 0.18f + 0.22f * (0.5f + 0.5f * MathF.Sin(t * (0.6f + i % 4 * 0.3f) + seed));
            d.AddCircleFilled(origin + new Vector2(x, y), (0.9f + i % 3 * 0.45f) * S, C(i % 3 == 0 ? P.Accent : P.Secondary, twinkle), 8);
        }
    }

    // ───────────── surfaces ─────────────

    /// <summary>A glass card: the theme's translucent surface, light catching the top edge and fading down, a fine rim.</summary>
    /// <param name="clipToParent">Keep the panel inside what the current window shows. Cards drawn inside a scrolling
    /// region need this, or the parts scrolled out of view paint over whatever is outside it.</param>
    public static void Panel(Vector2 min, Vector2 max, float rounding, bool clipToParent = false)
    {
        var d = ImGui.GetWindowDrawList();
        d.PushClipRect(min, max, clipToParent);
        d.AddRectFilled(min, max, C(Theme.Surface), rounding);
        var gleam = P.Secondary;
        d.AddRectFilledMultiColor(min + new Vector2(rounding * 0.5f, 1), new Vector2(max.X - rounding * 0.5f, min.Y + 26 * S),
            C(gleam, 0.045f), C(gleam, 0.045f), C(gleam, 0), C(gleam, 0));
        d.AddRect(min, max, C(Theme.Line, 0.85f), rounding);
        d.AddLine(min + new Vector2(rounding, 0.5f), new Vector2(max.X - rounding, min.Y + 0.5f), C(gleam, 0.10f));
        d.PopClipRect();
    }

    /// <summary>A hairline that fades in from both ends, with a light travelling along it.</summary>
    public static void LightLine(Vector2 a, Vector2 b, float alpha = 1, float speed = 0.12f)
    {
        var d = ImGui.GetWindowDrawList();
        var faded = C(Theme.Line, 0);
        var line = C(Theme.Line, alpha);
        var mid = a + (b - a) * 0.35f;
        d.AddRectFilledMultiColor(a, new Vector2(mid.X, b.Y + 1), faded, line, line, faded);
        d.AddRectFilledMultiColor(new Vector2(mid.X, a.Y), b + new Vector2(0, 1), line, faded, faded, line);
        if (ReduceMotion) return;
        var phase = Frac(Time * speed);
        var x = a.X + (b.X - a.X) * phase;
        var w = 60 * S;
        var glow = C(Theme.Accent, 0.65f * alpha);
        var clear = C(Theme.Accent, 0);
        d.AddRectFilledMultiColor(new Vector2(x - w, a.Y), new Vector2(x, b.Y + 1), clear, glow, glow, clear);
        d.AddRectFilledMultiColor(new Vector2(x, a.Y), new Vector2(x + w, b.Y + 1), glow, clear, clear, glow);
    }

    /// <summary>Breathing status dot.</summary>
    public static void Pulse(Vector2 center, Vector4 color, float radius = 4)
    {
        var d = ImGui.GetWindowDrawList();
        var wave = ReduceMotion ? 0.5f : 0.5f + 0.5f * MathF.Sin(Time * 2.4f);
        d.AddCircleFilled(center, (radius + 4 * wave) * S, C(color, 0.22f * (1 - wave)), 20);
        d.AddCircleFilled(center, radius * S, C(color), 16);
    }

    // ───────────── button finish ─────────────

    /// <summary>
    /// The primary-button finish over an item rect: an accent halo while hovered, a gloss across the top, a white sheen
    /// that sweeps across once each time the pointer arrives, and a press tint. Returns the fill colour to use.
    /// </summary>
    public static Vector4 PrimaryFinish(State s, Vector2 min, Vector2 max, float rounding, bool hovered)
    {
        var d = ImGui.GetWindowDrawList();
        var fill = Vector4.Lerp(Theme.Accent, Vector4.Lerp(Theme.Accent, Vector4.One, 0.18f), s.Hover);
        fill = Vector4.Lerp(fill, Theme.Ink, 0.15f * s.Press);
        if (!ReduceMotion && s.Hover > 0.01f)
            d.AddRectFilled(min - new Vector2(3) * S, max + new Vector2(3) * S, C(Theme.Accent, 0.16f * s.Hover), rounding + 3 * S);
        d.AddRectFilled(min, max, C(fill), rounding);
        d.AddRectFilledMultiColor(min + new Vector2(rounding * 0.6f, 1), new Vector2(max.X - rounding * 0.6f, min.Y + (max.Y - min.Y) * 0.45f),
            C(Vector4.One, 0.16f), C(Vector4.One, 0.16f), C(Vector4.One, 0), C(Vector4.One, 0));
        var phase = (float)((ImGui.GetTime() - s.SheenAt) / 0.6);
        if (!ReduceMotion && hovered && phase is > 0 and < 1)
        {
            var x = min.X + (max.X - min.X + 60 * S) * phase - 30 * S;
            d.PushClipRect(min + new Vector2(4, 2) * S, max - new Vector2(4, 2) * S, true);
            var clear = C(Vector4.One, 0);
            var gleam = C(Vector4.One, 0.22f);
            d.AddRectFilledMultiColor(new Vector2(x - 22 * S, min.Y), new Vector2(x, max.Y), clear, gleam, gleam, clear);
            d.AddRectFilledMultiColor(new Vector2(x, min.Y), new Vector2(x + 22 * S, max.Y), gleam, clear, clear, gleam);
            d.PopClipRect();
        }
        return fill;
    }

    // ───────────── controls ─────────────

    /// <summary>CozyMarket's pill toggle: a track that fills with the accent and a knob that slides across.</summary>
    public static bool Toggle(string label, ref bool value)
    {
        var text = label.Contains("##") ? label[..label.IndexOf("##", StringComparison.Ordinal)] : label;
        var id = ImGui.GetID(label);
        var origin = ImGui.GetCursorScreenPos();
        var measured = text.Length == 0 ? Vector2.Zero : ImGui.CalcTextSize(text);
        var height = Math.Max(26 * S, measured.Y + 4 * S);
        var width = 42 * S + (text.Length > 0 ? 12 * S + measured.X : 0);
        var changed = ImGui.InvisibleButton(label, new Vector2(width, height));
        if (changed) value = !value;
        var s = Animate(id, ImGui.IsItemHovered(), value);
        var d = ImGui.GetWindowDrawList();
        var min = origin + new Vector2(0, (height - 20 * S) / 2);
        var max = min + new Vector2(38, 20) * S;
        d.AddRectFilled(min, max, C(Vector4.Lerp(Theme.RowSelected, Theme.Accent, s.Toggle)), 10 * S);
        d.AddRect(min, max, C(Vector4.Lerp(Theme.Line, Theme.Accent, Math.Max(s.Toggle, 0.4f * s.Hover))), 10 * S);
        var knob = min + new Vector2((10 + 18 * s.Toggle) * S, 10 * S);
        if (!ReduceMotion && s.Toggle > 0.5f) d.AddCircleFilled(knob, 10 * S, C(Theme.Accent, 0.25f), 24);
        d.AddCircleFilled(knob, 7 * S, C(Vector4.Lerp(Theme.Muted, s.Toggle > 0.5f ? Theme.Ink : Theme.Text, Math.Max(s.Toggle, 0.5f))), 24);
        if (ImGui.IsItemHovered()) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (text.Length > 0)
            d.AddText(new Vector2(origin.X + 50 * S, origin.Y + (height - measured.Y) / 2), C(Theme.Text), text);
        return changed;
    }
}
