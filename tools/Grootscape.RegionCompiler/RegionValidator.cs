namespace Grootscape.RegionCompiler;

internal static class RegionValidator
{
    private static readonly (int X, int Y)[] Directions =
    [
        (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0)
    ];

    public static void Validate(Dictionary<(int X, int Y), RegionData> regions)
    {
        foreach (RegionData region in regions.Values)
        {
            for (int plane = 0; plane < RegionData.PlaneCount; plane++)
            {
                ValidateBorders(region, plane, regions);
                ValidateCollision(region, plane, regions);
            }
        }
    }

    private static void ValidateBorders(RegionData region, int plane, Dictionary<(int X, int Y), RegionData> regions)
    {
        int[] heights = region.Planes[plane].Heights;
        for (int dx = 0; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if ((dx == 0 && dy != 1) || !regions.TryGetValue((region.X + dx, region.Y + dy), out RegionData? neighbor))
                {
                    continue;
                }

                int[] other = neighbor.Planes[plane].Heights;
                int minX = dx == 1 ? RegionData.Size : 0;
                int minY = dy == 1 ? RegionData.Size : 0;
                int maxY = dy == -1 ? 0 : RegionData.Size;
                for (int x = minX; x <= RegionData.Size; x++)
                {
                    for (int y = minY; y <= maxY; y++)
                    {
                        int otherX = x - dx * RegionData.Size;
                        int otherY = y - dy * RegionData.Size;
                        if (heights[x * RegionData.VertexSize + y] != other[otherX * RegionData.VertexSize + otherY])
                        {
                            throw new InvalidDataException($"{region.Source}: plane {plane}, vertex ({x}, {y}): Border height differs from {neighbor.Source}.");
                        }
                    }
                }
            }
        }
    }

    private static void ValidateCollision(RegionData region, int plane, Dictionary<(int X, int Y), RegionData> regions)
    {
        Tile[] tiles = region.Planes[plane].Tiles;
        for (int x = 0; x < RegionData.Size; x++)
        {
            for (int y = 0; y < RegionData.Size; y++)
            {
                uint flags = tiles[x * RegionData.Size + y].Collision;
                for (int direction = 0; direction < Directions.Length; direction++)
                {
                    (int dx, int dy) = Directions[direction];
                    int nx = x + dx;
                    int ny = y + dy;
                    int rx = region.X;
                    int ry = region.Y;
                    if (nx < 0)
                    {
                        rx--;
                        nx += RegionData.Size;
                    }
                    if (ny < 0)
                    {
                        ry--;
                        ny += RegionData.Size;
                    }
                    if (nx == RegionData.Size)
                    {
                        rx++;
                        nx = 0;
                    }
                    if (ny == RegionData.Size)
                    {
                        ry++;
                        ny = 0;
                    }

                    if (!regions.TryGetValue((rx, ry), out RegionData? neighbor))
                    {
                        continue;
                    }

                    uint other = neighbor.Planes[plane].Tiles[nx * RegionData.Size + ny].Collision;
                    int opposite = (direction + 4) % 8;
                    if (((flags >> direction) & 1) != ((other >> opposite) & 1) ||
                        ((flags >> (direction + 9)) & 1) != ((other >> (opposite + 9)) & 1))
                    {
                        throw new InvalidDataException($"{region.Source}: plane {plane}, tile ({x}, {y}): Nonreciprocal collision flags with {neighbor.Source}, tile ({nx}, {ny}).");
                    }
                }
            }
        }
    }
}
