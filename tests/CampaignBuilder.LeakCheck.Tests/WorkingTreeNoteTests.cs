namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>The working-tree scan (used by hook shell before git add) notes each path it skips because it isn't a regular file.</summary>
public class WorkingTreeNoteTests
{
    [Fact]
    public void NotesAnUntrackedEmbeddedRepository()
    {
        using TempRepo repo = NewRepo();
        repo.Git("init", "-q", repo.PathOf("vendor/inner"));

        (Report report, string output) = ScanWorkingTree(repo);

        Assert.False(report.HasFindings);
        Assert.Contains("skipped (not a regular file: a directory, such as an embedded Git repository): vendor/inner/", output);
    }

    [UnixOnlyFact("Creating a symbolic link on Windows needs Developer Mode or administrator rights, so this test runs on macOS and Linux only.")]
    public void NotesASymbolicLinkToADirectory()
    {
        using TempRepo repo = NewRepo();
        Directory.CreateSymbolicLink(repo.PathOf("tools-link"), repo.PathOf("tools"));

        (Report report, string output) = ScanWorkingTree(repo);

        Assert.False(report.HasFindings);
        Assert.Contains("skipped (not a regular file: a symbolic link that doesn't point to a file): tools-link", output);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.CommitAll("base");
        return repo;
    }

    private static (Report Report, string Output) ScanWorkingTree(TempRepo repo)
    {
        var matcher = new Matcher(HashFile.Load(repo.PathOf("tools/LeakCheck/nonsrd-names.sha256")), new AllowList([]));
        var report = new Report();
        new RepoScanner(repo.Root, new Git(repo.Root), matcher).ScanWorkingTreeChanges(report);
        using var writer = new StringWriter();
        report.WriteTo(writer);
        return (report, writer.ToString());
    }
}
