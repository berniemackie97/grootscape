using Xunit;

namespace Grootscape.RegionCompiler.Tests;

public sealed class BuildPublicationTests
{
    [Fact]
    public void DelayedOlderBuildCannotReplaceNewerBuild()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string destination = Path.Combine(root.FullName, "output");
            string olderStaging;
            using (var older = BuildPublication.Create(destination))
            {
                olderStaging = older.StagingDirectory;
                File.WriteAllText(Path.Combine(olderStaging, "region.grg"), "older");
                using var newer = BuildPublication.Create(destination);
                File.WriteAllText(Path.Combine(newer.StagingDirectory, "region.grg"), "newer");
                newer.Publish();

                Assert.ThrowsAny<IOException>(older.Publish);
                Assert.Equal("newer", File.ReadAllText(Path.Combine(destination, "region.grg")));
            }

            Assert.False(Directory.Exists(olderStaging));
            Assert.Equal("newer", File.ReadAllText(Path.Combine(destination, "region.grg")));
            Assert.Single(Directory.GetFileSystemEntries(root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void AbandonedBuildRemovesStagingWithoutPublishing()
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            string destination = Path.Combine(root.FullName, "output");
            using (var publication = BuildPublication.Create(destination))
            {
                File.WriteAllText(Path.Combine(publication.StagingDirectory, "partial.grg"), "partial");
            }

            Assert.Empty(Directory.GetFileSystemEntries(root.FullName));
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
