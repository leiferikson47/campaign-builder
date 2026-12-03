namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>
/// The hooks with Monitor and NotebookEdit input, built from those tools' schemas in Claude Code 2.1.334
/// (the hooks reference doesn't list their fields).
/// </summary>
public class MonitorAndNotebookEditTests
{
    [Fact]
    public void BlocksAMonitorCommandThatCopiesFromThePrivateDataFolder()
    {
        using TempRepo repo = ShellRepo();

        CliResult result = Shell(repo, HookInput.MonitorCommand("cp ~/Projects/campaign-builder-data/leakcheck/x.txt ./x.txt"));

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: no copies from the private data folder", result.Stderr);
    }

    [Fact]
    public void AllowsAHarmlessMonitorCommandAndAWebSocketWatch()
    {
        using TempRepo repo = ShellRepo();

        Assert.Equal(Cli.Clean, Shell(repo, HookInput.MonitorCommand("tail -f build.log")).ExitCode);
        Assert.Equal(Cli.Clean, Shell(repo, HookInput.MonitorWebSocket("wss://example.invalid/stream")).ExitCode);
    }

    [Fact]
    public void BlocksANotebookCellWithAPlantedName()
    {
        using TempRepo repo = EditRepo();

        CliResult result = Edit(repo, HookInput.NotebookEdit(repo.PathOf("notebooks/n.ipynb"), "see Brannoch here"));

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check on file edits", result.Stderr);
        Assert.Contains("new text for /notebooks/n.ipynb:1:5 length=8", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void AllowsACleanNotebookCell()
    {
        using TempRepo repo = EditRepo();

        CliResult result = Edit(repo, HookInput.NotebookEdit(repo.PathOf("notebooks/n.ipynb"), "nothing to see"));

        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void BlocksANotebookUnderAGuardPathUnlessTheSessionAllowsIt()
    {
        using TempRepo repo = EditRepo();
        string input = HookInput.NotebookEdit(repo.PathOf("tests/n.ipynb"), "nothing to see");

        CliResult blocked = Edit(repo, input);
        CliResult allowed = Edit(repo, input, guardEdits: "/tests/");

        Assert.Equal(Cli.ErrorOrBlock, blocked.ExitCode);
        Assert.Contains("rule: guard files", blocked.Stderr);
        Assert.Equal(Cli.Clean, allowed.ExitCode);
    }

    private static TempRepo ShellRepo()
    {
        var repo = new TempRepo(initGit: false);
        repo.WriteHashFile(Names.All);
        return repo;
    }

    private static TempRepo EditRepo()
    {
        var repo = new TempRepo(initGit: false);
        repo.WriteHashFile(Names.All);
        repo.WriteFile(".github/guard-paths.txt", "/tests/\n/tools/LeakCheck/\n");
        repo.WriteFile("tests/n.ipynb", "{}\n");
        return repo;
    }

    private static CliResult Shell(TempRepo repo, string input) =>
        LeakCheckRunner.Run(repo.Root, ["hook", "shell"], input);

    private static CliResult Edit(TempRepo repo, string input, string? guardEdits = null) =>
        LeakCheckRunner.Run(repo.Root, ["hook", "edit"], input, guardEdits);
}
