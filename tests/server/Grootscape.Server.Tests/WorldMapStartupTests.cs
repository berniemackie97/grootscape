using Grootscape.World;
using Grootscape.World.Map;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Grootscape.Server.Tests;

public sealed class WorldMapStartupTests
{
    [Fact]
    public async Task LoadsConfiguredWorldBeforeServingTraffic()
    {
        await using var factory = new ServerFactory();
        await using var configured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(Settings())));
        using HttpClient client = configured.CreateClient();
        GameWorld world = configured.Services.GetRequiredService<GameWorld>();

        Assert.Equal(1, world.Map.RegionCount);
        Assert.True(world.Map.CanStep(new WorldTile(-60, 4, 0), new WorldTile(-59, 4, 0)));
    }

    [Fact]
    public async Task RejectsInvalidConfiguredBuildAtStartup()
    {
        await using var factory = new ServerFactory();
        Dictionary<string, string?> settings = Settings();
        settings["WorldMap:CatalogSha256"] = new string('0', 64);
        await using var configured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings)));

        Assert.Throws<InvalidDataException>(() => configured.CreateClient());
    }

    [Fact]
    public async Task RejectsMissingRegionCoordinatesAtStartup()
    {
        await using var factory = new ServerFactory();
        Dictionary<string, string?> settings = Settings();
        settings.Remove("WorldMap:Regions:0:Y");
        await using var configured = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings)));

        Assert.Throws<InvalidDataException>(() => configured.CreateClient());
    }

    private static Dictionary<string, string?> Settings() => new(StringComparer.Ordinal)
    {
        ["WorldMap:Directory"] = Path.Combine(AppContext.BaseDirectory, "WorldFixture"),
        ["WorldMap:CatalogSha256"] = "d295b67bd6d5c4791cb2b2a094ebf6363e785456eded4721c9ec0fbb627d0ef7",
        ["WorldMap:Regions:0:X"] = "-1",
        ["WorldMap:Regions:0:Y"] = "0",
        ["WorldMap:Regions:0:Sha256"] = "098cdda6e14ff0730a8073d515610e20a4793d2add6086d9b13a3ce2324a887c"
    };
}
