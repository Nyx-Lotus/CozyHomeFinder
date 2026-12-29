using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace CozyHomeFinder;

/// <summary>
/// The tables on the pages: a see-through panel, a heading row that stays in place, and rows of one fixed height with everything in
/// them centred on it. Rows out of view are left empty, which keeps long lists cheap to draw.
/// </summary>
internal static class Tables
{
    public const float RowHeight = 28, PartHeight = 22;
    /// <summary>Which column a table is sorted by. Clicking a heading changes it.</summary>
    public sealed class Sorting { public int Column; public bool Ascending = true; }
    private static float S => ImGuiHelpers.GlobalScale;
    private static float top, height; // of the row being drawn
    private static int row;           // the same item can show up in several rows, so they're told apart by number

    /// <summary>
    /// Starts a table on its own panel, joined to <paramref name="tab"/> if that stands on it. A column with a width of 0 takes what's
    /// left. End it with <see cref="End"/> when this is true.
    /// </summary>
    public static bool Begin(string id, Vector2 size, Backdrop.TabShape? tab, params (string Name, float Width, bool Right)[] columns) => Begin(id, size, tab, null, columns);
    /// <summary>The same, with headings that sort when they're clicked.</summary>
    public static bool Begin(string id, Vector2 size, Backdrop.TabShape? tab, Sorting? sort, params (string Name, float Width, bool Right)[] columns)
    {
        var min = ImGui.GetCursorScreenPos(); Backdrop.Glass(ImGui.GetWindowDrawList(), min, min + size, tab);
        return Start(id, size, 7 * S, columns, sort);
    }
    /// <summary>The same inside a panel that's already drawn, from one side of it to the other.</summary>
    public static bool BeginInside(string id, Vector2 size, params (string Name, float Width, bool Right)[] columns) => Start(id, size, 0, columns);

    private static bool Start(string id, Vector2 size, float corner, (string Name, float Width, bool Right)[] columns, Sorting? sort = null)
    {
        var d = ImGui.GetWindowDrawList(); var min = ImGui.GetCursorScreenPos(); var max = min + size; var head = RowHeight * S;
        // The heading's background is drawn here instead of by the table, so it can have round corners.
        d.AddRectFilled(min + new Vector2(1, 0), new(max.X - 1, min.Y + head), ImGui.GetColorU32(Backdrop.HeaderFill), corner, corner > 0 ? ImDrawFlags.RoundCornersTop : ImDrawFlags.RoundCornersNone);
        ImGui.SetCursorScreenPos(min + Vector2.One);
        if (!ImGui.BeginTable(id, columns.Length, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.PadOuterX | ImGuiTableFlags.NoSavedSettings, size - new Vector2(2))) return false;
        foreach (var (name, width, _) in columns)
            ImGui.TableSetupColumn(name.Length > 0 ? name : "##end", width > 0 ? ImGuiTableColumnFlags.WidthFixed : ImGuiTableColumnFlags.WidthStretch, width > 0 ? width * S : 1);
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableNextRow(ImGuiTableRowFlags.Headers, head); top = ImGui.GetCursorScreenPos().Y; height = head; row = 0;
        for (var i = 0; i < columns.Length; i++)
        {
            var (name, _, right) = columns[i];
            ImGui.TableNextColumn(); top = ImGui.GetCursorScreenPos().Y;
            if (sort != null && name.Length > 0) SortHeading(i, name, right, sort); else Text(name, Chassis.P.Muted, right);
        }
        return true;
    }
    /// <summary>A heading to click. The column it's sorted by has an arrow, on the side where there's room for it.</summary>
    private static void SortHeading(int column, string name, bool right, Sorting sort)
    {
        var at = ImGui.GetCursorScreenPos(); var room = ImGui.GetContentRegionAvail().X; var d = ImGui.GetWindowDrawList();
        if (ImGui.InvisibleButton($"##sort{column}", new Vector2(Math.Max(1, room), height)))
        {
            if (sort.Column == column) sort.Ascending = !sort.Ascending;
            else (sort.Column, sort.Ascending) = (column, true);
        }
        var hovered = ImGui.IsItemHovered(); var on = sort.Column == column;
        if (hovered) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var arrow = sort.Ascending ? "\u2191" : "\u2193";
        var text = !on ? name : right ? $"{arrow} {name}" : $"{name} {arrow}";
        // The arrow may reach into the gap beside a narrow column, which the column's own clip would cut off.
        var (from, to) = (d.GetClipRectMin(), d.GetClipRectMax()); var gap = new Vector2(14 * S, 0);
        d.PushClipRect(from - gap, to + gap, false);
        Chassis.DrawText(d, Chassis.Small, right ? at.X + room - Chassis.Measure(Chassis.Small, text).X : at.X, at.Y + height / 2, on || hovered ? Chassis.P.Text : Chassis.P.Muted, text);
        d.PopClipRect();
    }
    public static void End() => ImGui.EndTable();

    /// <summary>Starts a row and moves to its first cell. False when it's out of view: draw nothing, and still call <see cref="EndRow"/>.</summary>
    public static bool Row(float tall = RowHeight)
    {
        height = tall * S;
        ImGui.TableNextRow(ImGuiTableRowFlags.None, height); ImGui.TableNextColumn();
        top = ImGui.GetCursorScreenPos().Y;
        ImGui.PushID(row++);
        if (ImGui.IsRectVisible(new Vector2(1, height))) return true;
        ImGui.Dummy(new Vector2(1, height));
        return false;
    }
    public static void EndRow() => ImGui.PopID();

    /// <summary>
    /// Makes the whole row one button, under the ones that get drawn in it afterwards. Call it first in the row. It's a real button, so
    /// dragging on a row doesn't move the window.
    /// </summary>
    public static (bool Clicked, bool Hovered) RowButton(bool picked)
    {
        var back = ImGui.GetCursorScreenPos(); var d = ImGui.GetWindowDrawList(); var left = ImGui.GetWindowPos().X; var wide = ImGui.GetWindowWidth() - (ImGui.GetScrollMaxY() > 0 ? ImGui.GetStyle().ScrollbarSize : 0);
        // As wide as the row, but not over the heading that rows scroll under.
        var (from, to) = (Math.Max(top, d.GetClipRectMin().Y), Math.Min(top + height, d.GetClipRectMax().Y));
        ImGui.PushClipRect(new(left, from), new(left + wide, Math.Max(from, to)), false);
        ImGui.SetCursorScreenPos(new(left, top));
        var clicked = ImGui.InvisibleButton("##row", new Vector2(Math.Max(1, wide), height)); ImGui.SetItemAllowOverlap();
        var hovered = ImGui.IsItemHovered();
        ImGui.PopClipRect();
        ImGui.SetCursorScreenPos(back);
        Hovered();
        if (picked) ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(Chassis.P.RowPicked));
        return (clicked, hovered);
    }
    public static float Top => top;

    /// <summary>Whether the mouse is on this row, also while a button in it is held. Lights the row up if so.</summary>
    public static bool Hovered()
    {
        var mouse = ImGui.GetIO().MousePos; var left = ImGui.GetWindowPos().X;
        var here = mouse.Y >= top && mouse.Y < top + height && mouse.X >= left && mouse.X < left + ImGui.GetWindowWidth() && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
        if (!here) return false;
        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(Chassis.P.RowHover));
        var d = ImGui.GetWindowDrawList(); var (from, to) = (d.GetClipRectMin().Y, d.GetClipRectMax().Y);
        d.PushClipRect(new(left, from), new(left + ImGui.GetWindowWidth(), to), false); // the first column's own clip starts after the edge
        d.AddRectFilled(new(left, top), new(left + 2 * S, top + height), ImGui.GetColorU32(Chassis.P.Accent));
        d.PopClipRect();
        return true;
    }
    /// <summary>Puts something this tall in the middle of the row, at the left of its cell.</summary>
    public static void Center(float tall) => ImGui.SetCursorScreenPos(new(ImGui.GetCursorScreenPos().X, MathF.Floor(top + (height - tall) / 2)));

    /// <summary>Text in the middle of the row, at the left or right of its cell.</summary>
    public static void Text(string text, Vector4 color, bool right = false, ImFontPtr font = default)
    {
        // Drawn by hand: ImGui would move it down to line up with a text box in the same row.
        if (font.IsNull) font = Chassis.Small;
        var size = Chassis.Measure(font, text);
        Center(size.Y);
        if (right) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, ImGui.GetContentRegionAvail().X - size.X));
        var at = ImGui.GetCursorScreenPos(); ImGui.Dummy(size);
        Chassis.DrawText(ImGui.GetWindowDrawList(), font, at.X, at.Y + size.Y / 2, color, text);
    }
    /// <summary>An amount at the right with something smaller to its left. Without room for both, that goes in the tooltip.</summary>
    public static void Pair(string before, Vector4 beforeColor, string text, Vector4 color, string tip = "")
    {
        var room = ImGui.GetContentRegionAvail().X; var gap = 8 * S;
        var both = before.Length == 0 ? 0 : Chassis.Measure(Chassis.Small, before).X + gap + Chassis.Measure(Chassis.Small, text).X;
        var left = ImGui.GetCursorScreenPos().X;
        Text(text, color, right: true);
        if (before.Length > 0 && both <= room) Chassis.DrawText(ImGui.GetWindowDrawList(), Chassis.Small, left + room - both, top + height / 2, beforeColor, before);
        var hidden = before.Length > 0 && both > room ? $"{before}  {text}" : "";
        if (hidden.Length + tip.Length > 0 && ImGui.IsItemHovered()) Chassis.Tip(hidden + (hidden.Length > 0 && tip.Length > 0 ? "\n\n" : "") + tip);
    }

    /// <summary>
    /// The × that removes a table row, in the last column. It sits in the middle of the empty space after the row's last field:
    /// from the previous cell's content to where the row ends (centring it in its own cell left it a few pixels nearer the
    /// row's end, since that space has the previous cell's padding on the left and only the outer padding on the right).
    /// Vertically it's on the middle of <paramref name="rowTop"/> + <paramref name="rowHeight"/>. Always clickable, red under
    /// the mouse; drawn all the time, or with <paramref name="onlyWhenRowHovered"/> only while the mouse is on the row.
    /// </summary>
    public static bool RemoveButton(string id, string tooltip, float scale, float rowTop, float rowHeight, bool onlyWhenRowHovered = false, bool rowHovered = false)
    {
        // The × is two 45° strokes 1.6 px thick. They're only crisp when they run between pixel centres: the middle on a pixel
        // centre across and on a pixel edge down. So the box is odd across and even down, and the × is drawn on its middle.
        var width = MathF.Round(22 * scale); if (width % 2 == 0) width += 1;
        var height = MathF.Round(22 * scale); if (height % 2 == 1) height += 1;
        var pad = ImGui.GetStyle().CellPadding.X;
        var cellLeft = ImGui.GetCursorScreenPos().X;
        var cellRight = cellLeft + ImGui.GetContentRegionAvail().X;
        var spaceLeft = cellLeft - 2 * pad;  // the previous cell's content edge
        var spaceRight = cellRight + pad;    // where the row ends (outer padding)
        var x = Math.Clamp((spaceLeft + spaceRight - width) / 2, cellLeft, Math.Max(cellLeft, cellRight - width));
        var at = new Vector2(MathF.Floor(x), MathF.Floor(rowTop + rowHeight / 2 - height / 2));
        var box = new Vector2(width, height);
        ImGui.SetCursorScreenPos(at);
        var clicked = ImGui.InvisibleButton(id, box);
        var over = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem); var held = ImGui.IsItemActive();
        if (!onlyWhenRowHovered || rowHovered || over || held)
        {
            var draw = ImGui.GetWindowDrawList();
            if (over || held) draw.AddRectFilled(at, at + box, ImGui.GetColorU32(Chassis.P.Danger with { W = Chassis.P.Danger.W * (held ? 0.4f : 0.25f) }), 5 * scale);
            // AddLine draws half a pixel down and right of the points it's given, so aim half a pixel up and left of the middle.
            var centre = at + box / 2 - new Vector2(0.5f, 0.5f);
            var arm = 4.5f * scale;
            var ink = ImGui.GetColorU32(over || held ? Chassis.P.Text : Chassis.P.Muted);
            draw.AddLine(centre - new Vector2(arm, arm), centre + new Vector2(arm, arm), ink, 1.6f * scale);
            draw.AddLine(centre + new Vector2(-arm, arm), centre + new Vector2(arm, -arm), ink, 1.6f * scale);
        }
        if (over) Chassis.Tip(tooltip);
        return clicked;
    }
}
