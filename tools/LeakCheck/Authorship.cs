namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The authorship rule: the owner is the only author. A line breaks it if it starts (after spaces,
/// in any case) with a co-author trailer or a session-link trailer, or if it holds the
/// generated-with line. It applies to commit messages and to gh pr and gh issue text, never to
/// file contents.
/// </summary>
public static class Authorship
{
    /// <summary>The rule name shown in findings.</summary>
    public const string RuleName = "authorship";

    private static readonly string[] TrailerPrefixes = ["Co-Authored-By:", "Claude-Session:"];

    private const string GeneratedLine = "Generated with Claude Code";

    /// <summary>
    /// Returns the 1-based numbers of the lines that break the rule, in order. With
    /// <paramref name="lineStartAfterQuote"/>, a trailer right after a " or ' also counts as being at
    /// a line start, because a shell command such as git commit -m "…" -m "…" puts a message line there.
    /// </summary>
    public static IReadOnlyList<int> FindLines(string text, bool lineStartAfterQuote = false)
    {
        var found = new List<int>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r');
            if (line.Contains(GeneratedLine, StringComparison.OrdinalIgnoreCase)
                || StartsWithTrailer(line)
                || (lineStartAfterQuote && HasTrailerAfterAQuote(line)))
            {
                found.Add(i + 1);
            }
        }

        return found;
    }

    private static bool StartsWithTrailer(string text)
    {
        string trimmed = text.TrimStart();
        return TrailerPrefixes.Any(prefix => trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasTrailerAfterAQuote(string line)
    {
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] is '"' or '\'' && StartsWithTrailer(line[(i + 1)..]))
            {
                return true;
            }
        }

        return false;
    }
}
