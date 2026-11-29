using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using Grootscape.World.Map;
using Xunit;

namespace Grootscape.World.Tests;

public sealed class WorldMapTests(ITestOutputHelper output)
{
    private const string RegionName = "region_-1_0.grg";
    private const string CatalogName = "materials.grm";
    private const string RegionHash = "098cdda6e14ff0730a8073d515610e20a4793d2add6086d9b13a3ce2324a887c";
    private const string CatalogHash = "d295b67bd6d5c4791cb2b2a094ebf6363e785456eded4721c9ec0fbb627d0ef7";
    private static readonly RegionExpectation Expected = new(new RegionCoordinate(-1, 0), RegionHash);
    private static readonly string Fixture = Path.Combine(AppContext.BaseDirectory, "WorldFixture");

    [Fact]
    public void GoldenFixtureMatchesIndependentMovementAndCoordinateObservations()
    {
        var source = FixtureSource();
        WorldMap map = WorldMap.Load(source, CatalogHash, [Expected]);
        Assert.Equal(1, map.RegionCount);

        using JsonDocument observations = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Fixture, "expected.json")));
        foreach (JsonElement item in observations.RootElement.GetProperty("coordinateCases").EnumerateArray())
        {
            WorldTile tile = ReadTile(item.GetProperty("world"));
            JsonElement region = item.GetProperty("region");
            JsonElement local = item.GetProperty("local");
            Assert.Equal(new RegionCoordinate(region[0].GetInt32(), region[1].GetInt32()), tile.Region);
            Assert.Equal(local[0].GetInt32(), tile.LocalX);
            Assert.Equal(local[1].GetInt32(), tile.LocalY);
            Assert.Equal(local[2].GetInt32(), tile.Plane);
        }

        foreach (JsonElement item in observations.RootElement.GetProperty("movement").EnumerateArray())
        {
            Assert.Equal(item.GetProperty("allowed").GetBoolean(),
                map.CanStep(ReadTile(item.GetProperty("from")), ReadTile(item.GetProperty("to"))));
        }

        Assert.True(map.TryGetTile(new WorldTile(-54, 10, 0), out TileCollision collision));
        Assert.Equal(CollisionMask.East, collision.Walls);
        Assert.False(collision.IsBlocked);
        Assert.Equal(0, collision.Plane);
        Assert.False(map.TryGetTile(new WorldTile(0, 0, 0), out _));
        Assert.False(map.TryGetTile(new WorldTile(-1, 0, 4), out _));
        Assert.Equal(2, source.ReadCount);
    }

    [Theory]
    [InlineData(int.MinValue, -33554432, 0)]
    [InlineData(int.MaxValue, 33554431, 63)]
    [InlineData(-65, -2, 63)]
    [InlineData(-64, -1, 0)]
    [InlineData(-1, -1, 63)]
    [InlineData(0, 0, 0)]
    [InlineData(64, 1, 0)]
    public void SplitsSignedCoordinates(int value, int region, int local)
    {
        var tile = new WorldTile(value, value, 3);
        Assert.Equal(new RegionCoordinate(region, region), tile.Region);
        Assert.Equal(local, tile.LocalX);
        Assert.Equal(local, tile.LocalY);
    }

    [Fact]
    public void ChecksCrossRegionStepsAndSignedBoundsWithoutWrapping()
    {
        var source = FixtureSource();
        byte[] east = RegionBytes();
        BinaryPrimitives.WriteInt32LittleEndian(east.AsSpan(8), 0);
        source.Files.Add("region_0_0.grg", east);
        byte[] min = RegionBytes();
        byte[] max = RegionBytes();
        BinaryPrimitives.WriteInt32LittleEndian(min.AsSpan(8), RegionCoordinate.Minimum);
        BinaryPrimitives.WriteInt32LittleEndian(max.AsSpan(8), RegionCoordinate.Maximum);
        source.Files.Add("region_-33554432_0.grg", min);
        source.Files.Add("region_33554431_0.grg", max);
        WorldMap map = WorldMap.Load(source, CatalogHash,
        [
            Expected,
            new RegionExpectation(new RegionCoordinate(0, 0), Hash(east)),
            new RegionExpectation(new RegionCoordinate(RegionCoordinate.Minimum, 0), Hash(min)),
            new RegionExpectation(new RegionCoordinate(RegionCoordinate.Maximum, 0), Hash(max))
        ]);

        Assert.True(map.CanStep(new WorldTile(-1, 0, 0), new WorldTile(0, 0, 0)));
        Assert.True(map.CanStep(new WorldTile(0, 0, 0), new WorldTile(-1, 0, 0)));
        Assert.False(map.CanStep(new WorldTile(int.MaxValue, 0, 0), new WorldTile(int.MinValue, 0, 0)));
        Assert.False(map.CanStep(new WorldTile(-1, 0, 0), new WorldTile(-1, 0, 0)));
        Assert.False(map.CanStep(new WorldTile(-1, 0, 0), new WorldTile(-3, 0, 0)));
        Assert.False(map.CanStep(new WorldTile(-1, 0, 0), new WorldTile(-2, 0, 1)));
        Assert.True(map.TryGetTile(new WorldTile(int.MinValue, 0, 0), out _));
        Assert.True(map.TryGetTile(new WorldTile(int.MaxValue, 0, 0), out _));
        Assert.Equal(5, source.ReadCount);
    }

    [Fact]
    public void BlocksDiagonalOnEachCardinalEdgeButAllowsLeavingBlockedTile()
    {
        var source = FixtureSource();
        byte[] region = RegionBytes();
        SetFlags(region, 1, 1, CollisionMask.SolidObject | CollisionMask.ProjectileEast);
        SetFlags(region, 2, 1, CollisionMask.ProjectileWest | CollisionMask.North);
        SetFlags(region, 2, 2, CollisionMask.South);
        WorldMap map = LoadModified(source, region);

        Assert.True(map.CanStep(new WorldTile(-63, 1, 0), new WorldTile(-62, 1, 0)));
        Assert.False(map.CanStep(new WorldTile(-62, 1, 0), new WorldTile(-63, 1, 0)));
        Assert.False(map.CanStep(new WorldTile(-63, 1, 0), new WorldTile(-62, 2, 0)));
        Assert.True(map.TryGetTile(new WorldTile(-63, 1, 0), out TileCollision tile));
        Assert.True(tile.IsBlocked);
        Assert.Equal(CollisionMask.None, tile.Walls);
    }

    [Theory]
    [InlineData(1, 1, 2, 1, CollisionMask.East, CollisionMask.West)]
    [InlineData(1, 1, 1, 2, CollisionMask.North, CollisionMask.South)]
    [InlineData(2, 1, 2, 2, CollisionMask.North, CollisionMask.South)]
    [InlineData(1, 2, 2, 2, CollisionMask.East, CollisionMask.West)]
    public void RejectsEveryCardinalWallOfADiagonal(
        int ax, int ay, int bx, int by, CollisionMask forward, CollisionMask reverse)
    {
        var source = FixtureSource();
        byte[] region = RegionBytes();
        SetFlags(region, ax, ay, forward);
        SetFlags(region, bx, by, reverse);
        WorldMap map = LoadModified(source, region);

        Assert.False(map.CanStep(new WorldTile(-63, 1, 0), new WorldTile(-62, 2, 0)));
        Assert.False(map.CanStep(new WorldTile(-62, 2, 0), new WorldTile(-63, 1, 0)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public void RejectsEitherBlockedOrthogonalNeighbor(int x, int y)
    {
        var source = FixtureSource();
        byte[] region = RegionBytes();
        SetFlags(region, x, y, CollisionMask.FloorDecoration);
        WorldMap map = LoadModified(source, region);

        Assert.False(map.CanStep(new WorldTile(-63, 1, 0), new WorldTile(-62, 2, 0)));
        Assert.False(map.CanStep(new WorldTile(-62, 2, 0), new WorldTile(-63, 1, 0)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 2)]
    [InlineData(6, 0)]
    [InlineData(8, 0)]
    [InlineData(16, 3)]
    [InlineData(17, 63)]
    [InlineData(18, 1)]
    [InlineData(20, 0)]
    [InlineData(24 + 16900, 99)]
    [InlineData(24 + 33284, 2)]
    [InlineData(24 + 49668, 3)]
    [InlineData(24 + 53764, 4)]
    [InlineData(24 + 57860, 4)]
    [InlineData(24 + 74244 + 2, 8)]
    public void RejectsInvalidRegionEvenWithMatchingExpectedDigest(int offset, byte value)
    {
        var source = FixtureSource();
        byte[] region = RegionBytes();
        region[offset] = value;
        Assert.Throws<InvalidDataException>(() => LoadModified(source, region));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 2)]
    [InlineData(6, 0)]
    [InlineData(8, 3)]
    [InlineData(12, 1)]
    [InlineData(16, 0)]
    [InlineData(24, 1)]
    public void RejectsInvalidCatalogEvenWithMatchingExpectedDigest(int offset, byte value)
    {
        var source = FixtureSource();
        byte[] catalog = source.Files[CatalogName];
        catalog[offset] = value;
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, Hash(catalog), [Expected]));
    }

    [Fact]
    public void RejectsWrongDigestMissingFilesAndUnresolvedMaterials()
    {
        var source = FixtureSource();
        source.Files[RegionName][100] ^= 1;
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash, [Expected]));
        source = FixtureSource();
        source.Files[CatalogName][20] ^= 1;
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash, [Expected]));
        source.Files.Remove(CatalogName);
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash, [Expected]));
        source = FixtureSource();
        source.Files.Remove(RegionName);
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash, [Expected]));
        source = FixtureSource();
        byte[] catalog = source.Files[CatalogName][..24];
        BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(8), 1);
        source.Files[CatalogName] = catalog;
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, Hash(catalog), [Expected]));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void RejectsTruncatedAndExcessiveRegionLength(int delta)
    {
        var source = FixtureSource();
        byte[] region = RegionBytes();
        Array.Resize(ref region, VerifiedRegionReader.RegionLength + delta);
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => LoadModified(source, region));
        Assert.Contains("Invalid file length", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsTruncatedCatalogWithValidHeader()
    {
        var source = FixtureSource();
        byte[] catalog = source.Files[CatalogName][..^1];
        source.Files[CatalogName] = catalog;
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, Hash(catalog), [Expected]));
        Assert.Contains("Invalid material catalog length or count", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsExcessiveCatalogAndDuplicateRegionIdentities()
    {
        var source = FixtureSource();
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash, [Expected, Expected]));
        Assert.Equal(0, source.ReadCount);
        byte[] catalog = source.Files[CatalogName];
        Array.Resize(ref catalog, 16 + 8 * 65536);
        BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(8), 65536);
        for (int i = 0; i < 65536; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(catalog.AsSpan(16 + 8 * i), (uint)(i + 1));
        }

        source.Files[CatalogName] = catalog;
        Assert.Equal(1, WorldMap.Load(source, Hash(catalog), [Expected]).RegionCount);

        Array.Resize(ref catalog, catalog.Length + 1);
        source.Files[CatalogName] = catalog;
        InvalidDataException error = Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, Hash(catalog), [Expected]));
        Assert.Contains("Invalid file length", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsNonreciprocalMovementAndProjectileFlagsAcrossRegions()
    {
        var source = FixtureSource();
        byte[] east = RegionBytes();
        BinaryPrimitives.WriteInt32LittleEndian(east.AsSpan(8), 0);
        source.Files.Add("region_0_0.grg", east);
        SetFlags(east, 0, 1, CollisionMask.West);
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash,
            [Expected, new RegionExpectation(new RegionCoordinate(0, 0), Hash(east))]));
        SetFlags(east, 0, 1, CollisionMask.ProjectileWest);
        Assert.Throws<InvalidDataException>(() => WorldMap.Load(source, CatalogHash,
            [Expected, new RegionExpectation(new RegionCoordinate(0, 0), Hash(east))]));
    }

    [Fact]
    public void FileReplacementAfterReadCannotChangeDecodedData()
    {
        var source = FixtureSource();
        source.AfterRead = name =>
        {
            if (name == RegionName)
            {
                byte[] replacement = RegionBytes();
                SetFlags(replacement, 4, 4, CollisionMask.Floor);
                source.Files[name] = replacement;
            }
        };

        WorldMap map = WorldMap.Load(source, CatalogHash, [Expected]);

        Assert.True(map.TryGetTile(new WorldTile(-60, 4, 0), out TileCollision tile));
        Assert.False(tile.IsBlocked);
        Assert.Equal(2, source.ReadCount);
    }

    [Fact]
    public void ReplacingAnActualFileAfterReadingDoesNotChangeTheMap()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            File.Copy(Path.Combine(Fixture, CatalogName), Path.Combine(root.FullName, CatalogName));
            string regionPath = Path.Combine(root.FullName, RegionName);
            File.Copy(Path.Combine(Fixture, RegionName), regionPath);
            byte[] replacement = RegionBytes();
            SetFlags(replacement, 4, 4, CollisionMask.Floor);
            string replacementPath = Path.Combine(root.FullName, "replacement");
            File.WriteAllBytes(replacementPath, replacement);
            var source = new ReplacingFileSource(root.FullName, replacementPath);

            WorldMap map = WorldMap.Load(source, CatalogHash, [Expected]);

            Assert.True(map.TryGetTile(new WorldTile(-60, 4, 0), out TileCollision tile));
            Assert.False(tile.IsBlocked);
            Assert.Equal(replacement, File.ReadAllBytes(regionPath));
            Assert.Equal(2, source.ReadCount);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void MeasuresRetainedCollisionRegionAllocation()
    {
        byte[] region = RegionBytes();
        var materials = new HashSet<uint> { 1, 2 };
        _ = VerifiedRegionReader.DecodeRegion(region, Expected.Coordinate, materials, RegionName);
        const int iterations = 16;
        var retained = new CollisionRegion[iterations];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < retained.Length; i++)
        {
            retained[i] = VerifiedRegionReader.DecodeRegion(region, Expected.Coordinate, materials, RegionName);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(retained);
        Assert.InRange(allocated, iterations * 65536L, iterations * 65792L);
        output.WriteLine($"Collision region allocation: {allocated / iterations} bytes per region ({iterations} regions).");
    }

    private static WorldTile ReadTile(JsonElement value) => new(value[0].GetInt32(), value[1].GetInt32(), value[2].GetInt32());

    private static byte[] RegionBytes() => File.ReadAllBytes(Path.Combine(Fixture, RegionName));

    private static MemorySource FixtureSource() => new(new Dictionary<string, byte[]>(StringComparer.Ordinal)
    {
        [RegionName] = RegionBytes(),
        [CatalogName] = File.ReadAllBytes(Path.Combine(Fixture, CatalogName))
    });

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static WorldMap LoadModified(MemorySource source, byte[] region)
    {
        source.Files[RegionName] = region;
        return WorldMap.Load(source, CatalogHash, [new RegionExpectation(Expected.Coordinate, Hash(region))]);
    }

    private static void SetFlags(byte[] region, int x, int y, CollisionMask flags) =>
        BinaryPrimitives.WriteUInt32LittleEndian(region.AsSpan(24 + 74244 + 4 * (x * 64 + y)), (uint)flags);

    private sealed class MemorySource(Dictionary<string, byte[]> files) : IRegionSource
    {
        public Dictionary<string, byte[]> Files { get; } = files;
        public int ReadCount { get; private set; }
        public Action<string>? AfterRead { get; set; }

        public Stream OpenRead(string fileName)
        {
            ReadCount++;
            return Files.TryGetValue(fileName, out byte[]? bytes)
                ? new ObservedStream(bytes, () => AfterRead?.Invoke(fileName))
                : throw new FileNotFoundException(fileName);
        }
    }

    private sealed class ReplacingFileSource(string directory, string replacement) : IRegionSource
    {
        public int ReadCount { get; private set; }

        public Stream OpenRead(string fileName)
        {
            ReadCount++;
            string path = Path.Combine(directory, fileName);
            return fileName == RegionName
                ? new ReplacingFileStream(path, replacement)
                : File.OpenRead(path);
        }
    }

    private sealed class ReplacingFileStream(string path, string replacement)
        : FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)
    {
        private bool replaced;

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && !replaced)
            {
                File.Move(replacement, Name, overwrite: true);
                replaced = true;
            }
        }
    }

    private sealed class ObservedStream(byte[] bytes, Action afterRead) : MemoryStream(bytes, writable: false)
    {
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                afterRead();
            }
        }
    }
}
