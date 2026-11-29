using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>Where a name was found: 1-based line and column, length in characters, and the first 8 hex characters of its hash.</summary>
public readonly record struct Hit(int Line, int Column, int Length, string HashPrefix);

/// <summary>
/// Finds non-SRD names in text. Every run of 1 to max-words consecutive words is normalized and
/// hashed; a run is a hit when its hash is in the hash file and its text is not on the allow-list.
/// A one-word run counts only if its first letter is uppercase in the text.
/// </summary>
public sealed class Matcher
{
    private readonly HashSet<string> _hashes;
    private readonly int _maxWords;

    public Matcher(HashFile hashFile, AllowList allowList)
    {
        _hashes = new HashSet<string>(hashFile.Hashes, StringComparer.Ordinal);
        foreach (string allowed in allowList.NormalizedNames)
        {
            _hashes.Remove(NameNormalizer.HashNormalized(allowed));
        }

        _maxWords = hashFile.MaxWords;
    }

    /// <summary>Returns every hit in the text, in order. A hit never carries the matched text.</summary>
    public IReadOnlyList<Hit> FindHits(string text)
    {
        IReadOnlyList<Word> words = NameNormalizer.SplitWords(text);
        var hits = new List<Hit>();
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
                if (last == first && !words[first].StartsUppercase)
                {
                    continue;
                }

                string hash = NameNormalizer.HashNormalized(candidate.ToString());
                if (_hashes.Contains(hash))
                {
                    hits.Add(new Hit(words[first].Line, words[first].Column, words[last].End - words[first].Start, hash[..8]));
                }
            }
        }

        return hits;
    }

    /// <summary>True if the text holds at least one hit.</summary>
    public bool HasHit(string text) => FindHits(text).Count > 0;
}
