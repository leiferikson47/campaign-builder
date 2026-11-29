namespace CampaignBuilder.LeakCheck;

/// <summary>The sorted hashes, max-words and the counts that build-hashes prints.</summary>
public sealed record HashBuildResult(
    IReadOnlyList<string> SortedHashes,
    int MaxWords,
    int LinesRead,
    int BlankOrCommentDropped,
    int AllowListedDropped,
    int DuplicatesDropped);

/// <summary>Turns names into hashes, dropping blank lines, # comments, allow-listed names and duplicates.</summary>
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
                maxWords = Math.Max(maxWords, normalized.Split(' ').Length);
            }
        }

        List<string> sorted = hashes.Order(StringComparer.Ordinal).ToList();
        return new HashBuildResult(sorted, maxWords, linesRead, blankOrComment, allowListed, duplicates);
    }
}
