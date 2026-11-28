using System.Xml.Linq;

namespace CampaignBuilder.Architecture.Tests;

public class CoreDependencyTests
{
    // Projects Core may reference, by project name. Empty: Core depends on nothing (dependencies point inward).
    private static readonly string[] AllowedCoreProjectReferences = [];

    [Fact]
    public void Core_references_only_allowed_projects()
    {
        string coreProjectPath = Path.Combine(
            FindRepoRoot(), "src", "CampaignBuilder.Core", "CampaignBuilder.Core.csproj");
        Assert.True(File.Exists(coreProjectPath),
            $"Core project file not found at '{coreProjectPath}', so nothing could be checked.");

        List<string> notAllowed = XDocument.Load(coreProjectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include") ?? "(ProjectReference with no Include)")
            .Where(include => !AllowedCoreProjectReferences.Contains(
                Path.GetFileNameWithoutExtension(include.Replace('\\', '/'))))
            .ToList();

        Assert.True(notAllowed.Count == 0,
            "Core references projects that are not on its allowed list: " + string.Join(", ", notAllowed));
    }

    // Walks up from the test's output folder to the folder holding global.json (the repo root).
    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No global.json found above '{AppContext.BaseDirectory}'; cannot locate the repo root.");
    }
}
