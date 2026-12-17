using System.Numerics;
using Lumina.Excel.Sheets;

namespace CozyHomeFinder;

public sealed record District(int TerritoryId, string Name, string Short, string LifestreamName);

/// <summary>Where a plot sits on its ward map, in map texture pixels (the texture is 2048 x 2048).</summary>
/// <param name="World">The plot's position in the ward (X, Z), for finding the plot you're standing at.</param>
public readonly record struct PlotPin(Vector2 Pixel, uint MapId, string MapPath, Vector2 World);

/// <summary>Static housing facts: the five districts and every plot's position on its ward map.</summary>
public static class HousingData
{
    // PaissaDB's district ids are the districts' TerritoryType ids.
    public static readonly District[] Districts =
    {
        new(339, "Mist", "Mist", "mist"),
        new(340, "The Lavender Beds", "LB", "lavender"),
        new(341, "The Goblet", "Goblet", "goblet"),
        new(641, "Shirogane", "Shiro", "shirogane"),
        new(979, "Empyreum", "Empy", "empyreum"),
    };

    public static District? Get(int territoryId) => Districts.FirstOrDefault(d => d.TerritoryId == territoryId);

    public static string SizeName(int size) => size switch { 0 => "Small", 1 => "Medium", 2 => "Large", _ => "?" };
    public static string SizeShort(int size) => size switch { 0 => "S", 1 => "M", 2 => "L", _ => "?" };

    private static readonly Dictionary<int, PlotPin[]> Pins = new();

    /// <summary>
    /// Pins for the 60 plots of a district, index = 0-based plot number (0-29 main ward, 30-59 subdivision).
    /// Read from the HousingMapMarkerInfo sheet: one row per district territory, one subrow per plot in order,
    /// followed by a couple of non-plot markers that we ignore.
    /// </summary>
    public static PlotPin[] GetPins(int territoryId)
    {
        if (Pins.TryGetValue(territoryId, out var cached)) return cached;
        var result = Array.Empty<PlotPin>();
        try
        {
            var sheet = Plugin.Data.GetSubrowExcelSheet<HousingMapMarkerInfo>();
            if (sheet.TryGetRow((uint)territoryId, out var row))
            {
                var list = new List<PlotPin>();
                foreach (var marker in row.OrderBy(m => m.SubrowId).Take(60))
                {
                    if (!marker.Map.IsValid) { list.Add(default); continue; }
                    var map = marker.Map.Value;
                    var scale = map.SizeFactor / 100f;
                    var px = (marker.X + map.OffsetX) * scale + 1024f;
                    var py = (marker.Z + map.OffsetY) * scale + 1024f;
                    var id = map.Id.ExtractText();
                    list.Add(new PlotPin(new Vector2(px, py), marker.Map.RowId, MapTexturePath(id), new Vector2(marker.X, marker.Z)));
                }
                result = list.ToArray();
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, $"Couldn't read plot positions for territory {territoryId}");
        }
        Pins[territoryId] = result;
        return result;
    }

    public const uint MarketBoardIcon = 60570;
    private static readonly Dictionary<uint, Vector2[]> Boards = new();

    /// <summary>Market board spots on a map, in the same 2048-px texture space as the plot pins.</summary>
    public static Vector2[] GetMarketBoards(uint mapId)
    {
        if (Boards.TryGetValue(mapId, out var cached)) return cached;
        var result = Array.Empty<Vector2>();
        try
        {
            if (Plugin.Data.GetExcelSheet<Map>().TryGetRow(mapId, out var map) &&
                Plugin.Data.GetSubrowExcelSheet<MapMarker>().TryGetRow(map.MapMarkerRange, out var markers))
                result = markers.Where(m => m.Icon == MarketBoardIcon).Select(m => new Vector2(m.X, m.Y)).ToArray();
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning(ex, $"Couldn't read market boards for map {mapId}");
        }
        Boards[mapId] = result;
        return result;
    }

    // "s1h1/01" -> "ui/map/s1h1/01/s1h101_m.tex"
    private static string MapTexturePath(string id) => $"ui/map/{id}/{id.Replace("/", "")}_m.tex";
}
