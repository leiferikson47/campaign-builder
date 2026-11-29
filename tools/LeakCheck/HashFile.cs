using System.Globalization;
using System.Text;

namespace CampaignBuilder.LeakCheck;

/// <summary>
/// The committed hash file: SHA-256 hashes of normalized non-SRD names, after a header of
/// "# key: value" lines (format-version, normalization-version, max-words, count).
/// </summary>
public sealed class HashFile
{
    /// <summary>The format version this tool reads and writes.</summary>
    public const int FormatVersion = 1;

    public HashFile(IReadOnlySet<string> hashes, int maxWords)
    {
        Hashes = hashes;
        MaxWords = maxWords;
    }

    /// <summary>The hashes, as 64-character lowercase hex strings.</summary>
    public IReadOnlySet<string> Hashes { get; }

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

            if (!IsSha256Hex(line))
            {
                throw new LeakCheckException($"line {i + 1} of the hash file is not a lowercase SHA-256 hash: {path}");
            }

            hashLines++;
            hashes.Add(line);
        }

        RequireNumber(header, "format-version", FormatVersion, path);
        RequireNumber(header, "normalization-version", NameNormalizer.Version, path);
        int maxWords = ReadNumber(header, "max-words", path);
        int count = ReadNumber(header, "count", path);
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

        return new HashFile(hashes, maxWords);
    }

    /// <summary>Writes a hash file with its header. The hashes must already be sorted.</summary>
    public static void Write(string path, IReadOnlyList<string> sortedHashes, int maxWords)
    {
        var builder = new StringBuilder();
        builder.Append("# LeakCheck hash file. Each line below the header is the SHA-256 of one normalized non-SRD name.\n");
        builder.Append(CultureInfo.InvariantCulture, $"# format-version: {FormatVersion}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# normalization-version: {NameNormalizer.Version}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# max-words: {maxWords}\n");
        builder.Append(CultureInfo.InvariantCulture, $"# count: {sortedHashes.Count}\n");
        foreach (string hash in sortedHashes)
        {
            builder.Append(hash).Append('\n');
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
