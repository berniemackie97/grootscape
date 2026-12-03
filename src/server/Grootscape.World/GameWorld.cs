using Grootscape.World.Map;

namespace Grootscape.World;

public sealed class GameWorld
{
    public GameWorld() : this(WorldMap.Empty)
    {
    }

    public GameWorld(WorldMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        Map = map;
    }

    public WorldMap Map { get; }

    public long CurrentTick
    {
        get; private set;
    }

    public void AdvanceTick() => CurrentTick++;
}
