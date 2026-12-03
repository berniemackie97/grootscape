namespace Grootscape.World.Map;

public readonly record struct RegionCoordinate(int X, int Y)
{
    public const int Size = 64;
    public const int Minimum = int.MinValue / Size;
    public const int Maximum = int.MaxValue / Size;

    public bool IsValid => X is >= Minimum and <= Maximum && Y is >= Minimum and <= Maximum;
}

public readonly record struct WorldTile(int X, int Y, int Plane)
{
    public const int PlaneCount = 4;

    public RegionCoordinate Region => new(X >> 6, Y >> 6);
    public int LocalX => X & 63;
    public int LocalY => Y & 63;
    public bool HasValidPlane => Plane is >= 0 and < PlaneCount;
}
