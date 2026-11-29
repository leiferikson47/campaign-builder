namespace CampaignBuilder.LeakCheck.Tests;

public class MatcherTests
{
    [Theory]
    [InlineData("Brannochs were here")]
    [InlineData("xBrannoch")]
    [InlineData("Brannoch2")]
    [InlineData("Bran noch")]
    public void MatchesWholeWordsOnly(string text) =>
        Assert.Empty(MatcherFor(Names.All).FindHits(text));

    [Fact]
    public void FindsAWholeWordBetweenPunctuation()
    {
        Hit hit = Assert.Single(MatcherFor(Names.All).FindHits("(see Brannoch.)"));
        Assert.Equal((1, 6, 8), (hit.Line, hit.Column, hit.Length));
    }

    [Fact]
    public void MatchesAOneWordNameOnlyWhenCapitalized()
    {
        Matcher matcher = MatcherFor(Names.All);
        Assert.Empty(matcher.FindHits("a brannoch here"));
        Assert.Single(matcher.FindHits("a Brannoch here"));
    }

    [Theory]
    [InlineData("ossivane thrum")]
    [InlineData("OSSIVANE THRUM")]
    [InlineData("the Ossivane thrum")]
    public void MatchesAMultiWordNameInAnyCase(string text) =>
        Assert.Single(MatcherFor(Names.All).FindHits(text));

    [Fact]
    public void MatchesAMultiWordNameAcrossALineBreak()
    {
        Hit hit = Assert.Single(MatcherFor(Names.All).FindHits("intro\n  ossivane\r\nthrum rest"));
        Assert.Equal((2, 3, "ossivane\r\nthrum".Length), (hit.Line, hit.Column, hit.Length));
    }

    [Fact]
    public void TreatsCurlyApostrophesAndNonBreakingHyphensAsPlainOnes() =>
        Assert.Single(MatcherFor(["Ka'rith Vel-dor"]).FindHits("the Ka\u2019rith Vel\u2011dor road"));

    [Fact]
    public void TrimsQuotesAndHyphensAroundAWord() =>
        Assert.Single(MatcherFor(Names.All).FindHits("said '-Brannoch'-"));

    [Fact]
    public void IgnoresAHashedNameThatIsAllowListed()
    {
        Assert.Single(MatcherFor(Names.All).FindHits("Ossivane Thrum"));
        Assert.Empty(MatcherFor(Names.All, allowed: ["ossivane thrum"]).FindHits("Ossivane Thrum"));
    }

    private static Matcher MatcherFor(string[] names, string[]? allowed = null)
    {
        HashBuildResult built = HashBuilder.Build(names, new AllowList([]));
        var hashFile = new HashFile(built.SortedHashes.ToHashSet(StringComparer.Ordinal), built.MaxWords);
        return new Matcher(hashFile, new AllowList(allowed ?? []));
    }
}
