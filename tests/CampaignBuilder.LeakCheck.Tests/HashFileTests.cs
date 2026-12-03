namespace CampaignBuilder.LeakCheck.Tests;

public class HashFileTests
{
    private const string HashFile = "tools/LeakCheck/nonsrd-names.sha256";

    [Fact]
    public void AMissingHashFileIsAToolError()
    {
        using TempRepo repo = FolderWithAllowList();
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("hash file was not found", result.Stderr);
    }

    [Fact]
    public void AnUnreadableHashFileIsAToolError()
    {
        using TempRepo repo = FolderWithAllowList();
        Directory.CreateDirectory(repo.PathOf(HashFile)); // a folder where the file should be
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("hash file could not be read", result.Stderr);
    }

    [Fact]
    public void AHashFileWithNoHashesIsAToolError()
    {
        using TempRepo repo = FolderWithAllowList();
        repo.WriteFile(HashFile, "# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# name-count: 0\n# hash-count: 0\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("holds no hashes", result.Stderr);
    }

    [Theory]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# name-count: 1\n# hash-count: 1\n")]
    [InlineData("# format-version: 2\n# normalization-version: 1\n# max-words: 2\n# count: 1\n")]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# name-count: 1\n# hash-count: 5\n")]
    public void AHashFileWithABadHeaderIsAToolError(string header)
    {
        using TempRepo repo = FolderWithAllowList();
        repo.WriteFile(HashFile, header + NameNormalizer.HashNormalized("brannoch") + "\n");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("the hash file", result.Stderr);
    }

    [Fact]
    public void AScanWithAMissingHashFileIsAToolError()
    {
        using var repo = new TempRepo();
        repo.WriteFile("tools/LeakCheck/allow-list.txt", "\n");
        repo.WriteFile("notes.txt", "hello\n");
        repo.Git("add", "-A");
        CliResult result = LeakCheckRunner.Run(repo.Root, ["scan", "staged"]);
        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("hash file was not found", result.Stderr);
    }

    private static TempRepo FolderWithAllowList()
    {
        var repo = new TempRepo(initGit: false);
        repo.WriteFile("tools/LeakCheck/allow-list.txt", "\n");
        return repo;
    }
}
