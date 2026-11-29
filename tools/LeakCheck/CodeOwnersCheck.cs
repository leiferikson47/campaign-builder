namespace CampaignBuilder.LeakCheck;

/// <summary>
/// Checks that every guard path is the exact pattern of a CODEOWNERS line with at least one
/// owner, and that it matches at least one tracked file.
/// </summary>
public static class CodeOwnersCheck
{
    public static IReadOnlyList<string> FindProblems(
        GuardPaths guardPaths, IEnumerable<string> codeOwnersLines, IReadOnlyList<string> trackedFiles)
    {
        // As on GitHub, a later line for the same pattern replaces an earlier one.
        var hasOwner = new Dictionary<string, bool>(StringComparer.Ordinal);
        foreach (string rawLine in codeOwnersLines)
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            string[] parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int comment = Array.FindIndex(parts, part => part.StartsWith('#'));
            int owners = (comment < 0 ? parts.Length : comment) - 1;
            hasOwner[parts[0]] = owners >= 1;
        }

        var problems = new List<string>();
        foreach (string entry in guardPaths.Entries)
        {
            if (!hasOwner.TryGetValue(entry, out bool owned) || !owned)
            {
                problems.Add($"{entry} has no CODEOWNERS line with an owner");
            }

            if (!trackedFiles.Any(file => GuardPaths.Matches(entry, "/" + file)))
            {
                problems.Add($"{entry} matches no tracked file");
            }
        }

        return problems;
    }
}
