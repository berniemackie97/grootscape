namespace Grootscape.RegionCompiler;

internal sealed class BuildPublication : IDisposable
{
    private readonly string destination;
    private bool published;

    private BuildPublication(string destination, string stagingDirectory)
    {
        this.destination = destination;
        StagingDirectory = stagingDirectory;
    }

    public string StagingDirectory { get; }

    public static BuildPublication Create(string destination)
    {
        EnsureUnused(destination);
        string parent = Path.GetDirectoryName(destination) ?? throw new InvalidDataException("Output must be a new directory, not a volume root.");
        Directory.CreateDirectory(parent);
        string staging = Path.Combine(parent, $".region-build-{Guid.NewGuid():N}");
        using var claim = new FileStream(staging + ".claim", FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose);
        EnsureUnused(staging);
        Directory.CreateDirectory(staging);
        return new BuildPublication(destination, staging);
    }

    public static void EnsureUnused(string path)
    {
        if (Path.Exists(path))
        {
            throw new IOException($"Output already exists: {path}.");
        }
    }

    public void Publish()
    {
        EnsureUnused(destination);
        Directory.Move(StagingDirectory, destination);
        published = true;
    }

    public void Dispose()
    {
        if (!published && Directory.Exists(StagingDirectory))
        {
            Directory.Delete(StagingDirectory, recursive: true);
        }
    }
}
