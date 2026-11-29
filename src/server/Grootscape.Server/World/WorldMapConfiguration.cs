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
            options.Regions.Select(region => new RegionExpectation(new RegionCoordinate(region.X, region.Y), region.Sha256)));
    }

    public sealed class RegionConfiguration
    {
        public int X { get; set; }
        public int Y { get; set; }
        public string Sha256 { get; set; } = string.Empty;
    }

    private sealed class DirectoryRegionSource(string directory) : IRegionSource
    {
        public Stream OpenRead(string fileName) => File.OpenRead(Path.Combine(directory, fileName));
    }
}
