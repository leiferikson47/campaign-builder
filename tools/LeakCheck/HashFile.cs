using System.Globalization;
using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The committed hash file: a header of "# key: value" lines, then one SHA-256 hash per line.
/// Format version 2 (normalization version 2; max-words, name-count and hash-count) holds the
/// hash of each normalized non-SRD name, and, marked "joined", the hash of each multi-word name's
/// normalized words joined with no space. A format version 1 file is a tool error that says to
/// rebuild the hashes.
/// </summary>
public sealed class HashFile
{
    /// <summary>The format version this tool writes.</summary>
    public const int FormatVersion = 2;

    /// <summary>The normalization version this tool writes.</summary>
    public const int NormalizationVersion = NameNormalizer.Version;

    /// <summary>The word after a hash that marks it as a joined form.</summary>
    public const string JoinedMarker = "joined";

    private const string Description =
        "# LeakCheck hash file. Each line below the header is the SHA-256 of one normalized non-SRD name, "
        + "or, marked \"joined\", of a multi-word name's normalized words joined with no space.\n";

    public HashFile(IReadOnlySet<string> hashes, int maxWords)
        : this(hashes, new HashSet<string>(StringComparer.Ordinal), maxWords)
    {
    }

    public HashFile(IReadOnlySet<string> hashes, IReadOnlySet<string> joinedHashes, int maxWords)
    {
        Hashes = hashes;
        JoinedHashes = joinedHashes;
        MaxWords = maxWords;
    }

    /// <summary>The names' hashes, as 64-character lowercase hex strings.</summary>
    public IReadOnlySet<string> Hashes { get; }

    /// <summary>The joined forms' hashes, as 64-character lowercase hex strings.</summary>
    public IReadOnlySet<string> JoinedHashes { get; }

    /// <summary>The most words in any hashed name; the matcher tries runs up to this length.</summary>
    public int MaxWords { get; }

    /// <summary>
    /// Reads and checks a hash file. Throws <see cref="LeakCheckException"/> if it is missing,
    /// unreadable, malformed or holds no hashes, so a check can never pass by checking nothing.
    /// </summary>
    public static HashFile Load(string path)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new LeakCheckException($"the hash file was not found: {path}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LeakCheckException($"the hash file could not be read: {path}");
        }

        var header = new Dictionary<string, string>(StringComparer.Ordinal);
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        var joinedHashes = new HashSet<string>(StringComparer.Ordinal);
        int hashLines = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line.StartsWith('#'))
            {
                int colon = line.IndexOf(':');
                if (colon > 1)
                {
                    header[line[1..colon].Trim()] = line[(colon + 1)..].Trim();
                }

                continue;
            }

            string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            bool joined = parts.Length == 2 && parts[1] == JoinedMarker;
            if (!(parts.Length == 1 || joined) || !IsSha256Hex(parts[0]))
            {
                throw new LeakCheckException(
                    $"line {i + 1} of the hash file is not a lowercase SHA-256 hash, alone or followed by \"{JoinedMarker}\": {path}");
            }

            hashLines++;
            (joined ? joinedHashes : hashes).Add(parts[0]);
        }

        int formatVersion = ReadNumber(header, "format-version", path);
        if (formatVersion == 1)
        {
            throw new LeakCheckException(
                "the hash file is format version 1, which this tool no longer reads; rebuild the hashes with the "
                + $"build-hashes command (docs/plans/04-guard-follow-ups.md): {path}");
        }

        if (formatVersion != FormatVersion)
        {
            throw new LeakCheckException($"the hash file's format-version must be {FormatVersion}: {path}");
        }

        RequireNumber(header, "normalization-version", NormalizationVersion, path);
        ReadNumber(header, "name-count", path);
        int maxWords = ReadNumber(header, "max-words", path);
        int count = ReadNumber(header, "hash-count", path);
        if (maxWords < 1)
        {
            throw new LeakCheckException($"the hash file's max-words must be 1 or more: {path}");
        }

        if (count != hashLines)
        {
            throw new LeakCheckException($"the hash file's header says {count} hashes but it holds {hashLines}: {path}");
        }

        if (hashLines == 0)
        {
            throw new LeakCheckException($"the hash file holds no hashes, so the check would check nothing: {path}");
        }

        return new HashFile(hashes, joinedHashes, maxWords);
    }

    /// <summary>
    /// Writes a format version 2 hash file with its header. The name hashes and joined hashes must
    /// already be sorted. A hash that is both is written once, as joined (the stricter rule).
    /// </summary>
    public static void Write(
        string path, IReadOnlyList<string> sortedHashes, int maxWords, IReadOnlyList<string>? sortedJoinedHashes = null)
    {
        IReadOnlyList<string> joined = sortedJoinedHashes ?? [];
        var joinedSet = joined.ToHashSet(StringComparer.Ordinal);
        List<string> bodyLines = sortedHashes
            .Where(hash => !joinedSet.Contains(hash))
            .Concat(joined.Select(hash => hash + " " + JoinedMarker))
            .Order(StringComparer.Ordinal)
            .ToList();

        var builder = new StringBuilder();
        builder.Append(Description);
        builder.Append(CultureInfo.InvariantCulture, $"# format-version: {FormatVersion}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# normalization-version: {NormalizationVersion}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# max-words: {maxWords}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# name-count: {sortedHashes.Count}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# hash-count: {bodyLines.Count}\n");
        foreach (string line in bodyLines)
        {
            builder.Append(line).Append('\n');
        }

        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static void RequireNumber(Dictionary<string, string> header, string key, int expected, string path)
    {
        if (ReadNumber(header, key, path) != expected)
        {
            throw new LeakCheckException($"the hash file's {key} must be {expected}: {path}");
        }
    }

    private static int ReadNumber(Dictionary<string, string> header, string key, string path)
    {
        if (!header.TryGetValue(key, out string? value)
            || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
        {
            throw new LeakCheckException($"the hash file's header has no valid '{key}' line: {path}");
        }

        return number;
    }

    private static bool IsSha256Hex(string line) =>
        line.Length == 64 && line.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));
}
