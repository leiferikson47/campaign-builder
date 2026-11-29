namespace CampaignBuilder.LeakCheck.Tests;

public class CodeOwnersTests
{
    [Fact]
    public void PassesWhenEveryGuardPathIsOwnedAndTracked()
    {
        using TempRepo repo = NewRepo("/tests/ @example-owner\n/CLAUDE.md @example-owner\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["check-codeowners"]);
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void FailsWhenAGuardPathIsMissingFromCodeOwners()
    {
        using TempRepo repo = NewRepo("/tests/ @example-owner\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["check-codeowners"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("/CLAUDE.md has no CODEOWNERS line with an owner", result.Stdout);
    }

    [Fact]
    public void FailsWhenACodeOwnersLineHasNoOwner()
    {
        using TempRepo repo = NewRepo("/tests/ @example-owner\n/CLAUDE.md\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["check-codeowners"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("/CLAUDE.md has no CODEOWNERS line with an owner", result.Stdout);
    }

    [Fact]
    public void FailsWhenAGuardPathMatchesNoTrackedFile()
    {
        using TempRepo repo = NewRepo(
            "/tests/ @example-owner\n/CLAUDE.md @example-owner\n/docs/ @example-owner\n",
            guardPaths: "/tests/\n/CLAUDE.md\n/docs/\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["check-codeowners"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("/docs/ matches no tracked file", result.Stdout);
    }

    private static TempRepo NewRepo(string codeOwners, string guardPaths = "/tests/\n/CLAUDE.md\n")
    {
        var repo = new TempRepo();
        repo.WriteFile(".github/guard-paths.txt", guardPaths);
        repo.WriteFile(".github/CODEOWNERS", codeOwners);
        repo.WriteFile("CLAUDE.md", "rules\n");
        repo.WriteFile("tests/A.cs", "class A {}\n");
        repo.Git("add", "-A");
        return repo;
    }
}
