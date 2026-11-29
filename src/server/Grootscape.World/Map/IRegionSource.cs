namespace Grootscape.World.Map;

/// <summary>Opens a stream for one file in the selected local build. The caller owns the stream.</summary>
public interface IRegionSource
{
    Stream OpenRead(string fileName);
}

/// <summary>Expected region identity and digest from trusted configuration, not the source directory.</summary>
public sealed record RegionExpectation(RegionCoordinate Coordinate, string Sha256);
