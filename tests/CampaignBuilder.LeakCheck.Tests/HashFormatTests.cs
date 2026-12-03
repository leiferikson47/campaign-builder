namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>Hash file format version 2: joined forms, its header, and the errors it can raise.</summary>
public class HashFormatTests
{
    private const string HashFilePath = "tools/LeakCheck/nonsrd-names.sha256";

    [Fact]
    public void BuildHashesWritesAVersion2HeaderAndAJoinedLine()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteFile("names.txt", "Brannoch\nOssivane Thrum\n");
        repo.WriteFile("allow.txt", "\n");

        CliResult result = BuildHashes(repo);

        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("hashes written: 2", result.Stdout);
        Assert.Contains("joined forms written: 1", result.Stdout);
        OutputAssert.HoldsNoPlantedName(result);

        string[] lines = File.ReadAllLines(repo.PathOf("out.sha256"));
        Assert.StartsWith("# LeakCheck hash file.", lines[0]);
        Assert.Equal(
            ["# format-version: 2", "# normalization-version: 2", "# max-words: 2", "# name-count: 2", "# hash-count: 3"],
            lines[1..6]);
        Assert.Contains(Hash("ossivanethrum") + " joined", lines);

        HashFile written = HashFile.Load(repo.PathOf("out.sha256"));
        Assert.Equal(2, written.Hashes.Count);
        Assert.Equal(Hash("ossivanethrum"), Assert.Single(written.JoinedHashes));
    }

    [Theory]
    [InlineData("Ossivanethrum")]
    [InlineData("Ossi Vanethrum")]
    public void AJoinedFormThatIsAllowListedIsNotWritten(string allowed)
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteFile("names.txt", "Brannoch\nOssivane Thrum\n");
        repo.WriteFile("allow.txt", allowed + "\n");

        CliResult result = BuildHashes(repo);

        Assert.Equal(Cli.Clean, result.ExitCode);
        Assert.Contains("hashes written: 2", result.Stdout);
        Assert.Contains("joined forms written: 0", result.Stdout);
        Assert.Empty(HashFile.Load(repo.PathOf("out.sha256")).JoinedHashes);
    }

    [Theory]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# name-count: 1\n# hash-count: 3\n", " joined")]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# hash-count: 2\n", " joined")]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# name-count: 1\n# count: 2\n", " joined")]
    [InlineData("# format-version: 2\n# normalization-version: 2\n# max-words: 2\n# name-count: 1\n# hash-count: 2\n", " spliced")]
    [InlineData("# format-version: 1\n# normalization-version: 1\n# max-words: 2\n# count: 2\n", " joined")]
    [InlineData("# format-version: 3\n# normalization-version: 2\n# max-words: 2\n# name-count: 1\n# hash-count: 2\n", " joined")]
    public void ABadVersion2HashFileIsAToolError(string header, string marker)
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteFile("tools/LeakCheck/allow-list.txt", "\n");
        repo.WriteFile(HashFilePath, header + Hash("brannoch") + "\n" + Hash("ossivanethrum") + marker + "\n");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("the hash file", result.Stderr);
    }

    [Fact]
    public void AVersion1HashFileIsAToolErrorThatSaysToRebuild()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteFile("tools/LeakCheck/allow-list.txt", "\n");
        repo.WriteFile(HashFilePath, "# format-version: 1\n# normalization-version: 1\n# max-words: 1\n# count: 1\n" + Hash("brannoch") + "\n");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);

        Assert.Equal(Cli.ErrorOrBlock, result.ExitCode);
        Assert.Contains("rebuild the hashes", result.Stderr);
    }

    [Fact]
    public void ACapitalizedJoinedNameIsFoundThroughItsJoinedHash()
    {
        using var repo = new TempRepo(initGit: false);
        repo.WriteHashFile(Names.All);
        var matcher = new Matcher(HashFile.Load(repo.PathOf(HashFilePath)), new AllowList([]));

        Hit hit = Assert.Single(matcher.FindHits("see Ossivanethrum here"));

        Assert.Equal((1, 5, 13), (hit.Line, hit.Column, hit.Length));
    }

    private static CliResult BuildHashes(TempRepo repo) =>
        LeakCheckRunner.Run(repo.Root,
        [
            "build-hashes",
            "--names", repo.PathOf("names.txt"),
            "--allow", repo.PathOf("allow.txt"),
            "--out", repo.PathOf("out.sha256"),
        ]);

    private static string Hash(string normalizedName) => NameNormalizer.HashNormalized(normalizedName);
}
