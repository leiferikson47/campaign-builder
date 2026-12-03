namespace CampaignBuilder.LeakCheck.Tests;

/// <summary>The matcher's second pass (word parts), joined forms in any case, and the three-form canary.</summary>
public class SplitAndJoinedNameTests
{
    [Theory]
    [InlineData("see ossivanethrum here")]
    [InlineData("see Ossivanethrum here")]
    [InlineData("see OSSIVANETHRUM here")]
    public void FindsAJoinedNameInAnyCase(string text)
    {
        Hit hit = Assert.Single(MatcherFor(Names.All).FindHits(text));
        Assert.Equal((1, 5, 13), (hit.Line, hit.Column, hit.Length));
    }

    [Theory]
    [InlineData("the OssivaneThrum road", 5, 13)]
    [InlineData("var ossivaneThrum = 1;", 5, 13)]
    [InlineData("the ossivane-thrum road", 5, 14)]
    [InlineData("the Ossivane-Thrum road", 5, 14)]
    public void FindsCamelCaseAndHyphenatedNames(string text, int column, int length)
    {
        Hit hit = Assert.Single(MatcherFor(Names.All).FindHits(text));
        Assert.Equal((1, column, length), (hit.Line, hit.Column, hit.Length));
    }

    [Theory]
    [InlineData("xBrannoch", 2)]
    [InlineData("BrannochHall", 1)]
    [InlineData("Brannoch-like", 1)]
    [InlineData("theBrannochRoad", 4)]
    public void FindsACapitalizedOneWordNameSplitFromALongerWord(string text, int column)
    {
        Hit hit = Assert.Single(MatcherFor(Names.All).FindHits(text));
        Assert.Equal((1, column, 8), (hit.Line, hit.Column, hit.Length));
    }

    [Theory]
    [InlineData("xbrannoch")]
    [InlineData("brannoch-like")]
    [InlineData("the brannochHall")]
    public void IgnoresALowercaseOneWordNameSplitFromALongerWord(string text) =>
        Assert.Empty(MatcherFor(Names.All).FindHits(text));

    [Theory]
    [InlineData("Ossivane Thrum")]
    [InlineData("OssivaneThrum")]
    [InlineData("Brannoch")]
    public void ReportsEachNameOnceWhenBothPassesFindIt(string text) =>
        Assert.Single(MatcherFor(Names.All).FindHits(text));

    [Theory]
    [InlineData("ossivanethrum")]
    [InlineData("OssivaneThrum")]
    [InlineData("ossivane-thrum")]
    public void IgnoresAnAllowListedNameInItsJoinedForm(string text) =>
        Assert.Empty(MatcherFor(Names.All, allowed: ["Ossivane Thrum"]).FindHits(text));

    [Fact]
    public void AnAllowListedJoinedFormLeavesTheSpacedNameFlagged()
    {
        // A two-word allowed name whose words joined equal the hashed name's joined form.
        Matcher matcher = MatcherFor(Names.All, allowed: ["Ossi Vanethrum"]);
        Assert.Empty(matcher.FindHits("ossivanethrum"));
        Assert.Single(matcher.FindHits("Ossivane Thrum"));
    }

    [Fact]
    public void TheCanaryNeedsTheJoinedFormInTheHashFile()
    {
        using var repo = new TempRepo(initGit: false);
        HashBuildResult built = HashBuilder.Build([Cli.CanaryName()], new AllowList([]));
        Directory.CreateDirectory(repo.PathOf("tools/LeakCheck"));
        HashFile.Write(repo.PathOf("tools/LeakCheck/nonsrd-names.sha256"), built.SortedHashes, built.MaxWords);
        repo.WriteFile("tools/LeakCheck/allow-list.txt", "\n");

        CliResult result = LeakCheckRunner.Run(repo.Root, ["canary"]);

        Assert.Equal(Cli.Findings, result.ExitCode);
        Assert.Contains("canary NOT found: form(s) 3 of 3", result.Stdout);
        Assert.DoesNotContain("quillith", result.Stdout, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("varnmoor", result.Stdout, StringComparison.OrdinalIgnoreCase);
    }

    private static Matcher MatcherFor(string[] names, string[]? allowed = null)
    {
        HashBuildResult built = HashBuilder.Build(names, new AllowList([]));
        var hashFile = new HashFile(
            built.SortedHashes.ToHashSet(StringComparer.Ordinal),
            built.SortedJoinedHashes.ToHashSet(StringComparer.Ordinal),
            built.MaxWords);
        return new Matcher(hashFile, new AllowList(allowed ?? []));
    }
}
