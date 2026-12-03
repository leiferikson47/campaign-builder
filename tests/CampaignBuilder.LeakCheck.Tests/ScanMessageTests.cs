namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>scan message: names and the authorship rule in a commit message file.</summary>
public class ScanMessageTests
{
    [Fact]
    public void FindsANameAndGivesOnlyItsPosition()
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("msg.txt", "Add notes\n\nAbout Ossivane Thrum.\n");

        CliResult result = ScanMessage(repo);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("msg.txt:3:7 length=14", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Theory]
    [InlineData("Add notes\n\nCo-Authored-By: Someone <someone@example.invalid>\n", 3)]
    [InlineData("Add notes\n\n   co-authored-by: Someone <someone@example.invalid>\n", 3)]
    [InlineData("Add notes\r\n\r\nCo-Authored-By: Someone <someone@example.invalid>\r\n", 3)]
    [InlineData("Add notes\n\nCLAUDE-SESSION: https://example.invalid/session\n", 3)]
    [InlineData("Add notes\n\nGenerated with Claude Code\n", 3)]
    [InlineData("Add notes, generated with claude code\n", 1)]
    public void FindsEachAuthorshipForm(string message, int line)
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("msg.txt", message);

        CliResult result = ScanMessage(repo);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains($"msg.txt:{line} rule: authorship", result.Stdout);
        Assert.Contains("\"rule: authorship\" finding means", result.Stdout);
        Assert.DoesNotContain("someone@example.invalid", result.Stdout);
        Assert.DoesNotContain("example.invalid/session", result.Stdout);
    }

    [Theory]
    [InlineData("Add notes\n")]
    [InlineData("Add notes\n\nNever add a Co-Authored-By: trailer.\n")]
    public void PassesACleanMessage(string message)
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("msg.txt", message);

        CliResult result = ScanMessage(repo);

        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("0 finding(s)", result.Stdout);
    }

    [Theory]
    [InlineData('#')]
    [InlineData(';')]
    public void IgnoresEverythingFromTheScissorsLineOn(char commentChar)
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("msg.txt",
            $"Add notes\n{commentChar} ------------------------ >8 ------------------------\n"
            + "diff --git a/x.txt b/x.txt\n+Generated with Claude Code\n+Brannoch\n");

        CliResult result = ScanMessage(repo);

        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void AMissingMessageFileIsAToolError()
    {
        using TempRepo repo = NewRepo();

        CliResult result = ScanMessage(repo);

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("commit message file was not found", result.Stderr);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo(initGit: false);
        repo.WriteHashFile(Names.All);
        return repo;
    }

    private static CliResult ScanMessage(TempRepo repo) =>
        LeakCheckRunner.Run(repo.Root, ["scan", "message", repo.PathOf("msg.txt")]);
}
