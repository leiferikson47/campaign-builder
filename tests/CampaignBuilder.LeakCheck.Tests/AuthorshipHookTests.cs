namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>hook shell and the authorship rule: git commit and gh pr / gh issue text.</summary>
public class AuthorshipHookTests
{
    [Theory]
    [InlineData("git commit -m \"$(cat <<'EOF'\nAdd notes\n\nCo-Authored-By: Someone <someone@example.invalid>\nEOF\n)\"", 4)]
    [InlineData("git commit -m \"Add notes\" -m \"Co-Authored-By: Someone <someone@example.invalid>\"", 1)]
    [InlineData("git commit -m 'Add notes' -m 'claude-session: https://example.invalid/s'", 1)]
    [InlineData("git commit -m \"Add notes\n\nGenerated with Claude Code\"", 3)]
    public void BlocksACommitWhoseMessageBreaksTheRule(string command, int line)
    {
        using TempRepo repo = NewRepo();

        CliResult result = Hook(repo, command);

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check before commit", result.Stderr);
        Assert.Contains($"command text:{line} rule: authorship", result.Stderr);
        Assert.Contains("\"rule: authorship\" finding means", result.Stderr);
        Assert.DoesNotContain("someone@example.invalid", result.Stderr);
    }

    [Fact]
    public void BlocksGhPrTextHoldingTheGeneratedLine()
    {
        using TempRepo repo = NewRepo();

        CliResult result = Hook(repo, "gh pr create --title \"Notes\" --body \"Summary.\n\nGenerated with Claude Code\"");

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check on gh pr and gh issue text", result.Stderr);
        Assert.Contains("command text:3 rule: authorship", result.Stderr);
    }

    [Theory]
    [InlineData("git commit -m \"Explain why we never add a Co-Authored-By: trailer\"")]
    [InlineData("echo \"Co-Authored-By: Someone <someone@example.invalid>\"")]
    public void AllowsTextThatOnlyMentionsATrailerOrIsNotACommit(string command)
    {
        using TempRepo repo = NewRepo();

        CliResult result = Hook(repo, command);

        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo();
        repo.WriteHashFile(Names.All);
        repo.CommitAll("base");
        repo.WriteFile("notes.txt", "nothing to see\n");
        repo.Git("add", "notes.txt");
        return repo;
    }

    private static CliResult Hook(TempRepo repo, string command) =>
        LeakCheckRunner.Run(repo.Root, ["hook", "shell"], HookInput.Bash(command));
}
