namespace CampaignBuilder.LeakCheck.Tests;

public class CanaryTests
{
    [Fact]
    public void TheCanaryIsFoundWhenTheHashFileHoldsIt()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteHashFile([Cli.CanaryName(), Names.OneWord]);
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("canary found", result.Stdout);
    }

    [Fact]
    public void TheCanaryIsMissingWhenTheHashFileLacksIt()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteHashFile([Names.OneWord]);
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("canary NOT found", result.Stdout);
    }
}
