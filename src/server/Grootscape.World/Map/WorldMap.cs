namespace Grootscape.World.Map;

/// <summary>An immutable snapshot of loaded static collision. Queries do not perform I/O.</summary>
public sealed class WorldMap
{
    private readonly Dictionary<RegionCoordinate, CollisionRegion> regions;

    private WorldMap(Dictionary<RegionCoordinate, CollisionRegion> regions) => this.regions = regions;

    public static WorldMap Empty { get; } = new([]);

    public int RegionCount => regions.Count;

    public static WorldMap Load(IRegionSource source, string catalogSha256, IEnumerable<RegionExpectation> expectedRegions)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(expectedRegions);
        var expected = new Dictionary<RegionCoordinate, RegionExpectation>();
        foreach (RegionExpectation item in expectedRegions)
        {
            if (!item.Coordinate.IsValid || !expected.TryAdd(item.Coordinate, item))
            {
                throw new InvalidDataException($"Invalid or duplicate expected region ({item.Coordinate.X}, {item.Coordinate.Y}).");
            }
        }

        if (expected.Count == 0)
        {
            throw new InvalidDataException("A configured build must contain at least one region.");
        }

        HashSet<uint> materials = VerifiedRegionReader.ReadCatalog(source, catalogSha256);
        var loaded = new Dictionary<RegionCoordinate, CollisionRegion>(expected.Count);
        foreach (RegionExpectation item in expected.Values)
        {
            loaded.Add(item.Coordinate, VerifiedRegionReader.ReadRegion(source, item, materials));
        }

        var map = new WorldMap(loaded);
        map.ValidateReciprocalWalls();
        return map;
    }

    public bool TryGetTile(WorldTile tile, out TileCollision collision)
    {
        if (tile.HasValidPlane && regions.TryGetValue(tile.Region, out CollisionRegion? region))
        {
            collision = new TileCollision(tile.Plane, region.GetFlags(tile.Plane, tile.LocalX, tile.LocalY));
            return true;
        }

        collision = default;
        return false;
    }

    public bool CanStep(WorldTile from, WorldTile to)
    {
        long dx = (long)to.X - from.X;
        long dy = (long)to.Y - from.Y;
        if (from.Plane != to.Plane || dx is < -1 or > 1 || dy is < -1 or > 1 ||
            (dx == 0 && dy == 0) || !TryGetTile(from, out TileCollision source) ||
            !TryGetTile(to, out TileCollision destination) || destination.IsBlocked ||
            !EdgeClear(source, destination, (int)dx, (int)dy))
        {
            return false;
        }

        if (dx == 0 || dy == 0)
        {
            return true;
        }

        // Each orthogonal neighbor must be open, and all four cardinal edges must be clear.
        return TryGetTile(new WorldTile(to.X, from.Y, from.Plane), out TileCollision horizontal) &&
            TryGetTile(new WorldTile(from.X, to.Y, from.Plane), out TileCollision vertical) &&
            !horizontal.IsBlocked && !vertical.IsBlocked &&
            EdgeClear(source, horizontal, (int)dx, 0) &&
            EdgeClear(source, vertical, 0, (int)dy) &&
            EdgeClear(horizontal, destination, 0, (int)dy) &&
            EdgeClear(vertical, destination, (int)dx, 0);
    }

    private static bool EdgeClear(TileCollision from, TileCollision to, int dx, int dy) =>
        (from.Flags & Direction(dx, dy)) == 0 && (to.Flags & Direction(-dx, -dy)) == 0;

    private static CollisionFlags Direction(int dx, int dy) => (dx, dy) switch
    {
        (-1, 1) => CollisionFlags.NorthWest,
        (0, 1) => CollisionFlags.North,
        (1, 1) => CollisionFlags.NorthEast,
        (1, 0) => CollisionFlags.East,
        (1, -1) => CollisionFlags.SouthEast,
        (0, -1) => CollisionFlags.South,
        (-1, -1) => CollisionFlags.SouthWest,
        (-1, 0) => CollisionFlags.West,
        _ => throw new ArgumentOutOfRangeException(nameof(dx))
    };

    private void ValidateReciprocalWalls()
    {
        foreach (CollisionRegion region in regions.Values)
        {
            for (int plane = 0; plane < WorldTile.PlaneCount; plane++)
            {
                for (int x = 0; x < RegionCoordinate.Size; x++)
                {
                    for (int y = 0; y < RegionCoordinate.Size; y++)
                    {
                        var tile = new WorldTile(region.Coordinate.X * RegionCoordinate.Size + x, region.Coordinate.Y * RegionCoordinate.Size + y, plane);
                        CollisionFlags flags = region.GetFlags(plane, x, y);
                        for (int dx = 0; dx <= 1; dx++)
                        {
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                if (dx == 0 && dy != 1)
                                {
                                    continue;
                                }

                                long nx = (long)tile.X + dx;
                                long ny = (long)tile.Y + dy;
                                if (nx is < int.MinValue or > int.MaxValue || ny is < int.MinValue or > int.MaxValue ||
                                    !TryGetTile(new WorldTile((int)nx, (int)ny, plane), out TileCollision other))
                                {
                                    continue;
                                }

                                uint forward = (uint)Direction(dx, dy);
                                uint reverse = (uint)Direction(-dx, -dy);
                                if ((((uint)flags & forward) != 0) != (((uint)other.Flags & reverse) != 0) ||
                                    (((uint)flags & (forward << 9)) != 0) != (((uint)other.Flags & (reverse << 9)) != 0))
                                {
                                    throw new InvalidDataException($"Region ({region.Coordinate.X}, {region.Coordinate.Y}), plane {plane}, tile ({x}, {y}): Nonreciprocal collision flags.");
                                }
                            }
                        }
                    }
                }
            }
        }
    }
}
