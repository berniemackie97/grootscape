namespace Grootscape.World.Map;

internal sealed class CollisionRegion(RegionCoordinate coordinate, CollisionMask[] flags)
{
    internal const int TilesPerPlane = RegionCoordinate.Size * RegionCoordinate.Size;
    internal const int TileCount = TilesPerPlane * WorldTile.PlaneCount;

    public RegionCoordinate Coordinate { get; } = coordinate;

    public CollisionMask GetFlags(int plane, int x, int y) =>
        flags[plane * TilesPerPlane + x * RegionCoordinate.Size + y];
}
