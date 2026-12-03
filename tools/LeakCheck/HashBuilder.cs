namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The sorted name hashes, the sorted joined-form hashes, max-words and the counts that build-hashes prints.
/// </summary>
public sealed record HashBuildResult(
    IReadOnlyList<string> SortedHashes,
    int MaxWords,
    int LinesRead,
    int BlankOrCommentDropped,
    int AllowListedDropped,
    int DuplicatesDropped,
    IReadOnlyList<string> SortedJoinedHashes);

/// <summary>
/// Turns names into hashes, dropping blank lines, # comments, allow-listed names and duplicates.
/// For each name of two or more words it also hashes the joined form (its normalized words with
/// no space), unless that form equals an allow-listed name as written or with its spaces removed.
/// </summary>
public static class HashBuilder
{
    public static HashBuildResult Build(IEnumerable<string> nameLines, AllowList allowList)
    {
        int linesRead = 0;
        int blankOrComment = 0;
        int allowListed = 0;
        int duplicates = 0;
        int maxWords = 0;
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        var joinedHashes = new HashSet<string>(StringComparer.Ordinal);
        var allowedJoined = allowList.NormalizedNames
            .Select(name => name.Replace(" ", string.Empty, StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        foreach (string line in nameLines)
        {
            linesRead++;
            string trimmed = line.Trim();
            string normalized = NameNormalizer.NormalizeName(trimmed);
            if (trimmed.StartsWith('#') || normalized.Length == 0)
            {
                blankOrComment++;
            }
            else if (allowList.NormalizedNames.Contains(normalized))
            {
                allowListed++;
            }
            else if (!hashes.Add(NameNormalizer.HashNormalized(normalized)))
            {
                duplicates++;
            }
            else
            {
                int words = normalized.Split(' ').Length;
                maxWords = Math.Max(maxWords, words);
                string joined = normalized.Replace(" ", string.Empty, StringComparison.Ordinal);
                if (words >= 2 && !allowedJoined.Contains(joined))
                {
                    joinedHashes.Add(NameNormalizer.HashNormalized(joined));
                }
            }
        }

        List<string> sorted = hashes.Order(StringComparer.Ordinal).ToList();
        List<string> sortedJoined = joinedHashes.Order(StringComparer.Ordinal).ToList();
        return new HashBuildResult(sorted, maxWords, linesRead, blankOrComment, allowListed, duplicates, sortedJoined);
    }
}
