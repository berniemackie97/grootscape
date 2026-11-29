using System.Text;
using System.Text.Json;

namespace Grootscape.RegionCompiler;

internal static class RegionSourceReader
{
    private const int MaxFileBytes = 16 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly string[] SettingsNames = ["surface", "roof", "bridge"];
    private static readonly string[] CollisionNames =
    [
        "northWest", "north", "northEast", "east", "southEast", "south", "southWest", "west",
        "object", "projectileNorthWest", "projectileNorth", "projectileNorthEast", "projectileEast",
        "projectileSouthEast", "projectileSouth", "projectileSouthWest", "projectileWest",
        "projectileObject", "floorDecoration", "", "", "floor"
    ];

    public static Dictionary<uint, Material> ReadMaterials(string path)
    {
        using JsonDocument document = ReadDocument(path);
        JsonElement root = document.RootElement;
        CheckObject(root, path, "version", "provenance", "materials");
        CheckVersion(root, path);
        CheckProvenance(root.GetProperty("provenance"), path);
        JsonElement entries = root.GetProperty("materials");
        CheckArray(entries, 65536, path);
        var materials = new Dictionary<uint, Material>();
        foreach (JsonElement item in entries.EnumerateArray())
        {
            CheckObject(item, path, "id", "name", "rgba");
            uint id = UInt(item.GetProperty("id"), path);
            string context = $"{path}: material {id}";
            if (id == 0)
            {
                throw Invalid(context, "Material ID must be nonzero.");
            }

            ReadText(item.GetProperty("name"), context);
            JsonElement rgba = item.GetProperty("rgba");
            CheckArray(rgba, 4, context, exact: true);
            var material = new Material(id, Byte(rgba[0], context), Byte(rgba[1], context), Byte(rgba[2], context), Byte(rgba[3], context));
            if (!materials.TryAdd(id, material))
            {
                throw Invalid(context, "Duplicate material ID.");
            }
        }

        return materials;
    }

    public static RegionData ReadRegion(string path, Dictionary<uint, Material> materials)
    {
        using JsonDocument document = ReadDocument(path);
        JsonElement root = document.RootElement;
        CheckObject(root, path, "version", "regionX", "regionY", "provenance", "planes");
        CheckVersion(root, path);
        CheckProvenance(root.GetProperty("provenance"), path);
        int x = Integer(root.GetProperty("regionX"), -33554432, 33554431, path);
        int y = Integer(root.GetProperty("regionY"), -33554432, 33554431, path);
        JsonElement planes = root.GetProperty("planes");
        CheckArray(planes, RegionData.PlaneCount, path, exact: true);
        var result = new PlaneData[RegionData.PlaneCount];
        for (int p = 0; p < result.Length; p++)
        {
            result[p] = ReadPlane(planes[p], materials, $"{path}: plane {p}");
        }

        return new RegionData(path, x, y, result);
    }

    private static JsonDocument ReadDocument(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long length = stream.Length;
        if (length <= 0 || length > MaxFileBytes)
        {
            throw Invalid(path, $"Input must contain between 1 and {MaxFileBytes} bytes.");
        }

        var bytes = new byte[(int)length];
        try
        {
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1)
            {
                throw Invalid(path, "Input length changed during the read.");
            }

            StrictUtf8.GetCharCount(bytes);
            return JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 32 });
        }
        catch (DecoderFallbackException)
        {
            throw Invalid(path, "Input is not valid UTF-8.");
        }
        catch (JsonException exception)
        {
            throw Invalid(path, exception.Message);
        }
        catch (EndOfStreamException)
        {
            throw Invalid(path, "Input was truncated during the read.");
        }
    }

    private static PlaneData ReadPlane(JsonElement plane, Dictionary<uint, Material> materials, string context)
    {
        CheckObject(plane, context, "defaultHeight", "defaultTile", "vertices", "tiles");
        int defaultHeight = Integer(plane.GetProperty("defaultHeight"), int.MinValue, int.MaxValue, context);
        Tile defaultTile = ReadTile(plane.GetProperty("defaultTile"), materials, $"{context}: default tile");
        JsonElement vertices = plane.GetProperty("vertices");
        JsonElement tiles = plane.GetProperty("tiles");
        CheckArray(vertices, RegionData.VertexCount, context);
        CheckArray(tiles, RegionData.TileCount, context);
        var heights = new int[RegionData.VertexCount];
        var tileData = new Tile[RegionData.TileCount];
        Array.Fill(heights, defaultHeight);
        Array.Fill(tileData, defaultTile);
        var seenVertices = new HashSet<int>();
        var seenTiles = new HashSet<int>();
        foreach (JsonElement vertex in vertices.EnumerateArray())
        {
            CheckObject(vertex, context, "x", "y", "height");
            int x = Integer(vertex.GetProperty("x"), 0, RegionData.Size, context);
            int y = Integer(vertex.GetProperty("y"), 0, RegionData.Size, context);
            string location = $"{context}: vertex ({x}, {y})";
            int index = x * RegionData.VertexSize + y;
            if (!seenVertices.Add(index))
            {
                throw Invalid(location, "Duplicate vertex coordinates.");
            }

            heights[index] = Integer(vertex.GetProperty("height"), int.MinValue, int.MaxValue, location);
        }

        foreach (JsonElement tile in tiles.EnumerateArray())
        {
            CheckObject(tile, context, "x", "y", "tile");
            int x = Integer(tile.GetProperty("x"), 0, RegionData.Size - 1, context);
            int y = Integer(tile.GetProperty("y"), 0, RegionData.Size - 1, context);
            string location = $"{context}: tile ({x}, {y})";
            int index = x * RegionData.Size + y;
            if (!seenTiles.Add(index))
            {
                throw Invalid(location, "Duplicate tile coordinates.");
            }

            tileData[index] = ReadTile(tile.GetProperty("tile"), materials, location);
        }

        return new PlaneData(heights, tileData);
    }

    private static Tile ReadTile(JsonElement tile, Dictionary<uint, Material> materials, string context)
    {
        CheckObject(tile, context, "underlay", "overlay", "shape", "rotation", "settings", "collision");
        uint underlay = UInt(tile.GetProperty("underlay"), context);
        uint overlay = UInt(tile.GetProperty("overlay"), context);
        byte shape = Byte(tile.GetProperty("shape"), context);
        byte rotation = Byte(tile.GetProperty("rotation"), context);
        uint settings = ReadFlags(tile.GetProperty("settings"), SettingsNames, context);
        uint collision = ReadFlags(tile.GetProperty("collision"), CollisionNames, context);
        if ((underlay != 0 && !materials.ContainsKey(underlay)) || (overlay != 0 && !materials.ContainsKey(overlay)))
        {
            throw Invalid(context, "Unknown material ID.");
        }

        if ((settings & 4) != 0)
        {
            throw Invalid(context, "Bridge metadata is not supported in v1.");
        }

        bool geometryValid = shape switch
        {
            0 => overlay == 0 && rotation == 0,
            1 => overlay != 0 && rotation == 0,
            2 => underlay != 0 && overlay != 0 && rotation <= 3,
            _ => false
        };
        if (!geometryValid)
        {
            throw Invalid(context, "Invalid overlay shape or rotation.");
        }

        if ((settings & 1) != 0 ? underlay == 0 && overlay == 0 : underlay != 0 || overlay != 0 || (collision & 0x200000) == 0)
        {
            throw Invalid(context, "Invalid surface materials or floor collision.");
        }

        return new Tile(underlay, overlay, shape, rotation, settings, collision);
    }

    private static uint ReadFlags(JsonElement value, string[] names, string context)
    {
        CheckArray(value, names.Length, context);
        uint flags = 0;
        foreach (JsonElement entry in value.EnumerateArray())
        {
            string name = ReadText(entry, context);
            int index = Array.IndexOf(names, name);
            if (index < 0)
            {
                throw Invalid(context, $"Unsupported flag: {name}.");
            }

            uint bit = 1u << index;
            if ((flags & bit) != 0)
            {
                throw Invalid(context, $"Duplicate flag: {name}.");
            }

            flags |= bit;
        }

        return flags;
    }

    private static void CheckVersion(JsonElement root, string context)
    {
        if (Integer(root.GetProperty("version"), int.MinValue, int.MaxValue, context) != 1)
        {
            throw Invalid(context, "Unsupported source version.");
        }
    }

    private static void CheckProvenance(JsonElement value, string context)
    {
        CheckObject(value, context, "origin", "source", "revision", "licenseStatus", "license");
        if (ReadText(value.GetProperty("origin"), context) != "original")
        {
            throw Invalid(context, "Only original source data is supported in v1.");
        }

        ReadText(value.GetProperty("source"), context);
        ReadText(value.GetProperty("revision"), context);
        string status = ReadText(value.GetProperty("licenseStatus"), context);
        JsonElement license = value.GetProperty("license");
        if (status == "approved")
        {
            ReadText(license, context);
        }
        else if (status != "pending" || license.ValueKind != JsonValueKind.Null)
        {
            throw Invalid(context, "Invalid provenance license status or identifier.");
        }
    }

    private static void CheckObject(JsonElement value, string context, params string[] expected)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw Invalid(context, "Expected a JSON object.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            string name;
            try
            {
                name = property.Name;
            }
            catch (InvalidOperationException)
            {
                throw Invalid(context, "Invalid Unicode in property name.");
            }

            if (!seen.Add(name))
            {
                throw Invalid(context, $"Duplicate property: {name}.");
            }

            if (!expected.Contains(name, StringComparer.Ordinal))
            {
                throw Invalid(context, $"Unknown property: {name}.");
            }
        }

        foreach (string name in expected)
        {
            if (!seen.Contains(name))
            {
                throw Invalid(context, $"Missing property: {name}.");
            }
        }
    }

    private static void CheckArray(JsonElement value, int count, string context, bool exact = false)
    {
        if (value.ValueKind != JsonValueKind.Array || (exact ? value.GetArrayLength() != count : value.GetArrayLength() > count))
        {
            throw Invalid(context, exact ? $"Expected an array with {count} entries." : $"Expected an array with at most {count} entries.");
        }
    }

    private static string ReadText(JsonElement value, string context)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw Invalid(context, "Expected a nonempty string.");
        }

        string? result;
        try
        {
            result = value.GetString();
        }
        catch (InvalidOperationException)
        {
            throw Invalid(context, "Invalid Unicode in string.");
        }

        if (string.IsNullOrWhiteSpace(result))
        {
            throw Invalid(context, "Expected a nonempty string.");
        }

        return result;
    }

    private static int Integer(JsonElement value, int minimum, int maximum, string context)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int result) || result < minimum || result > maximum)
        {
            throw Invalid(context, $"Expected an integer in the range {minimum} to {maximum}.");
        }

        return result;
    }

    private static uint UInt(JsonElement value, string context)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetUInt32(out uint result))
        {
            throw Invalid(context, "Expected an unsigned 32-bit integer.");
        }

        return result;
    }

    private static byte Byte(JsonElement value, string context) => (byte)Integer(value, 0, byte.MaxValue, context);

    private static InvalidDataException Invalid(string context, string message) => new($"{context}: {message}");
}
