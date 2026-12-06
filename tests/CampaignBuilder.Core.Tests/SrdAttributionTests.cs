using System.Security.Cryptography;
using System.Text;

namespace CampaignBuilder.Core.Tests;

// SRD 5.1's attribution statement, checked byte for byte against its single source
// (design doc 1.4, SRD attribution; SRD 5.1 p.1). No trimming and no normalization:
// a "fixed" quote mark, a BOM, a final newline or a wrapped line all fail.
public class SrdAttributionTests
{
    private const string SourcePath = "src/CampaignBuilder.Core/Licensing/srd-5.1-attribution.txt";
    private const int ExpectedByteCount = 352;
    private const string ExpectedSha256 = "fe6f4d81a21fc59660294af4729cfc6a505f3b01f474e5074553492ba3cfc3fe";

    [Fact]
    public void Source_is_the_checked_statement()
    {
        byte[] source = ReadRepoFile(SourcePath);
        string actualSha256 = Convert.ToHexStringLower(SHA256.HashData(source));

        Assert.True(source.Length == ExpectedByteCount && actualSha256 == ExpectedSha256,
            $"{SourcePath} is {source.Length} bytes with SHA-256 {actualSha256}; expected {ExpectedByteCount} bytes " +
            $"with SHA-256 {ExpectedSha256}. A BOM, a final newline, a carriage return or a changed quote mark each cause this.");
    }

    [Fact]
    public void Notice_holds_the_statement_once_on_a_line_of_its_own()
    {
        byte[] source = ReadRepoFile(SourcePath);
        byte[] notice = ReadRepoFile("NOTICE");

        List<int> starts = FindAll(notice, source);
        Assert.True(starts.Count == 1,
            $"NOTICE holds SRD 5.1's attribution statement {starts.Count} time(s), byte for byte; expected exactly once. " +
            $"Copy it unchanged from {SourcePath}.");

        int start = starts[0];
        int end = start + source.Length;
        bool startsLine = start == 0 || notice[start - 1] == (byte)'\n';
        bool endsLine = end == notice.Length || notice[end] == (byte)'\n';
        Assert.True(startsLine && endsLine,
            "In NOTICE, SRD 5.1's attribution statement must stand on a line of its own, with nothing else on that line.");
    }

    [Theory]
    [InlineData("NOTICE")]
    [InlineData("README.md")]
    public void Publisher_is_named_only_inside_the_statement(string repoFile)
    {
        string statement = Encoding.UTF8.GetString(ReadRepoFile(SourcePath));
        string text = Encoding.UTF8.GetString(ReadRepoFile(repoFile));
        string outside = text.Replace(statement, string.Empty, StringComparison.Ordinal);
        int at = outside.IndexOf("Wizards", StringComparison.OrdinalIgnoreCase);

        Assert.True(at < 0,
            $"{repoFile} names Wizards outside SRD 5.1's attribution statement (character {at} once the statement is removed). " +
            "SRD 5.1 p.1 asks that the publisher be credited in no other way.");
    }

    private static List<int> FindAll(byte[] haystack, byte[] needle)
    {
        var starts = new List<int>();
        if (needle.Length == 0)
        {
            return starts;
        }

        int from = 0;
        while (from <= haystack.Length - needle.Length)
        {
            int index = new ReadOnlySpan<byte>(haystack, from, haystack.Length - from).IndexOf(new ReadOnlySpan<byte>(needle));
            if (index < 0)
            {
                break;
            }

            starts.Add(from + index);
            from += index + needle.Length;
        }

        return starts;
    }

    private static byte[] ReadRepoFile(string relativePath)
    {
        string path = Path.Combine(FindRepoRoot(), relativePath);
        Assert.True(File.Exists(path), $"'{relativePath}' not found at '{path}', so nothing could be checked.");
        return File.ReadAllBytes(path);
    }

    // Walks up from the test's output folder to the folder holding global.json (the repo root).
    private static string FindRepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "global.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No global.json found above '{AppContext.BaseDirectory}'; cannot locate the repo root.");
    }
}
