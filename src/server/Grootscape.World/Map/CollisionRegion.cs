namespace Grootscape.World.Map;

internal sealed class CollisionRegion(RegionCoordinate coordinate, CollisionFlags[] flags)
{
    internal const int TilesPerPlane = RegionCoordinate.Size * RegionCoordinate.Size;
    internal const int TileCount = TilesPerPlane * WorldTile.PlaneCount;

    public RegionCoordinate Coordinate { get; } = coordinate;

    public CollisionFlags GetFlags(int plane, int x, int y) =>
        flags[plane * TilesPerPlane + x * RegionCoordinate.Size + y];
}
