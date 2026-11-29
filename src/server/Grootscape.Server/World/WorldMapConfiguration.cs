using Grootscape.World.Map;

namespace Grootscape.Server.World;

internal sealed class WorldMapConfiguration
{
    public string Directory { get; set; } = string.Empty;
    public string CatalogSha256 { get; set; } = string.Empty;
    public RegionConfiguration[] Regions { get; set; } = [];

    public static WorldMap Load(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection("WorldMap");
        if (!section.Exists())
        {
            return WorldMap.Empty;
        }

        WorldMapConfiguration options = section.Get<WorldMapConfiguration>() ?? throw new InvalidDataException("Invalid WorldMap configuration.");
        ArgumentException.ThrowIfNullOrWhiteSpace(options.Directory);
        string directory = Path.GetFullPath(options.Directory);
        return WorldMap.Load(new DirectoryRegionSource(directory), options.CatalogSha256,
            options.Regions.Select(region => region.ToExpectation()));
    }

    public sealed class RegionConfiguration
    {
        public int? X { get; set; }
        public int? Y { get; set; }
        public string Sha256 { get; set; } = string.Empty;

        public RegionExpectation ToExpectation()
        {
            if (X is not int x || Y is not int y)
            {
                throw new InvalidDataException("Each configured region requires both X and Y coordinates.");
            }

            return new RegionExpectation(new RegionCoordinate(x, y), Sha256);
        }
    }

    private sealed class DirectoryRegionSource(string directory) : IRegionSource
    {
        public Stream OpenRead(string fileName) => File.OpenRead(Path.Combine(directory, fileName));
    }
}
