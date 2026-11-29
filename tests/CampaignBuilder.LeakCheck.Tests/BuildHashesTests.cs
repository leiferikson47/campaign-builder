namespace CampaignBuilder.LeakCheck.Tests;

public class BuildHashesTests
{
    [Fact]
    public void DropsBlankCommentAllowListedAndDuplicateLinesAndPrintsOnlyCounts()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteFile("names.txt", "# a comment\n\nBrannoch\nOssivane Thrum\nossivane   thrum\nGoristro\n");
        repo.WriteFile("allow.txt", "goristro\n");

        CliResult result = LeakCheckRunner.Run(repo.Root,
        [
            "build-hashes",
            "--names", repo.PathOf("names.txt"),
            "--allow", repo.PathOf("allow.txt"),
            "--out", repo.PathOf("out.sha256"),
        ]);

        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("lines read: 6", result.Stdout);
        Assert.Contains("blank or comment lines dropped: 2", result.Stdout);
        Assert.Contains("allow-listed names dropped: 1", result.Stdout);
        Assert.Contains("duplicates dropped: 1", result.Stdout);
        Assert.Contains("hashes written: 2", result.Stdout);
        Assert.Contains("max-words: 2", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);
        Assert.DoesNotContain("goristro", result.Stdout, StringComparison.OrdinalIgnoreCase);

        HashFile written = HashFile.Load(repo.PathOf("out.sha256"));
        Assert.Equal(2, written.Hashes.Count);
        Assert.Equal(2, written.MaxWords);
    }
}
