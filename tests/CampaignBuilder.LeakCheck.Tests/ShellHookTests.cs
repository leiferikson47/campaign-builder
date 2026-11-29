using System.Text.Json.Nodes;

namespace CampaignBuilder.LeakCheck.Tests;

public class ShellHookTests
{
    [Fact]
    public void AllowsAHarmlessCommand()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Bash("git status"));
        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Equal(string.Empty, result.Stderr);
    }

    [Fact]
    public void AllowsACleanCommit()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "notes.txt", "nothing to see\n");
        CliResult result = Hook(repo, HookInput.Bash("git commit -m \"add notes\""));
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void BlocksACommitWithAPlantedNameStaged()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "notes.txt", "Brannoch\n");
        CliResult result = Hook(repo, HookInput.Bash("git commit -m \"add notes\""));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check before commit", result.Stderr);
        Assert.Contains("notes.txt:1:1 length=8", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BlocksAddAndCommitInOneCommandWhenAnUnstagedFileHasAName()
    {
        using TempRepo repo = NewRepo();
        repo.WriteFile("notes.txt", "Ossivane Thrum\n"); // not staged yet
        CliResult result = Hook(repo, HookInput.Bash("git add -A && git commit -m \"notes\""));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("notes.txt:1:1 length=14", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BlocksACommitWhoseMessageHasAName()
    {
        using TempRepo repo = NewRepo();
        Stage(repo, "notes.txt", "nothing to see\n");
        CliResult result = Hook(repo, HookInput.Bash("git commit -m \"about Ossivane Thrum\""));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("command text:1:", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BlocksAPushOfACommitWithAPlantedName()
    {
        using TempRepo repo = NewRepo();
        repo.Git("update-ref", "refs/remotes/origin/main", "HEAD");
        repo.WriteFile("lore.md", "Brannoch\n");
        repo.CommitAll("add lore");
        CliResult result = Hook(repo, HookInput.Bash("git push -u origin feature"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check before push", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void AllowsAPushOfCleanCommits()
    {
        using TempRepo repo = NewRepo();
        repo.Git("update-ref", "refs/remotes/origin/main", "HEAD");
        repo.WriteFile("notes.txt", "nothing to see\n");
        repo.CommitAll("add notes");
        CliResult result = Hook(repo, HookInput.Bash("git push -u origin feature"));
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Theory]
    [InlineData("cp ~/Projects/campaign-builder-data/leakcheck/x.txt .")]
    [InlineData("rsync -a $HOME/Projects/campaign-builder-data/ ./copy/")]
    [InlineData("cat /home/tester/Projects/campaign-builder-data/a.txt > notes.txt")]
    public void BlocksACopyFromThePrivateDataFolder(string command)
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Bash(command));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: no copies from the private data folder", result.Stderr);
    }

    [Fact]
    public void BlocksGhPrTextWithAName()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Bash("gh pr create --title \"Task\" --body \"mentions Ossivane Thrum\""));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check on gh pr and gh issue text", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void AllowsAMonitorWebSocketWatchAndBlocksAMonitorCallWithNothingToCheck()
    {
        using TempRepo repo = NewRepo();
        var watch = new JsonObject { ["ws"] = new JsonObject { ["url"] = "wss://example.invalid" } };
        Assert.Equal(Cli.Clean, Hook(repo, HookInput.Monitor(watch)).ExitCode);
        Assert.Equal(Cli.ErrorOrBlock, Hook(repo, HookInput.Monitor(new JsonObject { ["description"] = "x" })).ExitCode);
    }

    [Fact]
    public void MalformedInputIsABlock()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, "not json");
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("not valid JSON", result.Stderr);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.CommitAll("base");
        return repo;
    }

    private static void Stage(TempRepo repo, string path, string content)
    {
        repo.WriteFile(path, content);
        repo.Git("add", path);
    }

    private static CliResult Hook(TempRepo repo, string input) =>
        LeakCheckRunner.Run(repo.Root, ["hook", "shell"], input);
}
