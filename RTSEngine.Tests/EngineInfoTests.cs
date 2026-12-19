using RTSEngine.Core;

namespace RTSEngine.Tests;

public class EngineInfoTests
{
    [Fact]
    [Trait("Category", "Diagnostics")]
    public void Version_ShouldBeSemanticVersion()
    {
        var parts = EngineInfo.Version.Split('.');
        Assert.Equal(3, parts.Length);
        Assert.All(parts, part => Assert.True(int.TryParse(part, out _),
            $"'{part}' is not a number in '{EngineInfo.Version}'"));
    }

    [Fact]
    [Trait("Category", "Diagnostics")]
    public void Version_ShouldMatchRootVersionFile()
    {
        // The constant and the VERSION file are two representations of the
        // same value; they change together in one commit, so a mismatch means
        // one of them was bumped without the other.
        var file = FindRootVersionFile();
        Assert.True(file is not null, "VERSION file not found above the test output directory.");
        var fromFile = File.ReadAllText(file!).Trim();
        Assert.Equal(EngineInfo.Version, fromFile);
    }

    private static string? FindRootVersionFile()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "VERSION");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
