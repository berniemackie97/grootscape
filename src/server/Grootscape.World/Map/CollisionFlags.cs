namespace Grootscape.World.Map;

[Flags]
public enum CollisionFlags : uint
{
    None = 0,
    NorthWest = 0x1,
    North = 0x2,
    NorthEast = 0x4,
    East = 0x8,
    SouthEast = 0x10,
    South = 0x20,
    SouthWest = 0x40,
    West = 0x80,
    Object = 0x100,
    ProjectileNorthWest = 0x200,
    ProjectileNorth = 0x400,
    ProjectileNorthEast = 0x800,
    ProjectileEast = 0x1000,
    ProjectileSouthEast = 0x2000,
    ProjectileSouth = 0x4000,
    ProjectileSouthWest = 0x8000,
    ProjectileWest = 0x10000,
    ProjectileObject = 0x20000,
    FloorDecoration = 0x40000,
    Floor = 0x200000,
    Walls = 0xff,
    Blocked = Object | FloorDecoration | Floor,
    Supported = 0x27ffff
}

public readonly record struct TileCollision(int Plane, CollisionFlags Flags)
{
    public bool IsBlocked => (Flags & CollisionFlags.Blocked) != 0;
    public CollisionFlags Walls => Flags & CollisionFlags.Walls;
}
