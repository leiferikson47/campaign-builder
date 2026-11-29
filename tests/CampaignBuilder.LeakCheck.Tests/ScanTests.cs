using System.Text;

namespace CampaignBuilder.LeakCheck.Tests;

public class ScanTests
{
    [Fact]
    public void ScanStagedPassesCleanFiles()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "notes.txt", "nothing to see\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("0 finding(s)", result.Stdout);
    }

    [Fact]
    public void ScanStagedFindsAPlantedNameAndGivesOnlyItsPosition()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "notes.txt", "line one\nsee Ossivane Thrum here\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("notes.txt:2:5 length=14 hash=", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void ANameInAFilePathIsReportedWithoutThePath()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "docs/Brannoch.md", "clean\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("path of staged file #1:1:6 length=8", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BinaryFilesAreSkippedAndReported()
    {
        using TempRepo repo = NewRepo();
        repo.WriteBytes("data.bin", [.. Encoding.UTF8.GetBytes(Names.OneWord), 0, 1, 2]);
        repo.Git("add", "data.bin");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("skipped (binary): data.bin", result.Stdout);
    }

    [Fact]
    public void FilesOver5MBAreSkippedAndReported()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "big.txt", new string('a', RepoScanner.MaxFileBytes) + " Brannoch\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("skipped (over 5 MB): big.txt", result.Stdout);
    }

    [Fact]
    public void TheNeverCommitCheckReportsATrackedIgnoredFile()
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("secret.env", "KEY=1\n");
        repo.Git("add", "-f", "secret.env");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("never-commit: secret.env", result.Stdout);
    }

    [Fact]
    public void ScanTreeFindsANameInACommittedFile()
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("lore.md", "Brannoch\n");
        repo.CommitAll("add lore");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "tree"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("lore.md:1:1 length=8", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void ScanRangeFindsANameInACommitMessageAndInAChangedFile()
    {
        using TempRepo repo = NewRepo();
        string baseCommit = repo.Git("rev-parse", "HEAD").Trim();
        repo.WriteFile("a.txt", "clean\n");
        repo.Git("add", "-A");
        repo.Git("commit", "-q", "-m", "about ossivane thrum");
        repo.WriteFile("b.txt", "Brannoch\n");
        repo.CommitAll("clean message");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "range", baseCommit, "HEAD"]);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains(" message:1:7 length=14", result.Stdout);
        Assert.Contains(" b.txt:1:1 length=8", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void AStagedFileGitCannotReadIsAToolErrorThatDoesNotPrintItsPath()
    {
        using TempRepo repo = NewRepo();
        // Stage an entry whose content was never stored, so git cat-file answers "missing".
        repo.WriteFile("unsaved.txt", "never stored\n");
        string sha = repo.Git("hash-object", "unsaved.txt").Trim();
        File.Delete(repo.PathOf("unsaved.txt"));
        repo.Git("update-index", "--add", "--info-only", "--cacheinfo", $"100644,{sha},docs/Brannoch.md");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("staged file #1", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void ASkippedFileWhosePathHoldsANameIsShownByNumber()
    {
        using TempRepo repo = NewRepo();
        repo.WriteBytes("Brannoch.bin", [0, 1, 2]);
        repo.Git("add", "Brannoch.bin");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("skipped (binary): staged file #1", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void ANeverCommitFileWhosePathHoldsANameIsShownByNumber()
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("Brannoch.env", "KEY=1\n");
        repo.Git("add", "-f", "Brannoch.env");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("never-commit: ignored file #1", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void ScanRangeShowsAFileWhosePathHoldsANameByNumber()
    {
        using TempRepo repo = NewRepo();
        string baseCommit = repo.Git("rev-parse", "HEAD").Trim();
        repo.WriteFile("docs/Brannoch.md", "clean\n");
        repo.CommitAll("clean message");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "range", baseCommit, "HEAD"]);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Matches(@"path of commit [0-9a-f]{7} file #1:1:6 length=8", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.WriteFile(".gitignore", "*.env\n");
        repo.CommitAll("base");
        return repo;
    }

    private static void Stage(TempRepo repo, string path, string content)
    {
        repo.WriteFile(path, content);
        repo.Git("add", path);
    }
}
