using System.Collections.Immutable;
using Xunit;

namespace Grootscape.RegionCompiler.Tests;

public sealed class CompilerOptionsTests
{
    [Fact]
    public void PreservesValidArguments()
    {
        ImmutableArray<string> regions = ["first.json", "second.json"];
        var options = new CompilerOptions("materials.json", regions, "output");

        Assert.Equal("materials.json", options.MaterialCatalogPath);
        Assert.Equal(regions, options.RegionPaths);
        Assert.Equal("output", options.OutputDirectory);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void RejectsInvalidSinglePaths(string? path)
    {
        Assert.ThrowsAny<ArgumentException>(() => new CompilerOptions(path!, ["region.json"], "output"));
        Assert.ThrowsAny<ArgumentException>(() => new CompilerOptions("materials.json", ["region.json"], path!));
    }

    [Fact]
    public void RejectsDefaultAndEmptyRegions()
    {
        Assert.Throws<ArgumentException>("regionPaths", () => new CompilerOptions("materials.json", default, "output"));
        Assert.Throws<ArgumentException>("regionPaths", () => new CompilerOptions("materials.json", [], "output"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void RejectsInvalidRegionPaths(string? path)
    {
        Assert.Throws<ArgumentException>("regionPaths", () => new CompilerOptions("materials.json", ["region.json", path!], "output"));
    }
}
