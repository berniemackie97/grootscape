namespace Grootscape.RegionCompiler;

internal readonly record struct Material(uint Id, byte Red, byte Green, byte Blue, byte Alpha);

internal readonly record struct Tile(uint Underlay, uint Overlay, byte Shape, byte Rotation, uint Settings, uint Collision);

internal sealed record PlaneData(int[] Heights, Tile[] Tiles);

internal sealed record RegionData(string Source, int X, int Y, PlaneData[] Planes)
{
    public const int Size = 64;
    public const int VertexSize = Size + 1;
    public const int TileCount = Size * Size;
    public const int VertexCount = VertexSize * VertexSize;
    public const int PlaneCount = 4;
}
