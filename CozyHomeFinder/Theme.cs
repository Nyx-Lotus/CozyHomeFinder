using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>Sets ImGui's own colours and sizes for one frame, so its inputs, lists and pop-ups match what <see cref="Chassis"/> draws.</summary>
internal sealed class Theme : IDisposable
{
    public static Vector4 Accent => Chassis.P.Accent;
    public static Vector4 Muted => Chassis.P.Muted;
    public static Vector4 Live => Chassis.P.Live;
    public static Vector4 Warn => Chassis.P.Warn;
    public static Vector4 Danger => Chassis.P.Danger;
    /// <summary>The red to write in with ImGui's own text. <see cref="Chassis.DrawText"/> picks it by itself.</summary>
    public static Vector4 DangerText => Chassis.P.DangerText;
    public static Vector4 Text => Chassis.P.Text;
    private int colors, variables;

    public Theme(Palette palette, bool reduceMotion)
    {
        Chassis.BeginFrame(palette, reduceMotion);
        foreach (var (key, color) in Chassis.StyleColors()) { ImGui.PushStyleColor(key, color); colors++; }
        var scale = ImGuiHelpers.GlobalScale;
        Var(ImGuiStyleVar.WindowPadding, new Vector2(14, 12) * scale);
        Var(ImGuiStyleVar.FramePadding, new Vector2(7, 4) * scale);
        Var(ImGuiStyleVar.ItemSpacing, new Vector2(7, 6) * scale);
        Var(ImGuiStyleVar.CellPadding, new Vector2(7, 0) * scale);
        Var(ImGuiStyleVar.ScrollbarSize, 11 * scale);
        Var(ImGuiStyleVar.WindowRounding, 8 * scale);
        Var(ImGuiStyleVar.ChildRounding, 7 * scale);
        Var(ImGuiStyleVar.FrameRounding, 6 * scale);
        Var(ImGuiStyleVar.PopupRounding, 7 * scale);
        Var(ImGuiStyleVar.ScrollbarRounding, 6 * scale);
        Var(ImGuiStyleVar.GrabRounding, 5 * scale);
        Var(ImGuiStyleVar.FrameBorderSize, 1); // outlines on inputs
        Var(ImGuiStyleVar.PopupBorderSize, 1);
        Var(ImGuiStyleVar.WindowBorderSize, 1);
    }
    private void Var(ImGuiStyleVar key, Vector2 value) { ImGui.PushStyleVar(key, value); variables++; }
    private void Var(ImGuiStyleVar key, float value) { ImGui.PushStyleVar(key, value); variables++; }
    public void Dispose() { ImGui.PopStyleVar(variables); ImGui.PopStyleColor(colors); }
}
