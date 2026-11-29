using System.Collections.Immutable;

namespace Grootscape.RegionCompiler;

public sealed class CompilerOptions
{
    public CompilerOptions(string materialCatalogPath, ImmutableArray<string> regionPaths, string outputDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(materialCatalogPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);

        if (regionPaths.IsDefaultOrEmpty)
        {
            throw new ArgumentException("At least one region path is required.", nameof(regionPaths));
        }

        if (regionPaths.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Region paths must not be null, empty or whitespace.", nameof(regionPaths));
        }

        MaterialCatalogPath = materialCatalogPath;
        RegionPaths = regionPaths;
        OutputDirectory = outputDirectory;
    }

    public string MaterialCatalogPath { get; }
    public ImmutableArray<string> RegionPaths { get; }
    public string OutputDirectory { get; }
}
