using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>Where a name was found: 1-based line and column, length in characters, and the first 8 hex characters of its hash.</summary>
public readonly record struct Hit(int Line, int Column, int Length, string HashPrefix);

/// <summary>
/// Finds non-SRD names in text, in two passes over the same text: first over its words, then over
/// its word parts (each word split at hyphens and at lowercase-to-uppercase boundaries). In each
/// pass every run of 1 to max-words consecutive words is normalized and hashed. A run is a hit when
/// its hash is in the hash file and its text is not on the allow-list. A one-word run counts only if
/// its first letter is uppercase in the text, unless its hash is a joined form, which counts in any case.
/// </summary>
public sealed class Matcher
{
    private readonly HashSet<string> _hashes;
    private readonly HashSet<string> _joinedHashes;
    private readonly int _maxWords;

    public Matcher(HashFile hashFile, AllowList allowList)
    {
        _hashes = new HashSet<string>(hashFile.Hashes, StringComparer.Ordinal);
        _joinedHashes = new HashSet<string>(hashFile.JoinedHashes, StringComparer.Ordinal);
        foreach (string allowed in allowList.NormalizedNames)
        {
            foreach (string form in new[] { allowed, allowed.Replace(" ", string.Empty, StringComparison.Ordinal) })
            {
                string hash = NameNormalizer.HashNormalized(form);
                _hashes.Remove(hash);
                _joinedHashes.Remove(hash);
            }
        }

        _maxWords = hashFile.MaxWords;
    }

    /// <summary>Returns every hit in the text, in text order, without duplicates. A hit never carries the matched text.</summary>
    public IReadOnlyList<Hit> FindHits(string text)
    {
        IReadOnlyList<Word> words = NameNormalizer.SplitWords(text);
        var hits = new List<Hit>();
        var seen = new HashSet<Hit>();
        AddHits(words, hits, seen);
        AddHits(NameNormalizer.SplitWordParts(text, words), hits, seen);
        return hits.OrderBy(hit => hit.Line).ThenBy(hit => hit.Column).ThenBy(hit => hit.Length).ToList();
    }

    /// <summary>True if the text holds at least one hit.</summary>
    public bool HasHit(string text) => FindHits(text).Count > 0;

    private void AddHits(IReadOnlyList<Word> words, List<Hit> hits, HashSet<Hit> seen)
    {
        var candidate = new StringBuilder();
        for (int first = 0; first < words.Count; first++)
        {
            candidate.Clear();
            int end = Math.Min(words.Count, first + _maxWords);
            for (int last = first; last < end; last++)
            {
                if (last > first)
                {
                    candidate.Append(' ');
                }

                candidate.Append(words[last].Normalized);
                string hash = NameNormalizer.HashNormalized(candidate.ToString());
                bool counts = last > first || words[first].StartsUppercase
                    ? _hashes.Contains(hash) || _joinedHashes.Contains(hash)
                    : _joinedHashes.Contains(hash);
                if (counts)
                {
                    var hit = new Hit(words[first].Line, words[first].Column, words[last].End - words[first].Start, hash[..8]);
                    if (seen.Add(hit with { HashPrefix = string.Empty })) // one hit per span; the first found is kept
                    {
                        hits.Add(hit);
                    }
                }
            }
        }
    }
}
