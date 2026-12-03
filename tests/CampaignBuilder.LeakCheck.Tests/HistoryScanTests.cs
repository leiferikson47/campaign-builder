namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>scan range: the authorship rule on commit messages, and the full-history form that includes the root commit.</summary>
public class HistoryScanTests
{
    [Fact]
    public void ScanRangeFindsAnAuthorshipTrailerInACommitMessage()
    {
        using var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.CommitAll("base");
        string baseCommit = repo.Git("rev-parse", "HEAD").Trim();
        repo.WriteFile("notes.txt", "nothing to see\n");
        repo.Git("add", "-A");
        repo.Git("commit", "-q", "-m", "Add notes\n\nCo-Authored-By: Someone <someone@example.invalid>");
        string head = repo.Git("rev-parse", "--short=7", "HEAD").Trim();

        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "range", baseCommit, "HEAD"]);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains($"commit {head} message:3 rule: authorship", result.Stdout);
        Assert.DoesNotContain("someone@example.invalid", result.Stdout);
    }

    [Fact]
    public void ScanRangeAllIncludesTheRootCommit()
    {
        using var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.WriteFile("notes.txt", "Brannoch\n");
        repo.CommitAll("base");
        string root = repo.Git("rev-parse", "--short=7", "HEAD").Trim();
        repo.WriteFile("notes.txt", "nothing to see\n");
        repo.CommitAll("clean up");

        CliResult lastCommitOnly = LeakCheckRunner.Run(repo.Root, ["scan", "range", "HEAD~1", "HEAD"]);
        CliResult fullHistory = LeakCheckRunner.Run(repo.Root, ["scan", "range", "--all", "HEAD"]);

        Assert.Equal(Cli.Clean, lastCommitOnly.ExitCode);
        Assert.Equal(Cli.Findings, fullHistory.ExitCode);
        Assert.Contains($"commit {root} notes.txt:1:1 length=8", fullHistory.Stdout);
        OutputAssert.HoldsNoPlantedName(fullHistory);
    }
}
