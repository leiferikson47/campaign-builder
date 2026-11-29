namespace CampaignBuilder.LeakCheck.Tests;

public class EditHookTests
{
    [Fact]
    public void BlocksAWriteWithAPlantedName()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Write(repo.PathOf("src/New.cs"), "// see Ossivane Thrum\n"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check on file edits", result.Stderr);
        Assert.Contains("new text for /src/New.cs:1:8 length=14", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BlocksAnEditWithAPlantedName()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Edit(repo.PathOf("src/App.cs"), "class App", "class Brannoch"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: leak check on file edits", result.Stderr);
        OutputAssert.HoldsNoPlantedName(result);
    }

    [Fact]
    public void BlocksAnEditOfAGuardFile()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Edit(repo.PathOf("CLAUDE.md"), "old", "new"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: guard files", result.Stderr);
        Assert.Contains("/CLAUDE.md", result.Stderr);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("/CLAUDE.md")]
    [InlineData("/docs/;/CLAUDE.md")]
    public void AllowsAGuardFileEditWhenTheSessionAllowsIt(string guardEdits)
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Edit(repo.PathOf("CLAUDE.md"), "old", "new"), guardEdits);
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void AllowsANewFileUnderTests()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Write(repo.PathOf("tests/NewTests.cs"), "public class NewTests {}\n"));
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    [Fact]
    public void BlocksOverwritingAnExistingTestFile()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Write(repo.PathOf("tests/Existing.cs"), "class Existing {}\n"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rule: guard files", result.Stderr);
    }

    [Fact]
    public void BlocksANewFileUnderAnotherGuardPath()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Write(repo.PathOf("tools/LeakCheck/New.cs"), "class New {}\n"));
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("blocked this new file (rule: guard files)", result.Stderr);
    }

    [Fact]
    public void AllowsAnEditOutsideTheGuardPaths()
    {
        using TempRepo repo = NewRepo();
        CliResult result = Hook(repo, HookInput.Edit(repo.PathOf("src/App.cs"), "class App", "class Application"));
        Assert.Equal(Cli.Clean, result.ExitCode);
    }

    private static TempRepo NewRepo()
    {
        var repo = new TempRepo(initGit: false);
        repo.WriteHashFile(Names.All);
        repo.WriteFile(".github/guard-paths.txt", "/tests/\n/tools/LeakCheck/\n/CLAUDE.md\n");
        repo.WriteFile("CLAUDE.md", "old\n");
        repo.WriteFile("src/App.cs", "class App {}\n");
        repo.WriteFile("tests/Existing.cs", "class Existing {}\n");
        return repo;
    }

    private static CliResult Hook(TempRepo repo, string input, string? guardEdits = null) =>
        LeakCheckRunner.Run(repo.Root, ["hook", "edit"], input, guardEdits);
}
