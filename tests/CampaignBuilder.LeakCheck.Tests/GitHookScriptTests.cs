namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>The real .githooks/commit-msg and .githooks/pre-push scripts, run by git in a temp repo.</summary>
public class GitHookScriptTests
{
    private const string UnixOnly =
        "These tests run the sh hook scripts, which need a Unix shell; Git for Windows' hook runner is not tested.";

    private const string Zero = "0000000000000000000000000000000000000000";

    [UnixOnlyFact(UnixOnly)]
    public void CommitMsgPassesACleanMessage()
    {
        using TempRepo repo = NewRepo();
        using var hooks = new HookScripts(repo);
        Stage(hooks, "notes.txt", "nothing to see\n");

        ProcessResult result = hooks.Git("commit", "-q", "-m", "Add notes");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal("2", repo.Git("rev-list", "--count", "HEAD").Trim());
    }

    [UnixOnlyFact(UnixOnly)]
    public void CommitMsgBlocksATrailer()
    {
        using TempRepo repo = NewRepo();
        using var hooks = new HookScripts(repo);
        Stage(hooks, "notes.txt", "nothing to see\n");

        ProcessResult result = hooks.Git("commit", "-q", "-m", "Add notes", "-m", "Co-Authored-By: Someone <someone@example.invalid>");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("COMMIT_EDITMSG:3 rule: authorship", result.Output);
        Assert.DoesNotContain("someone@example.invalid", result.Output);
        Assert.Equal("1", repo.Git("rev-list", "--count", "HEAD").Trim());
    }

    [UnixOnlyFact(UnixOnly)]
    public void CommitMsgBlocksANameAndShowsOnlyItsPosition()
    {
        using TempRepo repo = NewRepo();
        using var hooks = new HookScripts(repo);
        Stage(hooks, "notes.txt", "nothing to see\n");

        ProcessResult result = hooks.Git("commit", "-q", "-m", "About Ossivane Thrum");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("COMMIT_EDITMSG:1:7 length=14", result.Output);
        HoldsNoPlantedName(result.Output);
    }

    [UnixOnlyFact(UnixOnly)]
    public void CommitMsgIgnoresTheDiffThatVerboseAdds()
    {
        using TempRepo repo = NewRepo();
        repo.Git("config", "core.editor", "true");
        using var hooks = new HookScripts(repo);
        Stage(hooks, "notes.txt", "Generated with Claude Code\n");

        ProcessResult result = hooks.Git("commit", "-q", "-v", "-e", "-m", "Add notes");

        Assert.True(result.ExitCode == 0, result.Output);
    }

    [UnixOnlyFact(UnixOnly)]
    public void CommitMsgSaysWhenDotnetIsMissing()
    {
        using TempRepo repo = NewRepo();
        using var hooks = new HookScripts(repo);

        ProcessResult result = hooks.RunWithoutDotnet("commit-msg", [".git/COMMIT_EDITMSG"]);

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("commit-msg: dotnet not found on PATH", result.Output);
    }

    [UnixOnlyFact(UnixOnly)]
    public void PrePushPassesANewBranchWithCleanCommits()
    {
        using TempRepo origin = NewOrigin();
        using TempRepo repo = NewRepo(origin);
        using var hooks = new HookScripts(repo);
        hooks.Git("switch", "-q", "-c", "feature");
        Stage(hooks, "notes.txt", "nothing to see\n");
        Assert.Equal(0, hooks.Git("commit", "-q", "-m", "Add notes").ExitCode);

        ProcessResult result = hooks.Git("push", "-q", "origin", "feature");

        Assert.True(result.ExitCode == 0, result.Output);
    }

    [UnixOnlyFact(UnixOnly)]
    public void PrePushBlocksANewBranchWithATrailerCommit()
    {
        using TempRepo origin = NewOrigin();
        using TempRepo repo = NewRepo(origin);
        using var hooks = new HookScripts(repo);
        hooks.Git("switch", "-q", "-c", "feature");
        Stage(hooks, "notes.txt", "nothing to see\n");
        hooks.Git("commit", "-q", "--no-verify", "-m", "Add notes", "-m", "Co-Authored-By: Someone <someone@example.invalid>");

        ProcessResult result = hooks.Git("push", "-q", "origin", "feature");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("message:3 rule: authorship", result.Output);
        Assert.DoesNotContain("someone@example.invalid", result.Output);
        Assert.Equal(string.Empty, origin.Git("branch", "--list", "feature").Trim());
    }

    [UnixOnlyFact(UnixOnly)]
    public void PrePushScansFromTheRemoteCommitOnAnExistingBranch()
    {
        using TempRepo origin = NewOrigin();
        using TempRepo repo = NewRepo(origin);
        using var hooks = new HookScripts(repo);
        hooks.Git("switch", "-q", "-c", "feature");
        Stage(hooks, "notes.txt", "nothing to see\n");
        hooks.Git("commit", "-q", "--no-verify", "-m", "Add notes", "-m", "Co-Authored-By: Someone <someone@example.invalid>");
        Assert.Equal(0, hooks.Git("push", "-q", "--no-verify", "origin", "feature").ExitCode);
        Stage(hooks, "more.txt", "still nothing\n");
        Assert.Equal(0, hooks.Git("commit", "-q", "-m", "Add more notes").ExitCode);

        ProcessResult result = hooks.Git("push", "-q", "origin", "feature");

        Assert.True(result.ExitCode == 0, result.Output);
    }

    [UnixOnlyFact(UnixOnly)]
    public void PrePushSkipsADeletedBranch()
    {
        using TempRepo origin = NewOrigin();
        using TempRepo repo = NewRepo(origin);
        using var hooks = new HookScripts(repo);
        hooks.Git("switch", "-q", "-c", "feature");
        Stage(hooks, "notes.txt", "nothing to see\n");
        Assert.Equal(0, hooks.Git("commit", "-q", "-m", "Add notes").ExitCode);
        Assert.Equal(0, hooks.Git("push", "-q", "origin", "feature").ExitCode);

        ProcessResult result = hooks.Git("push", "-q", "origin", "--delete", "feature");

        Assert.True(result.ExitCode == 0, result.Output);
        Assert.Equal(string.Empty, origin.Git("branch", "--list", "feature").Trim());
    }

    [UnixOnlyFact(UnixOnly)]
    public void PrePushSaysWhenDotnetIsMissing()
    {
        using TempRepo repo = NewRepo();
        using var hooks = new HookScripts(repo);
        string head = repo.Git("rev-parse", "HEAD").Trim();

        ProcessResult result = hooks.RunWithoutDotnet(
            "pre-push", ["origin", "/nowhere"], $"refs/heads/main {head} refs/heads/main {Zero}\n");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("pre-push: dotnet not found on PATH", result.Output);
    }

    // The setup commits and the first push happen before HookScripts sets core.hooksPath.
    private static TempRepo NewRepo(TempRepo? origin = null)
    {
        var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.CommitAll("base");
        if (origin is not null)
        {
            repo.Git("remote", "add", "origin", origin.Root);
            repo.Git("push", "-q", "origin", "main");
        }

        return repo;
    }

    private static TempRepo NewOrigin()
    {
        var origin = new TempRepo(initGit: false);
        origin.Git("init", "-q", "--bare");
        return origin;
    }

    private static void Stage(HookScripts hooks, string path, string content)
    {
        File.WriteAllText(Path.Combine(GitTop(hooks), path), content);
        Assert.Equal(0, hooks.Git("add", path).ExitCode);
    }

    private static string GitTop(HookScripts hooks) => hooks.Git("rev-parse", "--show-toplevel").Output.Trim();

    private static void HoldsNoPlantedName(string output)
    {
        foreach (string word in new[] { "brannoch", "ossivane", "thrum" })
        {
            Assert.DoesNotContain(word, output, StringComparison.OrdinalIgnoreCase);
        }
    }
}
