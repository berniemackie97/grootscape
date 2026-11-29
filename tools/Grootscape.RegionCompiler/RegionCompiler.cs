using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Grootscape.RegionCompiler;

internal static class RegionCompiler
{
    public static void Compile(CompilerOptions options)
    {
        if (options.RegionPaths.Length > CompilerApplication.MaxRegions)
        {
            throw new InvalidDataException($"At most {CompilerApplication.MaxRegions} regions are permitted.");
        }

        string destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.OutputDirectory));
        EnsureUnused(destination);
        Dictionary<uint, Material> materials = RegionSourceReader.ReadMaterials(options.MaterialCatalogPath);
        var regions = new Dictionary<(int X, int Y), RegionData>();
        foreach (string path in options.RegionPaths)
        {
            RegionData region = RegionSourceReader.ReadRegion(path, materials);
            if (!regions.TryAdd((region.X, region.Y), region))
            {
                throw new InvalidDataException($"{path}: Duplicate region ({region.X}, {region.Y}) also supplied by {regions[(region.X, region.Y)].Source}.");
            }
        }

        RegionValidator.Validate(regions);
        Publish(destination, materials, regions);
    }

    private static void Publish(string destination, Dictionary<uint, Material> materials, Dictionary<(int X, int Y), RegionData> regions)
    {
        string parent = Path.GetDirectoryName(destination) ?? throw new InvalidDataException("Output must be a new directory, not a volume root.");
        Directory.CreateDirectory(parent);
        string staging = Path.Combine(parent, $".region-build-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            var checksums = new SortedDictionary<string, string>(StringComparer.Ordinal);
            const string materialName = "materials.grm";
            string materialPath = Path.Combine(staging, materialName);
            WriteMaterials(materialPath, materials);
            checksums.Add(materialName, Digest(materialPath));
            foreach (RegionData region in regions.Values)
            {
                string name = string.Create(CultureInfo.InvariantCulture, $"region_{region.X}_{region.Y}.grg");
                string path = Path.Combine(staging, name);
                WriteRegion(path, region);
                checksums.Add(name, Digest(path));
            }

            string manifest = string.Concat(checksums.Select(entry => $"{entry.Value}  {entry.Key}\n"));
            File.WriteAllText(Path.Combine(staging, "SHA256SUMS"), manifest, new UTF8Encoding(false));
            EnsureUnused(destination);
            Directory.Move(staging, destination);
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    private static void EnsureUnused(string path)
    {
        if (Path.Exists(path))
        {
            throw new IOException($"Output already exists: {path}.");
        }
    }

    private static string Digest(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    private static void WriteMaterials(string path, Dictionary<uint, Material> materials)
    {
        using var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
        writer.Write("GMAT"u8);
        writer.Write((ushort)1);
        writer.Write((ushort)16);
        writer.Write((uint)materials.Count);
        writer.Write(0u);
        foreach (Material material in materials.Values.OrderBy(material => material.Id))
        {
            writer.Write(material.Id);
            writer.Write(material.Red);
            writer.Write(material.Green);
            writer.Write(material.Blue);
            writer.Write(material.Alpha);
        }
    }

    private static void WriteRegion(string path, RegionData region)
    {
        using var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None));
        writer.Write("GREG"u8);
        writer.Write((ushort)1);
        writer.Write((ushort)24);
        writer.Write(region.X);
        writer.Write(region.Y);
        writer.Write((byte)RegionData.PlaneCount);
        writer.Write((byte)RegionData.Size);
        writer.Write((ushort)0);
        writer.Write(362512u);
        foreach (PlaneData plane in region.Planes)
        {
            foreach (int height in plane.Heights)
            {
                writer.Write(height);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Underlay);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Overlay);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Shape);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Rotation);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Settings);
            }

            foreach (Tile tile in plane.Tiles)
            {
                writer.Write(tile.Collision);
            }

        }
    }
}
