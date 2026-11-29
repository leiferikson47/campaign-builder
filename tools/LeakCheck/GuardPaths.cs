namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Paths in the guard-path syntax: a leading / is the repo root, a trailing / means a folder
/// (everything under it), anything else is one file. No globs. Matching ignores case.
/// </summary>
public sealed class GuardPaths
{
    public GuardPaths(IEnumerable<string> entries)
    {
        Entries = entries.ToList();
        foreach (string entry in Entries)
        {
            if (!entry.StartsWith('/') || entry.Contains('*') || entry.Contains('\\'))
            {
                throw new LeakCheckException($"a guard path must start with / and hold no * or \\: {entry}");
            }
        }
    }

    public IReadOnlyList<string> Entries { get; }

    /// <summary>Reads .github/guard-paths.txt (one path per line; blank lines and # comments skipped).</summary>
    public static GuardPaths Load(string path) => new(ListFile.ReadEntries(path, "guard-path list"));

    /// <summary>Returns the first entry that covers a repo path such as "/tests/A.cs", or null.</summary>
    public string? FindMatch(string repoPath) => Entries.FirstOrDefault(entry => Matches(entry, repoPath));

    /// <summary>True if one guard-path entry covers a repo path that starts with /.</summary>
    public static bool Matches(string entry, string repoPath) =>
        entry.EndsWith('/')
            ? repoPath.StartsWith(entry, StringComparison.OrdinalIgnoreCase)
            : string.Equals(entry, repoPath, StringComparison.OrdinalIgnoreCase);
}
